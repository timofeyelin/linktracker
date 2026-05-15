using System.Threading.RateLimiting;
using Confluent.SchemaRegistry;
using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Clients;
using LinkTracker.Bot.Commands;
using LinkTracker.Bot.Commands.Handlers;
using LinkTracker.Bot.Extensions;
using LinkTracker.Bot.Options;
using LinkTracker.Bot.Services;
using Microsoft.Extensions.Options;
using Telegram.Bot;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOptions<BotApplicationOptions>().Bind(builder.Configuration).ValidateOnStart();
builder
    .Services.AddOptions<OutgoingHttpResilienceOptions>()
    .Bind(builder.Configuration.GetSection("HttpResilience"))
    .Validate(options => Enum.IsDefined(options.Retry.BackoffType), "HttpResilience:Retry:BackoffType должен быть Constant или Exponential")
    .Validate(options => options.TotalRequestTimeout > TimeSpan.Zero, "HttpResilience:TotalRequestTimeout должен быть больше 0")
    .Validate(options => options.AttemptTimeout > TimeSpan.Zero, "HttpResilience:AttemptTimeout должен быть больше 0")
    .Validate(options => options.Retry.MaxRetryAttempts > 0, "HttpResilience:Retry:MaxRetryAttempts должен быть больше 0")
    .Validate(options => options.Retry.Delay > TimeSpan.Zero, "HttpResilience:Retry:Delay должен быть больше 0")
    .Validate(options => options.Retry.RetryableStatusCodes.Length > 0, "HttpResilience:Retry:RetryableStatusCodes не должен быть пустым")
    .Validate(options => options.CircuitBreaker.FailureRateThreshold is > 0 and <= 100, "HttpResilience:CircuitBreaker:FailureRateThreshold должен быть от 1 до 100")
    .Validate(options => options.CircuitBreaker.MinimumThroughput > 0, "HttpResilience:CircuitBreaker:MinimumThroughput должен быть больше 0")
    .Validate(options => options.CircuitBreaker.SamplingDuration > TimeSpan.Zero, "HttpResilience:CircuitBreaker:SamplingDuration должен быть больше 0")
    .Validate(options => options.CircuitBreaker.BreakDuration > TimeSpan.Zero, "HttpResilience:CircuitBreaker:BreakDuration должен быть больше 0")
    .ValidateOnStart();
builder
    .Services.AddOptions<IpRateLimitingOptions>()
    .Bind(builder.Configuration.GetSection("RateLimiting"))
    .Validate(options => options.PermitLimit > 0, "RateLimiting:PermitLimit должен быть больше 0")
    .Validate(options => options.Window > TimeSpan.Zero, "RateLimiting:Window должен быть больше 0")
    .Validate(options => options.QueueLimit >= 0, "RateLimiting:QueueLimit должен быть больше или равен 0")
    .ValidateOnStart();
builder.Services.Configure<BotOptions>(builder.Configuration.GetSection(nameof(BotOptions)));
builder.Services.Configure<ScrapperClientOptions>(builder.Configuration.GetSection(nameof(ScrapperClientOptions)));
builder
    .Services.AddOptions<KafkaOptions>()
    .Bind(builder.Configuration.GetSection("Kafka"))
    .Validate(options => Enum.IsDefined(options.MessageFormat), "Kafka:MessageFormat должен быть Json или Avro")
    .Validate(options => !string.IsNullOrWhiteSpace(options.BootstrapServers), "Kafka:BootstrapServers не должен быть пустым")
    .Validate(options => !string.IsNullOrWhiteSpace(options.TopicName), "Kafka:TopicName не должен быть пустым")
    .Validate(options => !string.IsNullOrWhiteSpace(options.DlqTopicName), "Kafka:DlqTopicName не должен быть пустым")
    .Validate(options => options.MaxRetryCount > 0, "Kafka:MaxRetryCount должен быть больше 0")
    .ValidateOnStart();
var applicationOptions = builder.Configuration.Get<BotApplicationOptions>() ?? new BotApplicationOptions();
var rateLimitingOptions = builder.Configuration.GetSection("RateLimiting").Get<IpRateLimitingOptions>() ?? new IpRateLimitingOptions();
var httpResilienceOptions = builder.Configuration.GetSection("HttpResilience").Get<OutgoingHttpResilienceOptions>() ?? new OutgoingHttpResilienceOptions();

builder.Services.AddMemoryCache();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
    {
        var remoteIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        return RateLimitPartition.GetFixedWindowLimiter(
            remoteIp,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = rateLimitingOptions.PermitLimit,
                Window = rateLimitingOptions.Window,
                QueueLimit = rateLimitingOptions.QueueLimit,
                AutoReplenishment = true,
            }
        );
    });
});

builder
    .Services.AddHttpClient("telegram_bot_client")
    .RemoveAllLoggers()
    .AddTypedClient<ITelegramBotClient>(
        (httpClient, sp) =>
        {
            var botConfig = sp.GetRequiredService<IOptions<BotOptions>>().Value;

            return string.IsNullOrWhiteSpace(botConfig.BotToken) ? throw new InvalidOperationException("Токен бота не найден!") : new TelegramBotClient(botConfig.BotToken, httpClient);
        }
    );
builder
    .Services.AddHttpClient<IScrapperClient, ScrapperClient>(
        (sp, client) =>
        {
            var opts = sp.GetRequiredService<IOptions<ScrapperClientOptions>>().Value;
            client.BaseAddress = new Uri(opts.BaseAddress);
        }
    )
    .AddConfiguredStandardResilienceHandler(httpResilienceOptions);

builder.Services.AddSingleton<NotificationQueue>();

if (applicationOptions.NotificationType is NotificationTransport.Kafka or NotificationTransport.Fallback)
{
    builder.Services.AddHostedService<KafkaConsumerService>();
}

builder.Services.AddSingleton<ISchemaRegistryClient>(sp =>
{
    var options = sp.GetRequiredService<IOptions<KafkaOptions>>().Value;

    var registryUrl = options.SchemaRegistryUrl ?? "http://localhost:8082";

    var config = new SchemaRegistryConfig { Url = registryUrl };
    return new CachedSchemaRegistryClient(config);
});
builder.Services.AddTransient<IBotCommand, StartCommand>();
builder.Services.AddTransient<IBotCommand, HelpCommand>();
builder.Services.AddTransient<IBotCommand, ListCommand>();
builder.Services.AddTransient<IBotCommand, UntrackCommand>();
builder.Services.AddTransient<IBotCommand, TrackCommand>();
builder.Services.AddTransient<IBotCommand, CancelCommand>();
builder.Services.AddTransient<IStateHandler, TrackUrlHandler>();
builder.Services.AddTransient<IStateHandler, TrackTagsHandler>();
builder.Services.AddTransient<IStateHandler, TrackFiltersHandler>();
builder.Services.AddTransient<IStateHandler, UntrackUrlHandler>();
builder.Services.AddSingleton<UpdateHandler>();
builder.Services.AddSingleton<IUserStateManager, InMemoryUserStateManager>();
builder.Services.AddSingleton<ICommandProvider, CommandProvider>();
builder.Services.AddSingleton<IIdempotencyService, InMemoryIdempotencyService>();
builder.Services.AddHostedService<BotPollingService>();
builder.Services.AddHostedService<NotificationSenderService>();
builder.Services.AddControllers();
var app = builder.Build();

app.UseRateLimiter();
app.MapControllers();
app.Run();

namespace LinkTracker.Bot
{
    public class BotApiMarker { }
}
