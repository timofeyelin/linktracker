extern alias ScrapperApp;
using System.Text;
using System.Text.Json;
using Confluent.Kafka;
using Confluent.Kafka.Admin;
using Confluent.SchemaRegistry;
using LinkTracker.Bot;
using LinkTracker.Bot.Services;
using LinkTracker.Scrapper;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Domain;
using LinkTracker.Scrapper.Core.DTO;
using LinkTracker.Scrapper.Core.Enums;
using LinkTracker.Scrapper.DataAccess.Orm.Orm;
using LinkTracker.Scrapper.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using ScrapperApp::LinkTracker.Contracts;
using Telegram.Bot;
using Testcontainers.Kafka;
using Testcontainers.PostgreSql;

namespace LinkTracker.Tests.IntegrationTests;

public class KafkaTestFixture : IAsyncLifetime
{
    private PostgreSqlContainer? _dbContainer;
    private KafkaContainer? _kafkaContainer;

    public PostgreSqlContainer DbContainer => _dbContainer ?? throw new InvalidOperationException("DbContainer is not initialized.");

    public KafkaContainer KafkaContainer => _kafkaContainer ?? throw new InvalidOperationException("KafkaContainer is not initialized.");

    public async Task InitializeAsync()
    {
        _dbContainer = new PostgreSqlBuilder(TestContainerImages.Postgres).WithDatabase("scrapper_test_db").WithUsername("postgres").WithPassword("postgres").Build();

        _kafkaContainer = new KafkaBuilder(TestContainerImages.Kafka).Build();

        await Task.WhenAll(_dbContainer.StartAsync(), _kafkaContainer.StartAsync());

        var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
        optionsBuilder.UseNpgsql(_dbContainer.GetConnectionString()).UseSnakeCaseNamingConvention();

        await using var dbContext = new AppDbContext(optionsBuilder.Options);
        await dbContext.Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync()
    {
        if (_kafkaContainer is not null)
        {
            await _kafkaContainer.DisposeAsync();
        }

        if (_dbContainer is not null)
        {
            await _dbContainer.DisposeAsync();
        }
    }
}

[Trait("Category", "Integration")]
[Trait("Group", "Kafka")]
[Collection("Kafka_Integration_Tests")]
public class KafkaIntegrationTests(KafkaTestFixture fixture) : IClassFixture<KafkaTestFixture>, IAsyncLifetime
{
    private WebApplicationFactory<BotApiMarker>? _botFactory;

    private IConsumer<string, string>? _dlqConsumer;
    private string _dlqTopicName = null!;
    private ISchemaRegistryClient _mockRegistry = null!;
    private WebApplicationFactory<ScrapperApiMarker>? _scrapperFactory;
    private string _topicName = null!;

    private WebApplicationFactory<BotApiMarker> BotFactory => _botFactory ?? throw new InvalidOperationException("Bot test factory is not initialized.");

    private IConsumer<string, string> DlqConsumer => _dlqConsumer ?? throw new InvalidOperationException("DLQ consumer is not initialized.");

    private WebApplicationFactory<ScrapperApiMarker> ScrapperFactory => _scrapperFactory ?? throw new InvalidOperationException("Scrapper test factory is not initialized.");

    public async Task InitializeAsync()
    {
        _topicName = $"link-updates-{Guid.NewGuid():N}";
        _dlqTopicName = $"{_topicName}-dlq";

        _mockRegistry = Substitute.For<ISchemaRegistryClient>();
        var schemaString = LinkUpdateEvent._SCHEMA.ToString();
        var schema = new Schema(schemaString, [], SchemaType.Avro);

        _mockRegistry.RegisterSchemaAsync(Arg.Any<string>(), Arg.Any<Schema>(), Arg.Any<bool>()).Returns(Task.FromResult(1));
        _mockRegistry.GetSchemaIdAsync(Arg.Any<string>(), Arg.Any<Schema>(), Arg.Any<bool>()).Returns(Task.FromResult(1));
        _mockRegistry.RegisterSchemaWithResponseAsync(Arg.Any<string>(), Arg.Any<Schema>(), Arg.Any<bool>()).Returns(ci => Task.FromResult(new RegisteredSchema(ci.ArgAt<string>(0), 1, 1, schemaString, SchemaType.Avro, new List<SchemaReference>())));
        _mockRegistry.LookupSchemaAsync(Arg.Any<string>(), Arg.Any<Schema>(), Arg.Any<bool>(), Arg.Any<bool>()).Returns(ci => Task.FromResult(new RegisteredSchema(ci.ArgAt<string>(0), 1, 1, schemaString, SchemaType.Avro, new List<SchemaReference>())));
        _mockRegistry.GetSchemaAsync(Arg.Any<int>(), Arg.Any<string>()).Returns(Task.FromResult(schema));
        _mockRegistry.GetSchemaBySubjectAndIdAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<string>()).Returns(Task.FromResult(schema));
        _mockRegistry.GetLatestSchemaAsync(Arg.Any<string>()).Returns(ci => Task.FromResult(new RegisteredSchema(ci.ArgAt<string>(0), 1, 1, schemaString, SchemaType.Avro, new List<SchemaReference>())));
        _mockRegistry.MaxCachedSchemas.Returns(1000);

