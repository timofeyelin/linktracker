using Confluent.SchemaRegistry;
using LinkTracker.AiAgent.Abstractions;
using LinkTracker.AiAgent.Options;
using LinkTracker.AiAgent.Services;
using LinkTracker.Messaging.Contracts;
using Microsoft.Extensions.Options;

var builder = Host.CreateApplicationBuilder(args);

builder
    .Services.AddOptions<KafkaOptions>()
    .Bind(builder.Configuration.GetSection("Kafka"))
    .Validate(options => !string.IsNullOrWhiteSpace(options.BootstrapServers), "Kafka:BootstrapServers не должен быть пустым")
    .Validate(options => !string.IsNullOrWhiteSpace(options.GroupId), "Kafka:GroupId не должен быть пустым")
    .Validate(options => !string.IsNullOrWhiteSpace(options.RawTopicName), "Kafka:RawTopicName не должен быть пустым")
    .Validate(options => !string.IsNullOrWhiteSpace(options.ProcessedTopicName), "Kafka:ProcessedTopicName не должен быть пустым")
    .Validate(options => !string.IsNullOrWhiteSpace(options.DlqTopicName), "Kafka:DlqTopicName не должен быть пустым")
    .Validate(options => options.MaxRetryCount > 0, "Kafka:MaxRetryCount должен быть больше 0")
    .Validate(options => options.MessageSendMaxRetries >= 0, "Kafka:MessageSendMaxRetries должен быть больше или равен 0")
    .ValidateOnStart();

builder
    .Services.AddOptions<AiAgentOptions>()
    .Bind(builder.Configuration.GetSection("AiAgent"))
    .Validate(options => options.Filtering.MinLength >= 0, "AiAgent:Filtering:MinLength должен быть больше или равен 0")
    .Validate(options => options.Summarization.Threshold > 0, "AiAgent:Summarization:Threshold должен быть больше 0")
    .Validate(options => !string.IsNullOrWhiteSpace(options.Summarization.Model), "AiAgent:Summarization:Model не должен быть пустым")
    .Validate(options => options.Grouping.WindowMs > 0, "AiAgent:Grouping:WindowMs должен быть больше 0")
    .ValidateOnStart();

builder.Services.AddSingleton<IUpdateFilter, UpdateFilter>();
builder.Services.AddSingleton<IUpdateValidator, RawUpdateValidator>();
builder.Services.AddSingleton<IUpdateSummarizer, GeminiUpdateSummarizer>();
builder.Services.AddSingleton<IUpdatePrioritizer, KeywordUpdatePrioritizer>();
builder.Services.AddSingleton<IUpdateProcessor, UpdateProcessor>();
builder.Services.AddSingleton<ISchemaRegistryClient>(sp =>
{
    var kafkaOptions = sp.GetRequiredService<IOptions<KafkaOptions>>().Value;
    var registryUrl = kafkaOptions.SchemaRegistryUrl ?? KafkaDefaults.SchemaRegistryUrl;
    var config = new SchemaRegistryConfig { Url = registryUrl };
    return new CachedSchemaRegistryClient(config);
});
builder.Services.AddSingleton<KafkaUpdateProducer>();
builder.Services.AddSingleton<IProcessedUpdateProducer>(sp => sp.GetRequiredService<KafkaUpdateProducer>());
builder.Services.AddSingleton<IDeadLetterProducer>(sp => sp.GetRequiredService<KafkaUpdateProducer>());
builder.Services.AddSingleton<GroupedUpdatePublisher>();
builder.Services.AddSingleton<IProcessedUpdatePublisher>(sp => sp.GetRequiredService<GroupedUpdatePublisher>());
builder.Services.AddHostedService<KafkaRawUpdateConsumerService>();

var host = builder.Build();
host.Run();
