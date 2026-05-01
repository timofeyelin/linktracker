using System.Globalization;
using System.Text.Json;
using FreeRedis;
using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.DTO;
using LinkTracker.Scrapper.Options;
using Microsoft.Extensions.Options;

namespace LinkTracker.Scrapper.Services;

public sealed class ValkeyLinksCacheService : ILinksCacheService, IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly ValkeyOptions _options;
    private readonly ILogger<ValkeyLinksCacheService> _logger;
    private readonly Lazy<RedisClient> _redisClient;

    public ValkeyLinksCacheService(
        IOptions<ValkeyOptions> options,
        ILogger<ValkeyLinksCacheService> logger)
    {
        this._options = options.Value;
        this._logger = logger;

        _redisClient = new Lazy<RedisClient>(
            CreateRedisClient,
            LazyThreadSafetyMode.PublicationOnly);
    }

    public async Task<ListLinksResponse> GetOrCreateAsync(
        long chatId,
        string[]? tags,
        int limit,
        int offset,
        Func<Task<ListLinksResponse>> factory,
        CancellationToken cancellationToken = default)
    {
        var isCacheableRequest = IsCacheableRequest(tags, limit, offset);

        if (!_options.Enabled || !isCacheableRequest)
        {
            return await factory();
        }

        var cacheKey = BuildCacheKey(chatId);

        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            var cachedResponse = await _redisClient.Value.GetAsync<ListLinksResponse>(cacheKey);

            if (cachedResponse is not null)
            {
                _logger.LogInformation("Для чата {ChatId} возвращен список ссылок из Valkey", chatId);
                return cachedResponse;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Ошибка при чтении списка ссылок из Valkey для чата {ChatId}", chatId);
        }

        var response = await factory();

        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            var ttlSeconds = Math.Max(1, (int)Math.Ceiling(_options.Ttl.TotalSeconds));

            await _redisClient.Value.SetAsync(cacheKey, response, ttlSeconds);

            _logger.LogInformation(
                "Список ссылок для чата {ChatId} сохранен в Valkey на {Ttl}",
                chatId,
                _options.Ttl);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Ошибка при сохранении списка ссылок в Valkey для чата {ChatId}", chatId);
        }

        return response;
    }

    public async Task InvalidateAsync(long chatId, CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled)
        {
            return;
        }

        var cacheKey = BuildCacheKey(chatId);

        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            await _redisClient.Value.DelAsync(cacheKey);

            _logger.LogInformation("Кэш списка ссылок для чата {ChatId} удален из Valkey", chatId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Ошибка при удалении кэша списка ссылок из Valkey для чата {ChatId}", chatId);
        }
    }

    private RedisClient CreateRedisClient()
    {
        if (string.IsNullOrWhiteSpace(_options.Configuration))
        {
            throw new InvalidOperationException("Отсутствует конфигурация Valkey");
        }

        var connectionStrings = _options.Configuration
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(ConnectionStringBuilder.Parse)
            .ToArray();

        var client = new RedisClient(connectionStrings);

        client.Serialize = obj => JsonSerializer.Serialize(obj, JsonOptions);
        client.Deserialize = (json, type) => JsonSerializer.Deserialize(json, type, JsonOptions)!;

        if (_options.ClientSideCachingEnabled)
        {
            client.UseClientSideCaching(new ClientSideCachingOptions
            {
                Capacity = Math.Max(1, _options.ClientSideCachingCapacity),
                
                KeyFilter = key => long.TryParse(key, out _),

                CheckExpired = (_, lastAccessedAt) =>
                    DateTime.Now.Subtract(lastAccessedAt) > _options.Ttl
            });
        }

        return client;
    }

    private static bool IsCacheableRequest(string[]? tags, int limit, int offset)
    {
        return (tags is null || tags.Length == 0)
               && limit == 100
               && offset == 0;
    }

    private static string BuildCacheKey(long chatId)
    {
        return chatId.ToString(CultureInfo.InvariantCulture);
    }

    public void Dispose()
    {
        if (_redisClient.IsValueCreated)
        {
            _redisClient.Value.Dispose();
        }
    }
}