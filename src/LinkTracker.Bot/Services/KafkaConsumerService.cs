using System.Net;
using System.Text;
using System.Text.Json;
using Confluent.Kafka;
using Confluent.Kafka.SyncOverAsync; 
using Confluent.SchemaRegistry;
using Confluent.SchemaRegistry.Serdes;
using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.DTO;
using LinkTracker.Bot.Options;
using LinkTracker.Contracts;
using Microsoft.Extensions.Options;

namespace LinkTracker.Bot.Services;

public class KafkaConsumerService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly KafkaOptions _options;
    private readonly ILogger<KafkaConsumerService> _logger;
    private readonly IIdempotencyService _idempotencyService;
    private readonly CachedSchemaRegistryClient _schemaRegistry;

    public KafkaConsumerService(
        IServiceProvider serviceProvider,
        IOptions<KafkaOptions> options,
        ILogger<KafkaConsumerService> logger,
        IIdempotencyService idempotencyService)
    {
        _serviceProvider = serviceProvider;
        _options = options.Value;
        _logger = logger;
        _idempotencyService = idempotencyService;
        
        var schemaRegistryConfig = new SchemaRegistryConfig { Url = "http://localhost:8082" };
        _schemaRegistry = new CachedSchemaRegistryClient(schemaRegistryConfig);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();

        var producerConfig = new ProducerConfig { BootstrapServers = _options.BootstrapServers };
        using var dlqProducer = new ProducerBuilder<string, string>(producerConfig).Build();

        var config = new ConsumerConfig { BootstrapServers = _options.BootstrapServers, GroupId = _options.GroupId, AutoOffsetReset = AutoOffsetReset.Earliest, EnableAutoCommit = false };
        
        var avroDeserializer = new AvroDeserializer<LinkUpdateEvent>(_schemaRegistry).AsSyncOverAsync();
        
        using var consumer = new ConsumerBuilder<string, LinkUpdateEvent>(config)
            .SetValueDeserializer(avroDeserializer)
            .Build();
            
        consumer.Subscribe(_options.TopicName);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                ConsumeResult<string, LinkUpdateEvent>? consumeResult = null;
                
                try
                {
                    consumeResult = consumer.Consume(stoppingToken);
                }
                catch (ConsumeException e)
                {
                    _logger.LogError(e, "Ошибка десериализации Avro. Сообщение пропущено.");
                    continue; 
                }

                if (consumeResult?.Message == null)
                {
                    continue;
                }

                var avroData = consumeResult.Message.Value;

                try
                {
                    LinkUpdate? update = null;
                    var validationFailed = false;
                    
                    if (avroData == null || string.IsNullOrEmpty(avroData.url))
                    {
                        validationFailed = true;
                    }
                    else
                    {
                        update = new LinkUpdate
                        {
                            Id = avroData.id,
                            Url = avroData.url,
                            Description = avroData.description,
                            ChatIds = avroData.tgChatIds?.ToArray() ?? []
                        };
                    }

                    if (validationFailed)
                    {
                        _logger.LogError("Ошибка данных. Отправка в DLQ.");
                        var badPayload = JsonSerializer.Serialize(avroData);
                        await SendToDlqAsync(dlqProducer, consumeResult.Message.Key, badPayload, consumeResult.Message.Headers, "Validation Error");
                    }
                    else
                    {
                        string? eventId = null;
                        if (consumeResult.Message.Headers != null && consumeResult.Message.Headers.TryGetLastBytes("eventId", out var eventIdBytes))
                        {
                            eventId = Encoding.UTF8.GetString(eventIdBytes);
                        }

                        if (!string.IsNullOrEmpty(eventId))
                        {
                            if (await _idempotencyService.IsProcessedAsync(eventId, stoppingToken))
                            {
                                _logger.LogInformation("Идемпотентность: Сообщение {EventId} уже было обработано. Пропускаем дубликат.", eventId);
                                consumer.Commit(consumeResult);
                                continue;
                            }
                        }

                        var success = false;
                        for (var attempt = 1; attempt <= _options.MaxRetryCount; attempt++)
                        {
                            try
                            {
                                await ProcessUpdateAsync(update!, stoppingToken);
                                success = true;
                                break;
                            }
                            catch (Exception ex)
                            {
                                _logger.LogWarning("Попытка {Attempt} не удалась: {Msg}. Рестарт...", attempt, ex.Message);
                                if (attempt < _options.MaxRetryCount)
                                {
                                    await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, attempt)), stoppingToken);
                                }
                            }
                        }

                        if (!success)
                        {
                            _logger.LogError("Исчерпано количество попыток ({Max}). Отправка в DLQ.", _options.MaxRetryCount);
                            var payload = JsonSerializer.Serialize(update);
                            await SendToDlqAsync(dlqProducer, consumeResult.Message.Key, payload, consumeResult.Message.Headers, "Business Logic Max Retries Exceeded");
                        }
                        else if (!string.IsNullOrEmpty(eventId))
                        {
                            await _idempotencyService.MarkAsProcessedAsync(eventId, stoppingToken);
                        }
                    }

                    consumer.Commit(consumeResult);
                }
                catch (ProduceException<string, string> ex)
                {
                    _logger.LogCritical(ex, "Критическая ошибка: недоступен DLQ топик. Остановка консьюмера.");
                    throw;
                }
                catch (Exception ex)
                {
                    _logger.LogCritical(ex, "Непредвиденная системная ошибка при обработке сообщения.");
                    throw;
                }
            }
        }
        finally
        {
            consumer.Close();
            _schemaRegistry.Dispose();
        }
    }

    private async Task ProcessUpdateAsync(LinkUpdate update, CancellationToken ct)
    {
        using var scope = _serviceProvider.CreateScope();
        var queue = scope.ServiceProvider.GetRequiredService<NotificationQueue>();

        var safeUrl = WebUtility.HtmlEncode(update.Url);
        var messageText = $"<b>Обновление!</b>\n\n{safeUrl}";

        foreach (var chatId in update.ChatIds)
        {
            await queue.EnqueueAsync(new NotificationMessage(chatId, messageText), ct);
        }
    }
    
    private async Task SendToDlqAsync(IProducer<string, string> dlqProducer, string key, string payload, Headers? originalHeaders, string reason)
    {
        var headers = originalHeaders ?? new Headers();
        headers.Add("x-dead-letter-reason", Encoding.UTF8.GetBytes(reason));

        var message = new Message<string, string>
        {
            Key = key,
            Value = payload,
            Headers = headers
        };

        await dlqProducer.ProduceAsync(_options.DlqTopicName, message);
        _logger.LogInformation("Сообщение успешно перемещено в DLQ топик: {DlqTopic}", _options.DlqTopicName);
    }
}