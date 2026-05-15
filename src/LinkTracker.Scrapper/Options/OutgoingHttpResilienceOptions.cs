namespace LinkTracker.Scrapper.Options;

public sealed class OutgoingHttpResilienceOptions
{
    public TimeSpan TotalRequestTimeout { get; init; } = TimeSpan.FromSeconds(15);
    public TimeSpan AttemptTimeout { get; init; } = TimeSpan.FromSeconds(3);
    public OutgoingHttpRetryOptions Retry { get; init; } = new();
    public OutgoingHttpCircuitBreakerOptions CircuitBreaker { get; init; } = new();
}

public sealed class OutgoingHttpRetryOptions
{
    public int MaxRetryAttempts { get; init; } = 3;
    public TimeSpan Delay { get; init; } = TimeSpan.FromMilliseconds(500);
    public HttpRetryBackoffType BackoffType { get; init; } = HttpRetryBackoffType.Constant;
    public int[] RetryableStatusCodes { get; init; } = [];
}

public enum HttpRetryBackoffType
{
    Constant,
    Exponential,
}

public sealed class OutgoingHttpCircuitBreakerOptions
{
    public double FailureRateThreshold { get; init; } = 100;
    public int MinimumThroughput { get; init; } = 5;
    public TimeSpan SamplingDuration { get; init; } = TimeSpan.FromSeconds(10);
    public TimeSpan BreakDuration { get; init; } = TimeSpan.FromSeconds(1);
}
