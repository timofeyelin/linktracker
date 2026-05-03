using Dapper;
using LinkTracker.Scrapper;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Testcontainers.PostgreSql;

namespace LinkTracker.Tests.IntegrationTests;

public class ScrapperTestFactory : WebApplicationFactory<ScrapperApiMarker>, IAsyncLifetime
{
    private readonly string? _ciConnectionString;
    private readonly PostgreSqlContainer? _dbContainer;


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

        var migrationsPath = Path.Combine(AppContext.BaseDirectory, "migrations");
        if (Directory.Exists(migrationsPath))
        {
            var migrationFiles = Directory.GetFiles(migrationsPath, "*.sql").OrderBy(f => f).ToList();

            if (migrationFiles.Count == 0)
            {
                throw new Exception($"Папка найдена, но SQL-файлы не обнаружены по пути: {migrationsPath}");
            }

            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync();

            foreach (var filePath in migrationFiles)
            {
                var sql = await File.ReadAllTextAsync(filePath);
                await connection.ExecuteAsync(sql);
            }
        }
        else
        {
            throw new DirectoryNotFoundException($"Папка с миграциями не найдена! Проверьте, что файлы копируются в: {migrationsPath}");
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

        if (connectionString != null)
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", connectionString);
        }

        builder.UseSetting("Valkey:Enabled", "false");

        builder.ConfigureServices(services =>
        {
            var quartzDescriptors = services.Where(d => d.ServiceType == typeof(IHostedService)).ToList();
            foreach (var descriptor in quartzDescriptors)
            {
                services.Remove(descriptor);
            }
        });
    }

    public HttpClient CreateClientWithAccessType(string accessType, Action<IServiceCollection>? configureTestServices = null)
    {
        return WithWebHostBuilder(builder =>
        {
            builder.UseSetting("access-type", accessType);
            if (configureTestServices != null)
            {
                builder.ConfigureTestServices(configureTestServices);
            }
        }).CreateClient();
    }
}
