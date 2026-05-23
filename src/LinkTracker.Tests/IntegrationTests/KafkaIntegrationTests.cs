using System.Text;
using Confluent.Kafka;
using Confluent.Kafka.Admin;
using Confluent.Kafka.SyncOverAsync;
using Confluent.SchemaRegistry;
using Confluent.SchemaRegistry.Serdes;
using LinkTracker.AiAgent.Abstractions;
using LinkTracker.AiAgent.Options;
using LinkTracker.AiAgent.Services;
using LinkTracker.Messaging.Contracts;
using LinkTracker.Scrapper.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Testcontainers.Kafka;
using Schema = Confluent.SchemaRegistry.Schema;

namespace LinkTracker.Tests.IntegrationTests;

public class KafkaTestFixture : IAsyncLifetime
{
    private KafkaContainer? _kafkaContainer;

    public KafkaContainer KafkaContainer => _kafkaContainer ?? throw new InvalidOperationException("KafkaContainer is not initialized.");

    public async Task InitializeAsync()
    {
        _kafkaContainer = new KafkaBuilder(TestContainerImages.Kafka).Build();
        await _kafkaContainer.StartAsync();
    }

    public async Task DisposeAsync()
    {
        if (_kafkaContainer is not null)
        {
            await _kafkaContainer.DisposeAsync();
        }
    }
}

[Trait("Category", "Integration")]
[Trait("Group", "Kafka")]
[Collection("Kafka_Integration_Tests")]
public class KafkaIntegrationTests(KafkaTestFixture fixture) : IClassFixture<KafkaTestFixture>, IAsyncLifetime
{
    private IConsumer<string, string>? _dlqConsumer;
    private string _dlqTopicName = null!;
    private GroupedUpdatePublisher? _groupedPublisher;
    private KafkaRawUpdateConsumerService? _service;
    private IProducer<string, RawLinkUpdateEvent>? _rawProducer;
    private IConsumer<string, ProcessedLinkUpdateEvent>? _processedConsumer;
    private string _processedTopicName = null!;
    private string _rawTopicName = null!;
    private ISchemaRegistryClient _schemaRegistry = null!;
    private KafkaUpdateProducer? _updateProducer;

    private IConsumer<string, string> DlqConsumer => _dlqConsumer ?? throw new InvalidOperationException("DLQ consumer is not initialized.");

    private IConsumer<string, ProcessedLinkUpdateEvent> ProcessedConsumer => _processedConsumer ?? throw new InvalidOperationException("Processed consumer is not initialized.");

    private IProducer<string, RawLinkUpdateEvent> RawProducer => _rawProducer ?? throw new InvalidOperationException("Raw producer is not initialized.");

    public async Task InitializeAsync()
    {
        var testId = Guid.NewGuid().ToString("N");
        _rawTopicName = $"{KafkaTopicNames.RawUpdates}-{testId}";
        _processedTopicName = $"{KafkaTopicNames.ProcessedUpdates}-{testId}";
        _dlqTopicName = $"{KafkaTopicNames.RawUpdatesDlq}-{testId}";
        _schemaRegistry = CreateSchemaRegistryMock();

        await CreateTopicsAsync(_rawTopicName, _processedTopicName, _dlqTopicName);

        var kafkaOptions = Options.Create(
            new KafkaOptions
            {
                BootstrapServers = fixture.KafkaContainer.GetBootstrapAddress(),
                GroupId = $"ai-agent-test-group-{testId}",
                RawTopicName = _rawTopicName,
                ProcessedTopicName = _processedTopicName,
                DlqTopicName = _dlqTopicName,
                MaxRetryCount = 1,
                Acks = KafkaAcks.All,
                MessageSendMaxRetries = 1,
                EnableIdempotence = true,
            }
        );

        var aiAgentOptions = Options.Create(
            new AiAgentOptions
            {
                Filtering = new FilteringOptions
                {
                    StopWords = ["spam"],
                    ExcludedAuthors = ["bot-user"],
                    MinLength = 5,
                },
                Summarization = new SummarizationOptions { Threshold = 500, Model = "test-model" },
                Prioritization = new PrioritizationOptions
                {
                    HighKeywords = ["critical", "urgent", "breaking", "security"],
                    LowKeywords = ["minor", "typo", "chore", "docs"],
                },
                Grouping = new GroupingOptions { WindowMs = 100 },
            }
        );

        var summarizer = Substitute.For<IUpdateSummarizer>();
        summarizer.SummarizeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult("Сокращенный текст"));

