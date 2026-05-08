using LinkTracker.Scrapper;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.DataAccess.Orm.Orm;
using LinkTracker.Scrapper.DataAccess.Sql.Sql;
using LinkTracker.Scrapper.Options;
using LinkTracker.Scrapper.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace LinkTracker.Tests.IntegrationTests;

[Trait("Category", "Integration")]
[Trait("Group", "BotConfig")]
public class ConfigurationTests
{
    private static WebApplicationFactory<ScrapperApiMarker> CreateScrapperFactory(params (string Key, string Value)[] settings)
    {
        return CreateScrapperFactory(null, settings);
    }

    private static WebApplicationFactory<ScrapperApiMarker> CreateScrapperFactory(Action<IServiceCollection>? inspectServices, params (string Key, string Value)[] settings)
    {
        var baseFactory = new WebApplicationFactory<ScrapperApiMarker>();

        return baseFactory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Host=localhost;Database=fake");

            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }

            builder.ConfigureTestServices(services =>
            {
                var hostedServices = services.Where(d => d.ServiceType == typeof(IHostedService)).ToList();
                foreach (var descriptor in hostedServices)
                {
                    services.Remove(descriptor);
                }

                inspectServices?.Invoke(services);
            });
        });
    }

    private static async Task<ServiceDescriptor> GetMessageSenderDescriptorAsync(string? notificationType = null)
    {
        List<ServiceDescriptor> descriptors = [];
        var settings = notificationType == null ? Array.Empty<(string Key, string Value)>() : [("NotificationType", notificationType)];

        await using var factory = CreateScrapperFactory(services => descriptors = services.Where(d => d.ServiceType == typeof(IMessageSender)).ToList(), settings);

        _ = factory.Services;

        return Assert.Single(descriptors);
    }

    [Theory]
    [InlineData("SQL", typeof(SqlLinkRepository))]
    [InlineData("ORM", typeof(OrmLinkRepository))]
    public async Task AccessTypeConfiguration_ShouldResolveCorrectImplementation(string accessType, Type expectedType)
    {
        await using var factory = CreateScrapperFactory(("access-type", accessType));

        await using var scope = factory.Services.CreateAsyncScope();
        var resolvedRepository = scope.ServiceProvider.GetRequiredService<ILinkRepository>();

        Assert.IsType(expectedType, resolvedRepository);
    }

    [Fact]
    public async Task NotificationTypeConfiguration_ShouldUseFallbackByDefault()
    {
        var descriptor = await GetMessageSenderDescriptorAsync();

        Assert.Equal(typeof(FallbackMessageSender), descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }

    [Theory]
    [InlineData("Kafka", typeof(KafkaMessageSender))]
    [InlineData("kafka", typeof(KafkaMessageSender))]
    [InlineData("HTTP", typeof(BotUpdateSender))]
    [InlineData("http", typeof(BotUpdateSender))]
    [InlineData("Fallback", typeof(FallbackMessageSender))]
    [InlineData("fallback", typeof(FallbackMessageSender))]
    public async Task NotificationTypeConfiguration_ShouldResolveExpectedMessageSender(string notificationType, Type expectedType)
    {
        var descriptor = await GetMessageSenderDescriptorAsync(notificationType);

        Assert.Equal(expectedType, descriptor.ImplementationType);
        Assert.Equal(expectedType == typeof(KafkaMessageSender) ? ServiceLifetime.Singleton : ServiceLifetime.Scoped, descriptor.Lifetime);
    }

    [Fact]
    public async Task ReliabilityOptionsConfiguration_ShouldBindFromConfiguration()
    {
        await using var factory = CreateScrapperFactory(
            ("RateLimiting:PermitLimit", "7"),
            ("RateLimiting:Window", "00:00:11"),
            ("RateLimiting:QueueLimit", "0"),
            ("HttpResilience:TotalRequestTimeout", "00:00:09"),
            ("HttpResilience:AttemptTimeout", "00:00:02"),
            ("HttpResilience:Retry:MaxRetryAttempts", "4"),
            ("HttpResilience:Retry:Delay", "00:00:00.250"),
            ("HttpResilience:Retry:BackoffType", "Exponential"),
            ("HttpResilience:Retry:RetryableStatusCodes:0", "500"),
            ("HttpResilience:Retry:RetryableStatusCodes:1", "503"),
            ("HttpResilience:Retry:RetryableStatusCodes:2", "504"),
            ("HttpResilience:Retry:RetryableStatusCodes:3", "505"),
            ("HttpResilience:Retry:RetryableStatusCodes:4", "506"),
            ("HttpResilience:Retry:RetryableStatusCodes:5", "507"),
            ("HttpResilience:CircuitBreaker:FailureRateThreshold", "75"),
            ("HttpResilience:CircuitBreaker:MinimumThroughput", "3"),
            ("HttpResilience:CircuitBreaker:SamplingDuration", "00:00:06"),
            ("HttpResilience:CircuitBreaker:BreakDuration", "00:00:01")
        );

        var rateLimitingOptions = factory.Services.GetRequiredService<IOptions<IpRateLimitingOptions>>().Value;
        var resilienceOptions = factory.Services.GetRequiredService<IOptions<OutgoingHttpResilienceOptions>>().Value;

        Assert.Equal(7, rateLimitingOptions.PermitLimit);
        Assert.Equal(TimeSpan.FromSeconds(11), rateLimitingOptions.Window);
        Assert.Equal(0, rateLimitingOptions.QueueLimit);

        Assert.Equal(TimeSpan.FromSeconds(9), resilienceOptions.TotalRequestTimeout);
        Assert.Equal(TimeSpan.FromSeconds(2), resilienceOptions.AttemptTimeout);
        Assert.Equal(4, resilienceOptions.Retry.MaxRetryAttempts);
        Assert.Equal(TimeSpan.FromMilliseconds(250), resilienceOptions.Retry.Delay);
        Assert.Equal(HttpRetryBackoffType.Exponential, resilienceOptions.Retry.BackoffType);
        Assert.Equal([500, 503, 504, 505, 506, 507], resilienceOptions.Retry.RetryableStatusCodes);
        Assert.Equal(75, resilienceOptions.CircuitBreaker.FailureRateThreshold);
        Assert.Equal(3, resilienceOptions.CircuitBreaker.MinimumThroughput);
        Assert.Equal(TimeSpan.FromSeconds(6), resilienceOptions.CircuitBreaker.SamplingDuration);
        Assert.Equal(TimeSpan.FromSeconds(1), resilienceOptions.CircuitBreaker.BreakDuration);
    }
}