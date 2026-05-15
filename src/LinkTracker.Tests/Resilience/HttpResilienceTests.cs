using System.Diagnostics;
using System.Net;
using LinkTracker.Scrapper.Extensions;
using LinkTracker.Scrapper.Options;
using Microsoft.Extensions.DependencyInjection;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace LinkTracker.Tests.Resilience;

public class HttpResilienceTests
{
    [Fact]
    public async Task Timeout_WhenDependencyRespondsTooLong_ShouldFailBeforeDependencyDelay()
    {
        var handler = new RecordingHttpMessageHandler(DelayedResponse(TimeSpan.FromSeconds(5), HttpStatusCode.OK));
        var options = CreateOptions(attemptTimeout: TimeSpan.FromMilliseconds(100), maxRetryAttempts: 1, retryDelay: TimeSpan.FromMilliseconds(10));
        await using var provider = CreateProvider(handler, options);
        var client = CreateClient(provider);

        var stopwatch = Stopwatch.StartNew();
        await Assert.ThrowsAsync<TimeoutRejectedException>(() => client.GetAsync("/slow"));
        stopwatch.Stop();

        Assert.Equal(2, handler.AttemptsCount);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task Retry_WhenStatusIsRetryable_ShouldRepeatRequestAndReturnSuccess()
    {
        var handler = new RecordingHttpMessageHandler(StatusResponse(HttpStatusCode.InternalServerError), StatusResponse(HttpStatusCode.InternalServerError), StatusResponse(HttpStatusCode.OK));
        var options = CreateOptions(maxRetryAttempts: 2, retryDelay: TimeSpan.FromMilliseconds(20), retryableStatusCodes: [500]);
        await using var provider = CreateProvider(handler, options);
        var client = CreateClient(provider);

        var response = await client.GetAsync("/retryable");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(3, handler.AttemptsCount);
    }

    [Fact]
    public async Task Retry_WhenStatusIsNotRetryable_ShouldNotRepeatRequest()
    {
        var handler = new RecordingHttpMessageHandler(StatusResponse(HttpStatusCode.BadRequest));
        var options = CreateOptions(maxRetryAttempts: 3, retryDelay: TimeSpan.FromMilliseconds(20), retryableStatusCodes: [500]);
        await using var provider = CreateProvider(handler, options);
        var client = CreateClient(provider);

        var response = await client.GetAsync("/not-retryable");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(1, handler.AttemptsCount);
    }

    [Fact]
    public async Task Retry_WhenConstantBackoffConfigured_ShouldUseStableDelayBetweenAttempts()
    {
        var handler = new RecordingHttpMessageHandler(StatusResponse(HttpStatusCode.InternalServerError), StatusResponse(HttpStatusCode.InternalServerError), StatusResponse(HttpStatusCode.OK));
        var retryDelay = TimeSpan.FromMilliseconds(300);
        var options = CreateOptions(maxRetryAttempts: 2, retryDelay: retryDelay, retryableStatusCodes: [500]);
        await using var provider = CreateProvider(handler, options);
        var client = CreateClient(provider);

        var response = await client.GetAsync("/constant-backoff");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(3, handler.AttemptsCount);

        var attemptTimes = handler.AttemptTimes;
        var firstDelay = attemptTimes[1] - attemptTimes[0];
        var secondDelay = attemptTimes[2] - attemptTimes[1];

        Assert.True(firstDelay >= retryDelay * 0.75, $"Первая retry-задержка составила {firstDelay.TotalMilliseconds} ms");
        Assert.True(secondDelay >= retryDelay * 0.75, $"Вторая retry-задержка составила {secondDelay.TotalMilliseconds} ms");
        Assert.True((secondDelay - firstDelay).Duration() < TimeSpan.FromSeconds(1), $"Backoff недостаточно похож на constant: первая задержка={firstDelay.TotalMilliseconds} ms, вторая задержка={secondDelay.TotalMilliseconds} ms");
    }

    [Fact]
    public async Task Retry_WhenExponentialBackoffConfigured_ShouldIncreaseDelayBetweenAttempts()
    {
        var handler = new RecordingHttpMessageHandler(StatusResponse(HttpStatusCode.InternalServerError), StatusResponse(HttpStatusCode.InternalServerError), StatusResponse(HttpStatusCode.OK));
        var retryDelay = TimeSpan.FromMilliseconds(200);
        var options = CreateOptions(maxRetryAttempts: 2, retryDelay: retryDelay, retryableStatusCodes: [500], backoffType: HttpRetryBackoffType.Exponential);
        await using var provider = CreateProvider(handler, options);
        var client = CreateClient(provider);

        var response = await client.GetAsync("/exponential-backoff");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(3, handler.AttemptsCount);

        var attemptTimes = handler.AttemptTimes;
        var firstDelay = attemptTimes[1] - attemptTimes[0];
        var secondDelay = attemptTimes[2] - attemptTimes[1];

        Assert.True(firstDelay >= retryDelay * 0.75, $"Первая retry-задержка составила {firstDelay.TotalMilliseconds} ms");
        Assert.True(secondDelay >= retryDelay * 1.5, $"Вторая retry-задержка составила {secondDelay.TotalMilliseconds} ms");
    }

    [Fact]
    public async Task CircuitBreaker_WhenFailuresExceedThreshold_ShouldOpenAndRejectImmediately()
    {
        var handler = new RecordingHttpMessageHandler(StatusResponse(HttpStatusCode.InternalServerError), StatusResponse(HttpStatusCode.InternalServerError), StatusResponse(HttpStatusCode.OK));
        var options = CreateCircuitBreakerOptions(TimeSpan.FromSeconds(1));
        await using var provider = CreateProvider(handler, options);
        var client = CreateClient(provider);

        Assert.Equal(HttpStatusCode.InternalServerError, (await client.GetAsync("/failure-1")).StatusCode);
        Assert.Equal(HttpStatusCode.InternalServerError, (await client.GetAsync("/failure-2")).StatusCode);

        var attemptsBeforeOpenCall = handler.AttemptsCount;
        var stopwatch = Stopwatch.StartNew();
        await Assert.ThrowsAnyAsync<BrokenCircuitException>(() => client.GetAsync("/blocked"));
        stopwatch.Stop();

        Assert.Equal(attemptsBeforeOpenCall, handler.AttemptsCount);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromMilliseconds(250));
    }