        var processor = new UpdateProcessor(new UpdateFilter(aiAgentOptions), summarizer, new KeywordUpdatePrioritizer(aiAgentOptions), aiAgentOptions, NullLogger<UpdateProcessor>.Instance);
        _updateProducer = new KafkaUpdateProducer(kafkaOptions, _schemaRegistry, NullLogger<KafkaUpdateProducer>.Instance);
        _groupedPublisher = new GroupedUpdatePublisher(aiAgentOptions, _updateProducer, NullLogger<GroupedUpdatePublisher>.Instance);
        _service = new KafkaRawUpdateConsumerService(kafkaOptions, new RawUpdateValidator(), processor, _groupedPublisher, _updateProducer, _schemaRegistry, NullLogger<KafkaRawUpdateConsumerService>.Instance);

        _rawProducer = CreateRawProducer();
        _processedConsumer = CreateProcessedConsumer(testId);
        _dlqConsumer = CreateDlqConsumer(testId);

        ProcessedConsumer.Subscribe(_processedTopicName);
        DlqConsumer.Subscribe(_dlqTopicName);

        await _service.StartAsync(CancellationToken.None);
    }

    public async Task DisposeAsync()
    {
        if (_service is not null)
        {
            await _service.StopAsync(CancellationToken.None);
            _service.Dispose();
        }

        _rawProducer?.Flush(TimeSpan.FromSeconds(5));
        _rawProducer?.Dispose();
        _processedConsumer?.Close();
        _processedConsumer?.Dispose();
        _dlqConsumer?.Close();
        _dlqConsumer?.Dispose();
        _updateProducer?.Dispose();
    }

    [Fact]
    public async Task RawTopic_WhenScrapperPublishesValidAvroMessage_ShouldPublishProcessedUpdate()
    {
        var eventId = Guid.NewGuid();
        var scrapperUpdate = new LinkTracker.Scrapper.Core.DTO.LinkUpdate
        {
            Id = 12345,
            Url = "https://github.com/test/repo",
            Description = "Валидное обновление без стоп-слов",
            Author = "real-user",
            ChatIds = [111L],
            EventId = eventId,
        };

        using var scrapperSender = new KafkaMessageSender(
            Options.Create(
                new LinkTracker.Scrapper.Options.KafkaOptions
                {
                    BootstrapServers = fixture.KafkaContainer.GetBootstrapAddress(),
                    TopicName = _rawTopicName,
                    Acks = KafkaAcks.All,
                    MessageSendMaxRetries = 1,
                    EnableIdempotence = true,
                }
            ),
            _schemaRegistry
        );

        await scrapperSender.SendAsync(scrapperUpdate, eventId);

        var processed = ConsumeProcessedUpdate();

        Assert.Equal(scrapperUpdate.Id, processed.Message.Value.Id);
        Assert.Equal(scrapperUpdate.Url, processed.Message.Value.Url);
        Assert.Equal(scrapperUpdate.Description, processed.Message.Value.Description);
        Assert.Equal(scrapperUpdate.ChatIds, processed.Message.Value.TgChatIds);
        Assert.Equal(UpdatePriorities.Medium, processed.Message.Value.Priority);
        Assert.Equal(eventId, processed.Message.Value.EventId);
    }

    [Fact]
    public async Task RawTopic_WhenUpdateIsFilteredOut_ShouldNotPublishProcessedUpdate()
    {
        var eventId = Guid.NewGuid();
        var filteredUpdate = new RawLinkUpdateEvent
        {
            Id = 98765,
            Url = "https://github.com/test/repo",
            Description = "valid length update with spam marker",
            Author = "real-user",
            TgChatIds = [111L],
            EventId = eventId,
        };
        var sentinelUpdate = new RawLinkUpdateEvent
        {
            Id = 98766,
            Url = "https://github.com/test/repo",
            Description = "valid length update without blocked words",
            Author = "real-user",
            TgChatIds = [111L],
            EventId = Guid.NewGuid(),
        };

        await RawProducer.ProduceAsync(_rawTopicName, new Message<string, RawLinkUpdateEvent> { Key = filteredUpdate.Id.ToString(), Value = filteredUpdate });
        await RawProducer.ProduceAsync(_rawTopicName, new Message<string, RawLinkUpdateEvent> { Key = sentinelUpdate.Id.ToString(), Value = sentinelUpdate });

        var processed = ConsumeProcessedUpdateUntil(sentinelUpdate.Id, filteredUpdate.Id);

        Assert.Equal(sentinelUpdate.Id, processed.Id);
    }

    [Fact]
    public async Task RawTopic_WhenMessageValueIsNull_ShouldSendMessageToDlq()
    {
        await RawProducer.ProduceAsync(_rawTopicName, new Message<string, RawLinkUpdateEvent> { Key = "null-value", Value = null! });

        var dlqMessage = ConsumeDlqMessage("null-value");

        Assert.Equal("null-value", dlqMessage.Message.Key);
        Assert.Equal(DeadLetterReasons.ValidationError, ReadHeader(dlqMessage.Message.Headers, DeadLetterHeaders.Reason));
        Assert.Equal(DeadLetterPayloads.Null, dlqMessage.Message.Value);
    }

    [Fact]
    public async Task RawTopic_WhenMessageHasInvalidFormat_ShouldSendMessageToDlq()
    {
        using var invalidProducer = new ProducerBuilder<string, string>(new ProducerConfig { BootstrapServers = fixture.KafkaContainer.GetBootstrapAddress() }).Build();

        await invalidProducer.ProduceAsync(_rawTopicName, new Message<string, string> { Key = "bad-avro", Value = "not an avro payload" });

        var dlqMessage = ConsumeDlqMessage("bad-avro");

        Assert.Equal("bad-avro", dlqMessage.Message.Key);
        Assert.Equal(DeadLetterReasons.DeserializationError, ReadHeader(dlqMessage.Message.Headers, DeadLetterHeaders.Reason));
        Assert.False(string.IsNullOrWhiteSpace(dlqMessage.Message.Value));
    }

    private async Task CreateTopicsAsync(params string[] topicNames)
    {
        using var adminClient = new AdminClientBuilder(new AdminClientConfig { BootstrapServers = fixture.KafkaContainer.GetBootstrapAddress() }).Build();

        await adminClient.CreateTopicsAsync(
            topicNames.Select(topic => new TopicSpecification
            {
                Name = topic,
                NumPartitions = 1,
                ReplicationFactor = 1,
            })
        );
    }

    private IProducer<string, RawLinkUpdateEvent> CreateRawProducer()
    {
        var producerConfig = new ProducerConfig
        {
            BootstrapServers = fixture.KafkaContainer.GetBootstrapAddress(),
            Acks = Acks.All,
            EnableIdempotence = true,
            MessageSendMaxRetries = 1,
        };
        var serializerConfig = new AvroSerializerConfig { SubjectNameStrategy = SubjectNameStrategy.Topic };

        return new ProducerBuilder<string, RawLinkUpdateEvent>(producerConfig).SetValueSerializer(new AvroSerializer<RawLinkUpdateEvent>(_schemaRegistry, serializerConfig)).Build();
    }

    private IConsumer<string, ProcessedLinkUpdateEvent> CreateProcessedConsumer(string testId)
    {
        var consumerConfig = new ConsumerConfig
        {
            BootstrapServers = fixture.KafkaContainer.GetBootstrapAddress(),
            GroupId = $"processed-test-group-{testId}",
            AutoOffsetReset = AutoOffsetReset.Earliest,
        };
        var deserializerConfig = new AvroDeserializerConfig { SubjectNameStrategy = SubjectNameStrategy.Topic };

        return new ConsumerBuilder<string, ProcessedLinkUpdateEvent>(consumerConfig).SetValueDeserializer(new AvroDeserializer<ProcessedLinkUpdateEvent>(_schemaRegistry, deserializerConfig).AsSyncOverAsync()).Build();
    }

    private IConsumer<string, string> CreateDlqConsumer(string testId)
    {
        return new ConsumerBuilder<string, string>(
            new ConsumerConfig
            {
                BootstrapServers = fixture.KafkaContainer.GetBootstrapAddress(),
                GroupId = $"raw-dlq-test-group-{testId}",
                AutoOffsetReset = AutoOffsetReset.Earliest,
            }
        ).Build();
    }

    private ConsumeResult<string, ProcessedLinkUpdateEvent> ConsumeProcessedUpdate()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));

        while (true)
        {
            var result = ProcessedConsumer.Consume(cts.Token);
            if (result?.Message?.Value != null)
            {
                return result;
            }
        }
    }

    private ProcessedLinkUpdateEvent ConsumeProcessedUpdateUntil(long expectedId, long forbiddenId)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));

        while (true)
        {
            var result = ProcessedConsumer.Consume(cts.Token);
            if (result?.Message?.Value != null)
            {
                Assert.NotEqual(forbiddenId, result.Message.Value.Id);

                if (result.Message.Value.Id == expectedId)
                {
                    return result.Message.Value;
                }
            }
        }
    }

    private ConsumeResult<string, string> ConsumeDlqMessage(string key)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));

        while (true)
        {
            var result = DlqConsumer.Consume(cts.Token);
            if (result?.Message?.Key == key)
            {
                return result;
            }
        }
    }

    private static string? ReadHeader(Headers headers, string key)
    {
        return headers.TryGetLastBytes(key, out var value) ? Encoding.UTF8.GetString(value) : null;
    }

    private static ISchemaRegistryClient CreateSchemaRegistryMock()
    {
        var registry = Substitute.For<ISchemaRegistryClient>();
        var rawSchemaString = RawLinkUpdateEvent._SCHEMA.ToString();
        var processedSchemaString = ProcessedLinkUpdateEvent._SCHEMA.ToString();
        var rawSchema = new Schema(rawSchemaString, [], SchemaType.Avro);
        var processedSchema = new Schema(processedSchemaString, [], SchemaType.Avro);
        var rawRegisteredSchema = new RegisteredSchema("raw-value", 1, 1, rawSchemaString, SchemaType.Avro, []);
        var processedRegisteredSchema = new RegisteredSchema("processed-value", 2, 1, processedSchemaString, SchemaType.Avro, []);

        registry.MaxCachedSchemas.Returns(1000);
#pragma warning disable CS0618
        registry.RegisterSchemaAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>()).Returns(call => Task.FromResult(GetSchemaId(call.ArgAt<string>(1))));
        registry.GetSchemaIdAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>()).Returns(call => Task.FromResult(GetSchemaId(call.ArgAt<string>(1))));
