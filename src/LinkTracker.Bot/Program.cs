using Confluent.SchemaRegistry;
using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Clients;
using LinkTracker.Bot.Commands;
using LinkTracker.Bot.Commands.Handlers;
using LinkTracker.Bot.Options;
using LinkTracker.Bot.Services;
using Microsoft.Extensions.Options;
using Telegram.Bot;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOptions<BotApplicationOptions>()
    .Bind(builder.Configuration)
    .ValidateOnStart();
builder.Services.Configure<BotOptions>(builder.Configuration.GetSection(nameof(BotOptions)));
builder.Services.Configure<ScrapperClientOptions>(builder.Configuration.GetSection(nameof(ScrapperClientOptions)));
builder.Services.Configure<KafkaOptions>(builder.Configuration.GetSection("Kafka"));
var applicationOptions = builder.Configuration.Get<BotApplicationOptions>() ?? new BotApplicationOptions();

builder.Services.AddMemoryCache();

builder
    .Services.AddHttpClient("telegram_bot_client")
    .RemoveAllLoggers()
    .AddTypedClient<ITelegramBotClient>((httpClient, sp) =>
        {
            var botConfig = sp.GetRequiredService<IOptions<BotOptions>>().Value;

            return string.IsNullOrWhiteSpace(botConfig.BotToken) ? throw new InvalidOperationException("Токен бота не найден!") : new TelegramBotClient(botConfig.BotToken, httpClient);
        }
    );
builder.Services.AddHttpClient<IScrapperClient, ScrapperClient>((sp, client) =>
    {
        var opts = sp.GetRequiredService<IOptions<ScrapperClientOptions>>().Value;
        client.BaseAddress = new Uri(opts.BaseAddress);
        client.Timeout = TimeSpan.FromSeconds(10);
    }
);

builder.Services.AddSingleton<NotificationQueue>();

if (applicationOptions.NotificationType == NotificationTransport.Kafka)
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

app.MapControllers();
app.Run();

namespace LinkTracker.Bot
{
    public class BotApiMarker
    {
    }
}
