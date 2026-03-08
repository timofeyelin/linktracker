using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Commands;
using LinkTracker.Bot.Configuration;
using LinkTracker.Bot.Repositories;
using LinkTracker.Bot.Services;
using Microsoft.Extensions.Options;
using Telegram.Bot;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<BotConfiguration>(builder.Configuration.GetSection(nameof(BotConfiguration)));
builder.Services.AddHttpClient("telegram_bot_client").RemoveAllLoggers()
    .AddTypedClient<ITelegramBotClient>((httpClient, sp) =>
    {
        var botConfig = sp.GetRequiredService<IOptions<BotConfiguration>>().Value;

        return string.IsNullOrWhiteSpace(botConfig.BotToken) ? throw new InvalidOperationException("Токен бота не найден!") : new TelegramBotClient(botConfig.BotToken, httpClient);
    });
builder.Services.AddTransient<IBotCommand, StartCommand>();
builder.Services.AddTransient<IBotCommand, HelpCommand>();
builder.Services.AddTransient<IBotCommand, ListCommand>();
builder.Services.AddTransient<IBotCommand, UntrackCommand>();
builder.Services.AddTransient<IBotCommand, TrackCommand>();
builder.Services.AddTransient<IBotCommand, CancelCommand>();
builder.Services.AddSingleton<UpdateHandler>();
builder.Services.AddSingleton<IUserStateManager, InMemoryUserStateManager>();
builder.Services.AddSingleton<ICommandProvider, CommandProvider>();
builder.Services.AddSingleton<ILinkRepository, InMemoryLinkRepository>();
builder.Services.AddHostedService<BotPollingService>();
builder.Services.AddControllers();
var app = builder.Build();


app.MapGet("/", () => "LinkTracker Bot is working...");

app.Run();
