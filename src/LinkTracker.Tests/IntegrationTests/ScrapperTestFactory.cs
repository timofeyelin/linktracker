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
    private readonly string? _ciConnectionString;
    private readonly PostgreSqlContainer? _dbContainer;
    private string _accessType = "ORM";

    public ScrapperTestFactory()
    {
        _ciConnectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");

        if (string.IsNullOrEmpty(_ciConnectionString))
        {
            _dbContainer = new PostgreSqlBuilder("postgres:15-alpine")
                .WithDatabase("scrapper_test")
                .WithUsername("postgres")
                .WithPassword("postgres")
                .Build();
        }
    }

    public async Task InitializeAsync()
    {
        if (_dbContainer != null)
        {
            await _dbContainer.StartAsync();
        }

        var connectionString = _ciConnectionString ?? _dbContainer?.GetConnectionString();

        var migrationFilePath = Path.Combine(AppContext.BaseDirectory, "migrations", "001-initial-schema.sql");
        if (File.Exists(migrationFilePath))
        {
            var sql = await File.ReadAllTextAsync(migrationFilePath);
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync();
            await connection.ExecuteAsync(sql);
        }
    }

    public new async Task DisposeAsync()
    {
        if (_dbContainer != null)
        {
            await _dbContainer.DisposeAsync();
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var connectionString = _ciConnectionString ?? _dbContainer?.GetConnectionString();

        builder.ConfigureAppConfiguration((context, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?> { { "ConnectionStrings:DefaultConnection", connectionString }, { "access-type", _accessType } });
        });

        builder.ConfigureServices(services =>
        {
            var quartzDescriptors = services.Where(d => d.ServiceType == typeof(IHostedService)).ToList();
            foreach (var descriptor in quartzDescriptors)
            {
                services.Remove(descriptor);
            }
        });
    }

    public ScrapperTestFactory WithAccessType(string accessType)
    {
        _accessType = accessType;
        return this;
    }
}