        using (var adminClient = new AdminClientBuilder(new AdminClientConfig { BootstrapServers = fixture.KafkaContainer.GetBootstrapAddress() }).Build())
        {
            await adminClient.CreateTopicsAsync([
                new TopicSpecification
                {
                    Name = _topicName,
                    NumPartitions = 1,
                    ReplicationFactor = 1,
                },
                new TopicSpecification
                {
                    Name = _dlqTopicName,
                    NumPartitions = 1,
                    ReplicationFactor = 1,
                },
            ]);
        }

        _scrapperFactory = new WebApplicationFactory<ScrapperApiMarker>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", fixture.DbContainer.GetConnectionString());
            builder.UseSetting("access-type", "ORM");
            builder.UseSetting("NotificationType", "Kafka");
            builder.UseSetting("Kafka:BootstrapServers", fixture.KafkaContainer.GetBootstrapAddress());
            builder.UseSetting("Kafka:SchemaRegistryUrl", "http://localhost:8082");
            builder.UseSetting("Kafka:MessageFormat", "Json");
            builder.UseSetting("Kafka:TopicName", _topicName);

            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<ISchemaRegistryClient>(_mockRegistry);
                var hostServices = services.Where(d => d.ServiceType == typeof(IHostedService)).ToList();
                foreach (var descriptor in hostServices.Where(d => d.ImplementationType != typeof(OutboxRelayService)))
                {
                    services.Remove(descriptor);
                }
            });
        });

        _dlqConsumer = new ConsumerBuilder<string, string>(
            new ConsumerConfig
            {
                BootstrapServers = fixture.KafkaContainer.GetBootstrapAddress(),
                GroupId = $"dlq-test-group-{Guid.NewGuid()}",
                AutoOffsetReset = AutoOffsetReset.Earliest,
            }
        ).Build();
        DlqConsumer.Subscribe(_dlqTopicName);
    }

    public async Task DisposeAsync()
    {
        _dlqConsumer?.Close();
        _dlqConsumer?.Dispose();
        if (_scrapperFactory != null)
        {
            await _scrapperFactory.DisposeAsync();
        }

        if (_botFactory != null)
        {
            await _botFactory.DisposeAsync();
        }
    }

    private WebApplicationFactory<BotApiMarker> CreateBotFactory(Action<IServiceCollection>? configureServices = null)
    {
        return new WebApplicationFactory<BotApiMarker>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("NotificationType", "Kafka");
            builder.UseSetting("Kafka:BootstrapServers", fixture.KafkaContainer.GetBootstrapAddress());
            builder.UseSetting("Kafka:SchemaRegistryUrl", "http://localhost:8082");
            builder.UseSetting("Kafka:MessageFormat", "Json");
            builder.UseSetting("Kafka:GroupId", $"bot-test-group-{Guid.NewGuid()}");
            builder.UseSetting("Kafka:TopicName", _topicName);
            builder.UseSetting("Kafka:DlqTopicName", _dlqTopicName);
            builder.UseSetting("Kafka:MaxRetryCount", "1");

            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<ISchemaRegistryClient>(_mockRegistry);
                var hosts = services.Where(d => d.ServiceType == typeof(IHostedService)).ToList();
                foreach (var h in hosts.Where(h => h.ImplementationType?.Name == "BotPollingService" || h.ImplementationType?.Name == "NotificationSenderService"))
                {
                    services.Remove(h);
                }

                services.AddSingleton(Substitute.For<ITelegramBotClient>());
                configureServices?.Invoke(services);
            });
        });
    }

    [Fact]
    public async Task Test1_E2EHappyPath_ScrapperToBot()
    {
        _botFactory = CreateBotFactory();
        BotFactory.CreateClient();

        using var scrapperScope = ScrapperFactory.Services.CreateScope();
        var outboxRepo = scrapperScope.ServiceProvider.GetRequiredService<IOutboxRepository>();
        var dbContext = scrapperScope.ServiceProvider.GetRequiredService<AppDbContext>();

        var testEvent = new LinkUpdate
        {
            Id = 1,
            Url = "https://test.com",
            Description = "Test update",
            ChatIds = new[] { 1L },
        };
        var messageId = Guid.NewGuid();

        await outboxRepo.AddAsync(
            new OutboxMessage
            {
                Id = messageId,
                EventType = OutboxEventType.LinkUpdate,
                Payload = JsonSerializer.Serialize(testEvent),
                CreatedAt = DateTime.UtcNow,
            }
        );
        await dbContext.SaveChangesAsync();

        var botQueue = BotFactory.Services.GetRequiredService<NotificationQueue>();
        var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(15));

        var received = await botQueue.Reader.ReadAsync(cancellation.Token);

        Assert.Equal(1L, received.ChatId);
        Assert.Contains("https://test.com", received.MessageText);
    }

    [Fact]
    public async Task Test2_TransactionalOutbox_RollbackShouldNotSendToKafka()
    {
        using var scrapperScope = ScrapperFactory.Services.CreateScope();
        var dbContext = scrapperScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var outboxRepo = scrapperScope.ServiceProvider.GetRequiredService<IOutboxRepository>();

        var messageId = Guid.NewGuid();
        var tx = await dbContext.Database.BeginTransactionAsync();
        await outboxRepo.AddAsync(
            new OutboxMessage
            {
                Id = messageId,
                EventType = OutboxEventType.LinkUpdate,
                Payload = "{\"Id\":2,\"Url\":\"tx-fail\",\"Description\":\"Test\",\"ChatIds\":[2]}",
                CreatedAt = DateTime.UtcNow,
            }
        );
        await dbContext.SaveChangesAsync();
        await tx.RollbackAsync();

        dbContext.ChangeTracker.Clear();

        var msg = await dbContext.OutboxMessages.FindAsync(messageId);
        Assert.Null(msg);
    }

    [Fact]
    public async Task Test3_IdempotentConsumer_DuplicateMessagesIgnored()
    {
        _botFactory = CreateBotFactory();
        BotFactory.CreateClient();
        var botQueue = BotFactory.Services.GetRequiredService<NotificationQueue>();

        using var scrapperScope = ScrapperFactory.Services.CreateScope();
        var messageSender = scrapperScope.ServiceProvider.GetRequiredService<IMessageSender>();

        var update = new LinkUpdate
        {
            Id = 3L,
            Url = "idempotent",
            Description = "duplicate msg",
            ChatIds = [3L],
        };

        var eventId = Guid.NewGuid();
        await messageSender.SendAsync(update, eventId);
        await messageSender.SendAsync(update, eventId);

        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var receivedCount = 0;
        try
        {
            while (await botQueue.Reader.WaitToReadAsync(cts.Token))
            {
                await botQueue.Reader.ReadAsync(cts.Token);
                receivedCount++;
                if (receivedCount >= 2)
                {
                    break;
                }
            }
        }
        catch (OperationCanceledException) { }

        Assert.Equal(1, receivedCount);
    }

    [Fact]
    public async Task Test4_DeadLetterQueue_RetriesAndValidation()
    {
        var mockQueue = Substitute.For<NotificationQueue>();
        mockQueue.EnqueueAsync(Arg.Any<NotificationMessage>(), Arg.Any<CancellationToken>()).Throws(new Exception("Business Error"));

        _botFactory = CreateBotFactory(services => services.AddSingleton(mockQueue));
        BotFactory.CreateClient();

        using var scrapperScope = ScrapperFactory.Services.CreateScope();
        var messageSender = scrapperScope.ServiceProvider.GetRequiredService<IMessageSender>();

        var invalidUpdate = new LinkUpdate
        {
            Id = 4L,
            Url = "",
            Description = "Validation Failed",
            ChatIds = [4L],
        };
        await messageSender.SendAsync(invalidUpdate, Guid.NewGuid());

        var validUpdate = new LinkUpdate
        {
            Id = 5L,
            Url = "business",
            Description = "Business Fail",
            ChatIds = [5L],
        };
        await messageSender.SendAsync(validUpdate, Guid.NewGuid());

        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var dlqMessages = new List<ConsumeResult<string, string>>();
        while (dlqMessages.Count < 2)
        {
            try
            {
                var result = DlqConsumer.Consume(cts.Token);
                if (result != null)
                {
                    dlqMessages.Add(result);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        Assert.Equal(2, dlqMessages.Count);
        Assert.Contains(dlqMessages, m => m.Message.Key == "4");
        Assert.Contains(dlqMessages, m => m.Message.Key == "5");
    }

    [Fact]
    public async Task Test5_DeadLetterQueue_DeserializationError()
    {
        _botFactory = CreateBotFactory();
        BotFactory.CreateClient();

        using var producer = new ProducerBuilder<string, string>(new ProducerConfig { BootstrapServers = fixture.KafkaContainer.GetBootstrapAddress() }).Build();

        await producer.ProduceAsync(_topicName, new Message<string, string> { Key = "bad-json", Value = "not a json payload" });

        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        ConsumeResult<string, string>? dlqMessage = null;

        while (dlqMessage == null)
        {
            try
            {
                var result = DlqConsumer.Consume(cts.Token);
                if (result?.Message.Key == "bad-json")
                {
                    dlqMessage = result;
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        Assert.NotNull(dlqMessage);
        Assert.Contains(dlqMessage.Message.Headers, h => h.Key == "x-dead-letter-reason" && Encoding.UTF8.GetString(h.GetValueBytes()) == "Deserialization Error");
    }
}
