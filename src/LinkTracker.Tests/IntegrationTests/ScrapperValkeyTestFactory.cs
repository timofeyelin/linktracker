using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Dapper;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using FreeRedis;
using LinkTracker.Scrapper;
using LinkTracker.Scrapper.Core.DTO;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Testcontainers.PostgreSql;

namespace LinkTracker.Tests.IntegrationTests;

public sealed class ScrapperValkeyTestFactory : WebApplicationFactory<ScrapperApiMarker>, IAsyncLifetime
{
    private const string CacheKeyPrefix = "links:list:";
    private const string ValkeyPassword = "bitnami";

    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(2);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly string? _ciConnectionString;
    private readonly PostgreSqlContainer? _dbContainer;
    private readonly IContainer _valkeyClusterContainer;
    private readonly int[] _valkeyPorts;

    public ScrapperValkeyTestFactory()
    {
        _ciConnectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");

        if (string.IsNullOrEmpty(_ciConnectionString))
        {
            _dbContainer = new PostgreSqlBuilder(TestContainerImages.Postgres).WithDatabase("scrapper_test").WithUsername("postgres").WithPassword("postgres").Build();
        }

        _valkeyPorts = GetFreeTcpPorts(3);

        _valkeyClusterContainer = CreateValkeyClusterContainer(_valkeyPorts[0], _valkeyPorts[1], _valkeyPorts[2]);
    }

    private string ValkeyConfiguration => string.Join(';', _valkeyPorts.Select(port => $"127.0.0.1:{port},password={ValkeyPassword},connectTimeout=1000,receiveTimeout=1000,sendTimeout=1000"));

    public async Task InitializeAsync()
    {
        if (_dbContainer != null)
        {
            await _dbContainer.StartAsync();
        }

        await ApplyMigrationsAsync();

        await _valkeyClusterContainer.StartAsync();
        await InitializeValkeyClusterAsync();
    }

    public new async Task DisposeAsync()
    {
        await _valkeyClusterContainer.DisposeAsync();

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

        builder.UseSetting("Valkey:Enabled", "true");
        builder.UseSetting("Valkey:Configuration", ValkeyConfiguration);
        builder.UseSetting("Valkey:Ttl", CacheTtl.ToString());

        builder.UseSetting("Valkey:ClientSideCachingEnabled", "true");

        builder.ConfigureServices(services =>
        {
            var hostedServices = services.Where(descriptor => descriptor.ServiceType == typeof(IHostedService)).ToList();

            foreach (var descriptor in hostedServices)
            {
                services.Remove(descriptor);
            }
        });
    }

    public WebApplicationFactory<ScrapperApiMarker> CreateFactoryWithAccessType(string accessType, Action<IServiceCollection>? configureTestServices = null)
    {
        return WithWebHostBuilder(builder =>
        {
            builder.UseSetting("access-type", accessType);

            if (configureTestServices != null)
            {
                builder.ConfigureTestServices(configureTestServices);
            }
        });
    }

    public async Task<string?> GetRawCacheValueAsync(long chatId)
    {
        using var client = CreateValkeyClient();

        return await client.GetAsync(BuildCacheKey(chatId));
    }

    public async Task SetRawCacheValueAsync(long chatId, ListLinksResponse response, TimeSpan ttl)
    {
        using var client = CreateValkeyClient();

        var json = JsonSerializer.Serialize(response, JsonOptions);

        await client.SetAsync(BuildCacheKey(chatId), json, (int)Math.Ceiling(ttl.TotalSeconds));
    }

    private static string BuildCacheKey(long chatId)
    {
        return CacheKeyPrefix + chatId.ToString(CultureInfo.InvariantCulture);
    }

    public async Task WaitUntilCacheMissingAsync(long chatId, TimeSpan timeout)
    {
        var deadline = DateTimeOffset.UtcNow.Add(timeout);

        while (DateTimeOffset.UtcNow < deadline)
        {
            var value = await GetRawCacheValueAsync(chatId);

            if (value is null)
            {
                return;
            }

            await Task.Delay(100);
        }

        throw new TimeoutException($"Кэш для chatId={chatId} не исчез за {timeout}.");
    }

