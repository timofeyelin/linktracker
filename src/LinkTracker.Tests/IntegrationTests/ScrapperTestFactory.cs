using Dapper;
using LinkTracker.Scrapper;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Testcontainers.PostgreSql;

namespace LinkTracker.Tests.IntegrationTests;

public class ScrapperTestFactory : WebApplicationFactory<ScrapperApiMarker>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _dbContainer = new PostgreSqlBuilder("postgres:15-alpine").WithDatabase("scrapper_test").WithUsername("postgres").WithPassword("postgres").Build();
    private string _accessType = "ORM";

    public async Task InitializeAsync()
    {
        await _dbContainer.StartAsync();

        var migrationFilePath = Path.Combine(AppContext.BaseDirectory, "migrations", "001-initial-schema.sql");

        if (File.Exists(migrationFilePath))
        {
            var sql = await File.ReadAllTextAsync(migrationFilePath);
            await using var connection = new NpgsqlConnection(_dbContainer.GetConnectionString());
            await connection.ExecuteAsync(sql);
        }
        else
        {
            throw new FileNotFoundException($"Файл миграции не найден по пути: {migrationFilePath}");
        }
    }

    public new async Task DisposeAsync()
    {
        await _dbContainer.DisposeAsync();
    }

    public ScrapperTestFactory WithAccessType(string accessType)
    {
        _accessType = accessType;
        return this;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((context, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?> { { "ConnectionStrings:DefaultConnection", _dbContainer.GetConnectionString() }, { "access-type", _accessType } });
            }
        );

        builder.ConfigureServices(services =>
        {
            var quartzDescriptors = services.Where(d => d.ServiceType == typeof(IHostedService)).ToList();
            foreach (var descriptor in quartzDescriptors)
            {
                services.Remove(descriptor);
            }
        });
    }
}