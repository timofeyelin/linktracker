using LinkTracker.Scrapper;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.DataAccess.Orm.Orm;
using LinkTracker.Scrapper.DataAccess.Sql.Sql;
using LinkTracker.Scrapper.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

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
}
