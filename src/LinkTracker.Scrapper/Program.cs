using System.Net;
using LinkTracker.Scrapper.Abstractions;
using LinkTracker.Scrapper.Clients;
using LinkTracker.Scrapper.Configuration;
using LinkTracker.Scrapper.Filters;
using LinkTracker.Scrapper.Repositories;
using LinkTracker.Scrapper.Services;
using Microsoft.Extensions.Options;
using Quartz;

var builder = WebApplication.CreateBuilder(args);
builder.Services.Configure<GithubOptions>(builder.Configuration.GetSection("GithubOptions"));
builder.Services.Configure<StackOverflowOptions>(builder.Configuration.GetSection("StackOverflowOptions"));
builder.Services.Configure<BotClientOptions>(builder.Configuration.GetSection("BotClient"));
builder.Services.Configure<SchedulerOptions>(builder.Configuration.GetSection("Scheduler"));
builder.Services.AddQuartz(q =>
{
    var schedulerOptions = builder.Configuration.GetSection("Scheduler").Get<SchedulerOptions>();
    var interval = schedulerOptions?.Interval ?? TimeSpan.FromSeconds(30);

    var jobKey = new JobKey(nameof(LinkUpdaterJob));

    q.AddJob<LinkUpdaterJob>(opts => opts.WithIdentity(jobKey));

    q.AddTrigger(opts => opts.ForJob(jobKey).WithIdentity($"{nameof(LinkUpdaterJob)}-trigger").WithSimpleSchedule(x => x.WithInterval(interval).RepeatForever()));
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
    .AddStandardResilienceHandler();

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
    .AddStandardResilienceHandler();
;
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
    .AddStandardResilienceHandler();

builder.Services.AddSingleton<ITgChatRepository, InMemoryTgChatRepository>();
builder.Services.AddSingleton<ILinkRepository, InMemoryLinkRepository>();
builder.Services.AddScoped<ITgChatService, TgChatService>();
builder.Services.AddScoped<ILinkService, LinkService>();
builder.Services.AddControllers(options =>
{
    options.Filters.Add<GlobalExceptionFilter>();
});
var app = builder.Build();

app.UseHttpsRedirection();
app.MapControllers();

app.Run();

namespace LinkTracker.Scrapper
{
    public class ScrapperApiMarker { }
}