#pragma warning restore CS0618
        registry.RegisterSchemaAsync(Arg.Any<string>(), Arg.Any<Schema>(), Arg.Any<bool>()).Returns(call => Task.FromResult(GetSchemaId(call.ArgAt<Schema>(1).SchemaString)));
        registry.GetSchemaIdAsync(Arg.Any<string>(), Arg.Any<Schema>(), Arg.Any<bool>()).Returns(call => Task.FromResult(GetSchemaId(call.ArgAt<Schema>(1).SchemaString)));
        registry.RegisterSchemaWithResponseAsync(Arg.Any<string>(), Arg.Any<Schema>(), Arg.Any<bool>()).Returns(call => Task.FromResult(GetRegisteredSchema(call.ArgAt<string>(0), call.ArgAt<Schema>(1).SchemaString)));
        registry.LookupSchemaAsync(Arg.Any<string>(), Arg.Any<Schema>(), Arg.Any<bool>(), Arg.Any<bool>()).Returns(call => Task.FromResult(GetRegisteredSchema(call.ArgAt<string>(0), call.ArgAt<Schema>(1).SchemaString)));
        registry.GetSchemaAsync(1, Arg.Any<string>()).Returns(Task.FromResult(rawSchema));
        registry.GetSchemaAsync(2, Arg.Any<string>()).Returns(Task.FromResult(processedSchema));
        registry.GetSchemaBySubjectAndIdAsync(Arg.Any<string>(), 1, Arg.Any<string>()).Returns(Task.FromResult(rawSchema));
        registry.GetSchemaBySubjectAndIdAsync(Arg.Any<string>(), 2, Arg.Any<string>()).Returns(Task.FromResult(processedSchema));
        registry.GetLatestSchemaAsync(Arg.Any<string>()).Returns(call => Task.FromResult(GetRegisteredSchema(call.ArgAt<string>(0), call.ArgAt<string>(0))));
        registry.GetRegisteredSchemaAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<bool>()).Returns(call => Task.FromResult(GetRegisteredSchema(call.ArgAt<string>(0), call.ArgAt<string>(0))));

        return registry;

        int GetSchemaId(string schema)
        {
            return schema.Contains(nameof(RawLinkUpdateEvent), StringComparison.Ordinal) ? 1 : 2;
        }

        RegisteredSchema GetRegisteredSchema(string subject, string schema)
        {
            return schema.Contains(nameof(RawLinkUpdateEvent), StringComparison.Ordinal) || subject.Contains("raw", StringComparison.OrdinalIgnoreCase)
                ? new RegisteredSchema(subject, rawRegisteredSchema.Id, rawRegisteredSchema.Version, rawSchemaString, SchemaType.Avro, [])
                : new RegisteredSchema(subject, processedRegisteredSchema.Id, processedRegisteredSchema.Version, processedSchemaString, SchemaType.Avro, []);
        }
    }
}
