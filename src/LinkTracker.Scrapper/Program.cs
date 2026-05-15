using System.Net;
using System.Threading.RateLimiting;
using Confluent.SchemaRegistry;
using Dapper;
using LinkTracker.Scrapper.Clients;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.DataAccess.Orm.Orm;
using LinkTracker.Scrapper.DataAccess.Sql.Sql;
using LinkTracker.Scrapper.Extensions;
using LinkTracker.Scrapper.Filters;
using LinkTracker.Scrapper.Options;
using LinkTracker.Scrapper.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using Quartz;

var builder = WebApplication.CreateBuilder(args);

DefaultTypeMap.MatchNamesWithUnderscores = true;
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string is missing");
builder.Services.AddNpgsqlDataSource(connectionString);

builder.Services.AddOptions<ScrapperOptions>().Bind(builder.Configuration).ValidateOnStart();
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
var rateLimitingOptions = builder.Configuration.GetSection("RateLimiting").Get<IpRateLimitingOptions>() ?? new IpRateLimitingOptions();
var httpResilienceOptions = builder.Configuration.GetSection("HttpResilience").Get<OutgoingHttpResilienceOptions>() ?? new OutgoingHttpResilienceOptions();

builder
    .Services.AddOptions<ValkeyOptions>()
    .Bind(builder.Configuration.GetSection("Valkey"))
    .Validate(options => !options.Enabled || !string.IsNullOrWhiteSpace(options.Configuration), "Требуется настройка Valkey, когда Valkey включён.")
    .Validate(options => !options.Enabled || options.Ttl > TimeSpan.Zero, "Valkey TTL должен быть больше 0")
    .ValidateOnStart();

builder
    .Services.AddOptions<OutboxOptions>()
    .Bind(builder.Configuration.GetSection("Outbox"))
    .Validate(options => options.BatchSize > 0, "Outbox:BatchSize должен быть больше 0")
    .Validate(options => options.MaxAttempts > 0, "Outbox:MaxAttempts должен быть больше 0")
    .Validate(options => options.LockTtl > TimeSpan.Zero, "Outbox:LockTtl должен быть больше 0")
    .Validate(options => options.PollInterval > TimeSpan.Zero, "Outbox:PollInterval должен быть больше 0")
    .ValidateOnStart();

builder.Services.AddSingleton<ILinksCacheService, ValkeyLinksCacheService>();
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

var scrapperOptions = builder.Configuration.Get<ScrapperOptions>() ?? new ScrapperOptions();

switch (scrapperOptions.AccessType)
{
    case DataAccessType.SQL:
        builder.Services.AddScoped<ISqlTransactionContext, SqlTransactionContext>();
        builder.Services.AddScoped<IUnitOfWork, SqlUnitOfWork>();
        builder.Services.AddScoped<ILinkRepository, SqlLinkRepository>();
        builder.Services.AddScoped<ITgChatRepository, SqlTgChatRepository>();
        builder.Services.AddScoped<ITagRepository, SqlTagRepository>();
        builder.Services.AddScoped<IOutboxRepository, SqlOutboxRepository>();
        break;
    case DataAccessType.ORM:
        builder.Services.AddDbContext<AppDbContext>(
            (sp, options) =>
            {
                var dataSource = sp.GetRequiredService<NpgsqlDataSource>();
                options.UseNpgsql(dataSource).UseSnakeCaseNamingConvention();
            }
        );
        builder.Services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        builder.Services.AddScoped<ITgChatRepository, OrmTgChatRepository>();
        builder.Services.AddScoped<ILinkRepository, OrmLinkRepository>();
        builder.Services.AddScoped<ITagRepository, OrmTagRepository>();
        builder.Services.AddScoped<IOutboxRepository, OrmOutboxRepository>();
        break;
    default:
        throw new InvalidOperationException("Неизвестный тип доступа к БД. Укажите 'SQL' или 'ORM' в конфигурации.");
}

builder
    .Services.AddOptions<KafkaOptions>()
    .Bind(builder.Configuration.GetSection("Kafka"))
    .Validate(options => Enum.IsDefined(options.MessageFormat), "Kafka:MessageFormat должен быть Json или Avro")
    .Validate(options => !string.IsNullOrWhiteSpace(options.BootstrapServers), "Kafka:BootstrapServers не должен быть пустым")
    .Validate(options => !string.IsNullOrWhiteSpace(options.TopicName), "Kafka:TopicName не должен быть пустым")
    .Validate(options => options.MessageSendMaxRetries >= 0, "Kafka:MessageSendMaxRetries должен быть больше или равен 0")
    .ValidateOnStart();
switch (scrapperOptions.NotificationType)
{
    case NotificationTransport.Kafka:
        builder.Services.AddSingleton<IMessageSender, KafkaMessageSender>();
        break;
    case NotificationTransport.HTTP:
        builder.Services.AddScoped<IMessageSender, BotUpdateSender>();
        break;
    case NotificationTransport.Fallback:
        builder.Services.AddScoped<IHttpNotificationSender, BotUpdateSender>();
        builder.Services.AddSingleton<IKafkaNotificationSender, KafkaMessageSender>();
        builder.Services.AddScoped<IMessageSender, FallbackMessageSender>();
        break;
    default:
        throw new InvalidOperationException("Неизвестный тип транспорта уведомлений. Укажите 'Kafka', 'HTTP' или 'Fallback' в конфигурации.");
}

