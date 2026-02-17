using LinkTracker.Bot.Configuration;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<BotConfiguration>(builder.Configuration.GetSection("BotConfiguration"));



var app = builder.Build();


app.MapGet("/", () => "LinkTracker Bot is working...");

app.Run();
