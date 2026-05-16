using System.Text;
using System.Text.Json;
using Confluent.Kafka;
using LinkTracker.AiAgent.Abstractions;
using LinkTracker.AiAgent.Options;
using LinkTracker.Messaging.Contracts;
using Microsoft.Extensions.Options;

namespace LinkTracker.AiAgent.Services;

public sealed class KafkaRawUpdateConsumerService(
    IOptions<KafkaOptions> options,
    IUpdateValidator validator,
    IUpdateProcessor processor,
    IProcessedUpdateProducer processedUpdateProducer,
    IDeadLetterProducer deadLetterProducer,
    ILogger<KafkaRawUpdateConsumerService> logger
) : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly KafkaOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();

        var consumerConfig = new ConsumerConfig
        {
            BootstrapServers = _options.BootstrapServers,
            GroupId = _options.GroupId,
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false,
        };

        using var consumer = new ConsumerBuilder<string, string>(consumerConfig).Build();
        consumer.Subscribe(_options.RawTopicName);

        logger.LogInformation("AI Agent начал чтение Kafka topic {Topic}.", _options.RawTopicName);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var consumeResult = consumer.Consume(stoppingToken);

                if (consumeResult?.Message == null)
                {
                    continue;
                }

                var handled = await HandleMessageAsync(consumeResult, stoppingToken);
                if (handled)
                {
                    consumer.Commit(consumeResult);
                }
            }
        }
        catch (OperationCanceledException)
        {
            logger.LogInformation("Kafka consumer AI Agent останавливается.");
        }
        finally
        {
            consumer.Close();
        }
    }

    private async Task<bool> HandleMessageAsync(ConsumeResult<string, string> consumeResult, CancellationToken cancellationToken)
    {
        RawLinkUpdateEvent? update;
        try
        {
            update = JsonSerializer.Deserialize<RawLinkUpdateEvent>(consumeResult.Message.Value, JsonOptions);
        }
        catch (JsonException deserializationException)
        {
            logger.LogError(deserializationException, "Ошибка десериализации raw update. Сообщение будет отправлено в DLQ.");
            await deadLetterProducer.SendAsync(consumeResult.Message.Key, consumeResult.Message.Value, consumeResult.Message.Headers, "Deserialization Error", deserializationException.Message, cancellationToken);
            return true;
        }

        var validationResult = validator.Validate(update);
        if (!validationResult.IsValid)
        {
            logger.LogError("Некорректное raw update сообщение: {ValidationError}. Сообщение будет отправлено в DLQ.", validationResult.Message);
            await deadLetterProducer.SendAsync(consumeResult.Message.Key, consumeResult.Message.Value, consumeResult.Message.Headers, "Validation Error", validationResult.Message, cancellationToken);
            return true;
        }

        for (var attempt = 1; attempt <= _options.MaxRetryCount; attempt++)
        {
            try
            {
                var processedUpdate = await processor.ProcessAsync(update!, cancellationToken);
                if (processedUpdate != null)
                {
                    await processedUpdateProducer.SendAsync(processedUpdate, consumeResult.Message.Headers, cancellationToken);
                    logger.LogInformation("Raw update {Id} обработан и отправлен в processed topic.", update!.Id);
                }

                return true;
            }
            catch (Exception processingException) when (processingException is not OperationCanceledException)
            {
                logger.LogWarning(
                    processingException,
                    "Попытка {Attempt} из {MaxAttempts} обработать raw update {Key} завершилась ошибкой: {ErrorMessage}.",
                    attempt,
                    _options.MaxRetryCount,
                    consumeResult.Message.Key,
                    processingException.Message
                );

                if (attempt < _options.MaxRetryCount)
                {
                    await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, attempt)), cancellationToken);
                }
            }
        }

        logger.LogError("Исчерпано количество попыток обработки raw update {Key}. Сообщение будет отправлено в DLQ.", consumeResult.Message.Key);
        await deadLetterProducer.SendAsync(consumeResult.Message.Key, consumeResult.Message.Value, consumeResult.Message.Headers, "Processing Max Retries Exceeded", null, cancellationToken);
        return true;
    }
}
