using LinkTracker.Scrapper;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.DataAccess.Orm.Orm;
using LinkTracker.Scrapper.DataAccess.Sql.Sql;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LinkTracker.Tests.IntegrationTests;

public class ConfigurationTests
{
    [Trait("Category", "Integration")]
    [Theory]
    [InlineData("SQL", typeof(SqlLinkRepository))]
    [InlineData("ORM", typeof(OrmLinkRepository))]
    public void AccessTypeConfiguration_ShouldResolveCorrectImplementation(string accessType, Type expectedType)
    {
        using var baseFactory = new WebApplicationFactory<ScrapperApiMarker>();

        using var factory = baseFactory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("access-type", accessType);
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Host=localhost;Database=fake");
            builder.ConfigureTestServices(services =>
            {
                var hostedServices = services.Where(d => d.ServiceType == typeof(IHostedService)).ToList();
                foreach (var descriptor in hostedServices)
                {
                    services.Remove(descriptor);
                }
            });
        });

        using var scope = factory.Services.CreateScope();
        var resolvedRepository = scope.ServiceProvider.GetRequiredService<ILinkRepository>();

        Assert.IsType(expectedType, resolvedRepository);
    }
}