    [Fact]
    public async Task CircuitBreaker_WhenHalfOpenProbeSucceeds_ShouldCloseCircuit()
    {
        var handler = new RecordingHttpMessageHandler(StatusResponse(HttpStatusCode.InternalServerError), StatusResponse(HttpStatusCode.InternalServerError), StatusResponse(HttpStatusCode.OK), StatusResponse(HttpStatusCode.OK));
        var breakDuration = TimeSpan.FromMilliseconds(600);
        var options = CreateCircuitBreakerOptions(breakDuration);
        await using var provider = CreateProvider(handler, options);
        var client = CreateClient(provider);

        Assert.Equal(HttpStatusCode.InternalServerError, (await client.GetAsync("/failure-1")).StatusCode);
        Assert.Equal(HttpStatusCode.InternalServerError, (await client.GetAsync("/failure-2")).StatusCode);

        await Task.Delay(breakDuration + TimeSpan.FromMilliseconds(150));

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/half-open-success")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/closed-again")).StatusCode);
        Assert.Equal(4, handler.AttemptsCount);
    }

    [Fact]
    public async Task CircuitBreaker_WhenHalfOpenProbeFails_ShouldReturnToOpen()
    {
        var handler = new RecordingHttpMessageHandler(StatusResponse(HttpStatusCode.InternalServerError), StatusResponse(HttpStatusCode.InternalServerError), StatusResponse(HttpStatusCode.InternalServerError), StatusResponse(HttpStatusCode.OK));
        var breakDuration = TimeSpan.FromMilliseconds(600);
        var options = CreateCircuitBreakerOptions(breakDuration);
        await using var provider = CreateProvider(handler, options);
        var client = CreateClient(provider);

        Assert.Equal(HttpStatusCode.InternalServerError, (await client.GetAsync("/failure-1")).StatusCode);
        Assert.Equal(HttpStatusCode.InternalServerError, (await client.GetAsync("/failure-2")).StatusCode);

        await Task.Delay(breakDuration + TimeSpan.FromMilliseconds(150));

        Assert.Equal(HttpStatusCode.InternalServerError, (await client.GetAsync("/half-open-failure")).StatusCode);
        var attemptsAfterFailedProbe = handler.AttemptsCount;

        await Assert.ThrowsAnyAsync<BrokenCircuitException>(() => client.GetAsync("/blocked-again"));
        Assert.Equal(attemptsAfterFailedProbe, handler.AttemptsCount);
    }

    private static ServiceProvider CreateProvider(RecordingHttpMessageHandler handler, OutgoingHttpResilienceOptions options)
    {
        var services = new ServiceCollection();
        services.AddHttpClient("resilience-test", client => client.BaseAddress = new Uri("https://dependency.test")).ConfigurePrimaryHttpMessageHandler(() => handler).AddConfiguredStandardResilienceHandler(options);
        return services.BuildServiceProvider();
    }

    private static HttpClient CreateClient(IServiceProvider provider)
    {
        return provider.GetRequiredService<IHttpClientFactory>().CreateClient("resilience-test");
    }

    private static OutgoingHttpResilienceOptions CreateCircuitBreakerOptions(TimeSpan breakDuration)
    {
        return CreateOptions(
            attemptTimeout: TimeSpan.FromSeconds(1),
            maxRetryAttempts: 1,
            retryableStatusCodes: [502],
            circuitBreaker: new OutgoingHttpCircuitBreakerOptions
            {
                FailureRateThreshold = 100,
                MinimumThroughput = 2,
                SamplingDuration = TimeSpan.FromSeconds(3),
                BreakDuration = breakDuration,
            }
        );
    }

    private static OutgoingHttpResilienceOptions CreateOptions(
        TimeSpan? totalRequestTimeout = null,
        TimeSpan? attemptTimeout = null,
        int maxRetryAttempts = 1,
        TimeSpan? retryDelay = null,
        int[]? retryableStatusCodes = null,
        HttpRetryBackoffType backoffType = HttpRetryBackoffType.Constant,
        OutgoingHttpCircuitBreakerOptions? circuitBreaker = null
    )
    {
        return new OutgoingHttpResilienceOptions
        {
            TotalRequestTimeout = totalRequestTimeout ?? TimeSpan.FromSeconds(10),
            AttemptTimeout = attemptTimeout ?? TimeSpan.FromSeconds(3),
            Retry = new OutgoingHttpRetryOptions
            {
                MaxRetryAttempts = maxRetryAttempts,
                Delay = retryDelay ?? TimeSpan.FromMilliseconds(50),
                BackoffType = backoffType,
                RetryableStatusCodes = retryableStatusCodes ?? [500, 502, 503, 504],
            },
            CircuitBreaker =
                circuitBreaker
                ?? new OutgoingHttpCircuitBreakerOptions
                {
                    FailureRateThreshold = 100,
                    MinimumThroughput = 100,
                    SamplingDuration = TimeSpan.FromSeconds(30),
                    BreakDuration = TimeSpan.FromSeconds(5),
                },
        };
    }

    private static Func<CancellationToken, Task<HttpResponseMessage>> StatusResponse(HttpStatusCode statusCode)
    {
        return _ => Task.FromResult(new HttpResponseMessage(statusCode));
    }

    private static Func<CancellationToken, Task<HttpResponseMessage>> DelayedResponse(TimeSpan delay, HttpStatusCode statusCode)
    {
        return async cancellationToken =>
        {
            await Task.Delay(delay, cancellationToken);
            return new HttpResponseMessage(statusCode);
        };
    }

    private sealed class RecordingHttpMessageHandler(params Func<CancellationToken, Task<HttpResponseMessage>>[] responses) : HttpMessageHandler
    {
        private readonly List<DateTimeOffset> _attemptTimes = [];
        private readonly Lock _sync = new();
        private int _nextResponseIndex = -1;

        public int AttemptsCount => Volatile.Read(ref _nextResponseIndex) + 1;

        public IReadOnlyList<DateTimeOffset> AttemptTimes
        {
            get
            {
                lock (_sync)
                {
                    return _attemptTimes.ToArray();
                }
            }
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var responseIndex = Interlocked.Increment(ref _nextResponseIndex);
            lock (_sync)
            {
                _attemptTimes.Add(DateTimeOffset.UtcNow);
            }

            var responseFactory = responses[Math.Min(responseIndex, responses.Length - 1)];
            return await responseFactory(cancellationToken);
        }
    }
}
