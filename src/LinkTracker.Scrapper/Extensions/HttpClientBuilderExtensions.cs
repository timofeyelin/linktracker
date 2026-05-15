using System.Net;
using LinkTracker.Scrapper.Options;
using Polly;
using Polly.Timeout;

namespace LinkTracker.Scrapper.Extensions;

public static class HttpClientBuilderExtensions
{
    public static IHttpClientBuilder AddConfiguredStandardResilienceHandler(this IHttpClientBuilder builder, OutgoingHttpResilienceOptions resilienceOptions)
    {
        builder.AddStandardResilienceHandler(options =>
        {
            var retryableStatusCodes = resilienceOptions.Retry.RetryableStatusCodes.Select(code => (HttpStatusCode)code).ToHashSet();

            options.TotalRequestTimeout.Timeout = resilienceOptions.TotalRequestTimeout;
            options.AttemptTimeout.Timeout = resilienceOptions.AttemptTimeout;

            options.Retry.MaxRetryAttempts = resilienceOptions.Retry.MaxRetryAttempts;
            options.Retry.Delay = resilienceOptions.Retry.Delay;
            options.Retry.BackoffType = ToPollyBackoffType(resilienceOptions.Retry.BackoffType);
            options.Retry.UseJitter = false;
            options.Retry.ShouldHandle = args => ValueTask.FromResult(IsRetryable(args.Outcome, retryableStatusCodes));
            options.Retry.ShouldRetryAfterHeader = false;

            options.CircuitBreaker.FailureRatio = resilienceOptions.CircuitBreaker.FailureRateThreshold / 100;
            options.CircuitBreaker.MinimumThroughput = resilienceOptions.CircuitBreaker.MinimumThroughput;
            options.CircuitBreaker.SamplingDuration = resilienceOptions.CircuitBreaker.SamplingDuration;
            options.CircuitBreaker.BreakDuration = resilienceOptions.CircuitBreaker.BreakDuration;
        });

        return builder;
    }

    private static DelayBackoffType ToPollyBackoffType(HttpRetryBackoffType backoffType)
    {
        return backoffType switch
        {
            HttpRetryBackoffType.Constant => DelayBackoffType.Constant,
            HttpRetryBackoffType.Exponential => DelayBackoffType.Exponential,
            _ => throw new InvalidOperationException($"Неподдерживаемый тип backoff для retry: {backoffType}"),
        };
    }

    private static bool IsRetryable(Outcome<HttpResponseMessage> outcome, ISet<HttpStatusCode> retryableStatusCodes)
    {
        if (outcome.Exception is HttpRequestException or TimeoutRejectedException)
        {
            return true;
        }

        return outcome.Result is { } response && retryableStatusCodes.Contains(response.StatusCode);
    }
}