builder.Services.Configure<GithubOptions>(builder.Configuration.GetSection("GithubOptions"));
builder.Services.Configure<StackOverflowOptions>(builder.Configuration.GetSection("StackOverflowOptions"));
builder.Services.Configure<BotClientOptions>(builder.Configuration.GetSection("BotClient"));
builder
    .Services.AddOptions<SchedulerOptions>()
    .Bind(builder.Configuration.GetSection("Scheduler"))
    .ValidateDataAnnotations()
    .Validate(options => options.Interval > TimeSpan.Zero, "Интервал должен быть больше 0")
    .Validate(options => options.ExpirationTime > TimeSpan.Zero, "ExpirationTime должен быть больше 0")
    .ValidateOnStart();
builder.Services.AddQuartz(q =>
{
    var schedulerOptions = builder.Configuration.GetSection("Scheduler").Get<SchedulerOptions>() ?? new SchedulerOptions();

    var jobKey = new JobKey(nameof(LinkUpdaterJob));
    q.AddJob<LinkUpdaterJob>(opts => opts.WithIdentity(jobKey));

    q.AddTrigger(opts => opts.ForJob(jobKey).WithIdentity($"{nameof(LinkUpdaterJob)}-trigger").WithSimpleSchedule(x => x.WithInterval(schedulerOptions.Interval).RepeatForever()));
});
builder.Services.AddQuartzHostedService(q => q.WaitForJobsToComplete = true);
builder
    .Services.AddHttpClient<IGithubClient, GithubClient>(
        (sp, client) =>
        {
            var githubOptions = sp.GetRequiredService<IOptions<GithubOptions>>().Value;

            if (string.IsNullOrWhiteSpace(githubOptions.BaseAddress))
            {
                throw new InvalidOperationException("GitHub URL не настроен в appsettings.json");
            }

            client.BaseAddress = new Uri(githubOptions.BaseAddress);
            client.DefaultRequestHeaders.Add("User-Agent", "LinkTracker-Scrapper");

            if (!string.IsNullOrWhiteSpace(githubOptions.Token))
            {
                client.DefaultRequestHeaders.Add("Authorization", $"Bearer {githubOptions.Token}");
            }
        }
    )
    .AddConfiguredStandardResilienceHandler(httpResilienceOptions);

builder
    .Services.AddHttpClient<IBotClient, BotClient>(
        (sp, client) =>
        {
            var botOptions = sp.GetRequiredService<IOptions<BotClientOptions>>().Value;

            if (string.IsNullOrWhiteSpace(botOptions.BaseAddress))
            {
                throw new InvalidOperationException("Bot URL не настроен");
            }

            client.BaseAddress = new Uri(botOptions.BaseAddress);
        }
    )
    .AddConfiguredStandardResilienceHandler(httpResilienceOptions);

builder.Services.AddScoped<ILinkUpdateSourceHandler, GithubLinkUpdateSourceHandler>();
builder.Services.AddScoped<ILinkUpdateSourceHandler, StackOverflowLinkUpdateSourceHandler>();
builder
    .Services.AddHttpClient<IStackOverflowClient, StackOverflowClient>(
        (sp, client) =>
        {
            var soOptions = sp.GetRequiredService<IOptions<StackOverflowOptions>>().Value;

            if (string.IsNullOrWhiteSpace(soOptions.BaseAddress))
            {
                throw new InvalidOperationException("StackOverflow URL не настроен в appsettings.json");
            }

            client.BaseAddress = new Uri(soOptions.BaseAddress);

            client.DefaultRequestHeaders.Add("User-Agent", "LinkTracker-Scrapper");
        }
    )
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate })
    .AddConfiguredStandardResilienceHandler(httpResilienceOptions);
builder.Services.AddSingleton<ISchemaRegistryClient>(sp =>
{
    var options = sp.GetRequiredService<IOptions<KafkaOptions>>().Value;

    var registryUrl = options.SchemaRegistryUrl ?? "http://localhost:8082";

    var config = new SchemaRegistryConfig { Url = registryUrl };
    return new CachedSchemaRegistryClient(config);
});
builder.Services.AddScoped<ITgChatService, TgChatService>();
builder.Services.AddScoped<ILinkService, LinkService>();
builder.Services.AddScoped<ITagService, TagService>();
if (scrapperOptions.NotificationType != NotificationTransport.HTTP)
{
    builder.Services.AddHostedService<OutboxRelayService>();
}
builder.Services.AddControllers(options =>
{
    options.Filters.Add<GlobalExceptionFilter>();
});
var app = builder.Build();

app.UseHttpsRedirection();
app.UseRateLimiter();
app.MapControllers();

app.Run();

namespace LinkTracker.Scrapper
{
    public class ScrapperApiMarker { }
}
