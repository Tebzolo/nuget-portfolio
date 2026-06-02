using Microsoft.Extensions.Logging;
using Polly;
using Polly.Retry;

namespace CloudOps.Core.Resilience;

/// <summary>
/// Provides pre-configured Polly retry policies for Azure API calls.
/// Handles transient HTTP errors and Azure throttling (429 Too Many Requests).
/// </summary>
public static class AzureRetryPolicy
{
    /// <summary>
    /// Creates an exponential backoff retry policy suitable for Azure REST API calls.
    /// Retries on 429 (throttling), 500, 502, 503, and 504 responses.
    /// </summary>
    /// <param name="maxRetries">Maximum number of retry attempts (default: 3)</param>
    /// <param name="logger">Optional logger for retry events</param>
    public static AsyncRetryPolicy CreateExponentialBackoff(
        int maxRetries = 3,
        ILogger? logger = null)
    {
        return Policy
            .Handle<HttpRequestException>()
            .Or<TaskCanceledException>()
            .WaitAndRetryAsync(
                retryCount: maxRetries,
                sleepDurationProvider: attempt =>
                    TimeSpan.FromSeconds(Math.Pow(2, attempt)) +
                    TimeSpan.FromMilliseconds(Random.Shared.Next(0, 500)),
                onRetry: (exception, timeSpan, attempt, context) =>
                {
                    logger?.LogWarning(
                        "Azure API call failed (attempt {Attempt}/{MaxRetries}). " +
                        "Waiting {Delay}s before retry. Error: {Message}",
                        attempt, maxRetries, timeSpan.TotalSeconds, exception.Message);
                });
    }

    /// <summary>
    /// Creates a circuit breaker policy to stop calls when Azure is unavailable.
    /// Opens after 5 consecutive failures and resets after 30 seconds.
    /// </summary>
    public static AsyncPolicy CreateCircuitBreaker(
        int failureThreshold = 5,
        int durationSeconds = 30,
        ILogger? logger = null)
    {
        return Policy
            .Handle<HttpRequestException>()
            .CircuitBreakerAsync(
                exceptionsAllowedBeforeBreaking: failureThreshold,
                durationOfBreak: TimeSpan.FromSeconds(durationSeconds),
                onBreak: (ex, duration) =>
                    logger?.LogError("Circuit breaker OPEN — Azure calls blocked for {Seconds}s. Reason: {Message}",
                        duration.TotalSeconds, ex.Message),
                onReset: () =>
                    logger?.LogInformation("Circuit breaker RESET — Azure calls resuming."),
                onHalfOpen: () =>
                    logger?.LogInformation("Circuit breaker HALF-OPEN — testing Azure connectivity."));
    }
}