    public async Task ResetValkeyCommandStatsAsync()
    {
        foreach (var port in _valkeyPorts)
        {
            await ExecOkAsync($"valkey-cli -p {port} -a {ValkeyPassword} config resetstat", $"Не удалось сбросить статистику команд Valkey на порту {port}");
        }
    }

    public async Task<long> GetValkeyGetCommandCountAsync()
    {
        long calls = 0;

        foreach (var port in _valkeyPorts)
        {
            var result = await _valkeyClusterContainer.ExecAsync(["/bin/sh", "-c", $"valkey-cli -p {port} -a {ValkeyPassword} info commandstats"]);

            if (result.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    $"""
                    Не удалось получить статистику команд Valkey на порту {port}.

                    ExitCode:
                    {result.ExitCode}

                    Stdout:
                    {result.Stdout}

                    Stderr:
                    {result.Stderr}
                    """
                );
            }

            var getStatsLine = result.Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault(line => line.StartsWith("cmdstat_get:", StringComparison.OrdinalIgnoreCase));

            if (getStatsLine is null)
            {
                continue;
            }

            var callsPart = getStatsLine.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault(part => part.StartsWith("cmdstat_get:calls=", StringComparison.OrdinalIgnoreCase) || part.StartsWith("calls=", StringComparison.OrdinalIgnoreCase));

            if (callsPart is null)
            {
                continue;
            }

            var value = callsPart[(callsPart.IndexOf('=') + 1)..];

            if (long.TryParse(value, out var nodeCalls))
            {
                calls += nodeCalls;
            }
        }

        return calls;
    }

    private RedisClient CreateValkeyClient()
    {
        var connectionStrings = ValkeyConfiguration.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(ConnectionStringBuilder.Parse).ToArray();

        return new RedisClient(connectionStrings);
    }

    private async Task ApplyMigrationsAsync()
    {
        var connectionString = _ciConnectionString ?? _dbContainer?.GetConnectionString();

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Connection string for tests is missing.");
        }

        var migrationsPath = Path.Combine(AppContext.BaseDirectory, "migrations");

        if (!Directory.Exists(migrationsPath))
        {
            throw new DirectoryNotFoundException($"Папка с миграциями не найдена! Проверьте, что файлы копируются в: {migrationsPath}");
        }

        var migrationFiles = Directory.GetFiles(migrationsPath, "*.sql").OrderBy(file => file).ToList();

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

    private static IContainer CreateValkeyClusterContainer(int port0, int port1, int port2)
    {
        return new ContainerBuilder().WithImage(TestContainerImages.Valkey).WithPortBinding(port0, port0).WithPortBinding(port1, port1).WithPortBinding(port2, port2).WithEntrypoint("/bin/sh").WithCommand("-c", "tail -f /dev/null").Build();
    }

    private async Task InitializeValkeyClusterAsync()
    {
        var port0 = _valkeyPorts[0];
        var port1 = _valkeyPorts[1];
        var port2 = _valkeyPorts[2];

        await ExecOkAsync("mkdir -p /tmp/valkey/0 /tmp/valkey/1 /tmp/valkey/2", "Не удалось создать директории для Valkey");

        await StartValkeyNodeAsync(port0, 0);
        await StartValkeyNodeAsync(port1, 1);
        await StartValkeyNodeAsync(port2, 2);

        await WaitForValkeyNodeAsync(port0);
        await WaitForValkeyNodeAsync(port1);
        await WaitForValkeyNodeAsync(port2);

        var createClusterCommand = $"echo yes | valkey-cli -a {ValkeyPassword} --cluster create " + $"127.0.0.1:{port0} " + $"127.0.0.1:{port1} " + $"127.0.0.1:{port2} " + "--cluster-replicas 0";

        await ExecOkAsync(createClusterCommand, "Не удалось создать Valkey Cluster");

        var deadline = DateTimeOffset.UtcNow.AddSeconds(30);
        var lastInfo = string.Empty;
        var lastNodes = string.Empty;

        while (DateTimeOffset.UtcNow < deadline)
        {
            var infoResult = await _valkeyClusterContainer.ExecAsync(["/bin/sh", "-c", $"valkey-cli -p {port0} -a {ValkeyPassword} cluster info"]);

            var nodesResult = await _valkeyClusterContainer.ExecAsync(["/bin/sh", "-c", $"valkey-cli -p {port0} -a {ValkeyPassword} cluster nodes"]);

            lastInfo = infoResult.Stdout + infoResult.Stderr;
            lastNodes = nodesResult.Stdout + nodesResult.Stderr;

            if (lastInfo.Contains("cluster_state:ok", StringComparison.OrdinalIgnoreCase) && lastInfo.Contains("cluster_slots_assigned:16384", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            await Task.Delay(500);
        }

        throw new TimeoutException(
            $"""
            Valkey Cluster не перешел в cluster_state:ok.

            Last cluster info:
            {lastInfo}

            Last cluster nodes:
            {lastNodes}
            """
        );
    }

    private async Task StartValkeyNodeAsync(int port, int nodeIndex)
    {
        var command =
            $"valkey-server "
            + $"--port {port} "
            + $"--dir /tmp/valkey/{nodeIndex} "
            + "--cluster-enabled yes "
            + "--cluster-config-file nodes.conf "
            + "--cluster-node-timeout 5000 "
            + "--appendonly no "
            + $"--requirepass {ValkeyPassword} "
            + $"--masterauth {ValkeyPassword} "
            + "--protected-mode no "
            + "--cluster-announce-ip 127.0.0.1 "
            + $"--cluster-announce-port {port} "
            + $"--cluster-announce-bus-port {port + 10000} "
            + "--daemonize yes";

        await ExecOkAsync(command, $"Не удалось запустить Valkey-ноду {nodeIndex} на порту {port}");
    }

    private async Task WaitForValkeyNodeAsync(int port)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(30);
        var lastOutput = string.Empty;

        while (DateTimeOffset.UtcNow < deadline)
        {
            var result = await _valkeyClusterContainer.ExecAsync(["/bin/sh", "-c", $"valkey-cli -p {port} -a {ValkeyPassword} ping"]);

            lastOutput = result.Stdout + result.Stderr;

            if (result.ExitCode == 0 && lastOutput.Contains("PONG", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            await Task.Delay(500);
        }

        throw new TimeoutException(
            $"""
            Valkey-нода на порту {port} не стартовала.

            Last output:
            {lastOutput}
            """
        );
    }

    private async Task ExecOkAsync(string command, string errorMessage)
    {
        var result = await _valkeyClusterContainer.ExecAsync(["/bin/sh", "-c", command]);

        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"""
                {errorMessage}

                Command:
                {command}

                ExitCode:
                {result.ExitCode}

                Stdout:
                {result.Stdout}

                Stderr:
                {result.Stderr}
                """
            );
        }
    }

    private static int[] GetFreeTcpPorts(int count)
    {
        var ports = new HashSet<int>();

        while (ports.Count < count)
        {
            var port = GetFreeTcpPort();

            if (port + 10000 > 65535)
            {
                continue;
            }

            var busPort = port + 10000;

            if (!IsTcpPortFree(busPort))
            {
                continue;
            }

            if (ports.Contains(busPort))
            {
                continue;
            }

            if (ports.Select(existingPort => existingPort + 10000).Contains(port))
            {
                continue;
            }

            ports.Add(port);
        }

        return ports.ToArray();
    }

    private static int GetFreeTcpPort()
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            var port = Random.Shared.Next(20000, 45000);

            if (IsTcpPortFree(port))
            {
                return port;
            }
        }

        throw new InvalidOperationException("Не удалось найти свободный TCP-порт для Valkey Testcontainer.");
    }

    private static bool IsTcpPortFree(int port)
    {
        try
        {
            using var listener = new TcpListener(IPAddress.Loopback, port);
            listener.Start();

            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }
}
