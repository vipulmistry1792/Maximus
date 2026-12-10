using Microsoft.Extensions.Logging;
using Polly;
using Polly.CircuitBreaker;
using Maximus.Application.Pipeline;
using Maximus.Configuration;

namespace Maximus.Infrastructure.Resilience;

/// <summary>
/// Builds the Polly resilience pipeline (exponential-backoff retry + circuit breaker)
/// and exposes it as the Application-layer ResilientExecutor delegate, keeping Polly
/// out of the Application project. Also used by OPC providers for reconnect.
/// </summary>
public sealed class ResiliencePolicyFactory
{
    private readonly ResiliencePipeline _pipeline;
    private readonly ILogger<ResiliencePolicyFactory> _log;

    public ResiliencePolicyFactory(PipelineOptions opt, ILogger<ResiliencePolicyFactory> log)
    {
        _log = log;
        _pipeline = new ResiliencePipelineBuilder()
            .AddRetry(new Polly.Retry.RetryStrategyOptions
            {
                MaxRetryAttempts = opt.RetryCount,
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                Delay = TimeSpan.FromMilliseconds(opt.RetryBaseDelayMs),
                OnRetry = args =>
                {
                    log.LogWarning("Retry {Attempt} after {Delay}ms due to {Ex}",
                        args.AttemptNumber, args.RetryDelay.TotalMilliseconds, args.Outcome.Exception?.Message);
                    return ValueTask.CompletedTask;
                }
            })
            .AddCircuitBreaker(new CircuitBreakerStrategyOptions
            {
                FailureRatio = 0.5,
                MinimumThroughput = opt.CircuitBreakerFailures,
                BreakDuration = TimeSpan.FromMilliseconds(opt.CircuitBreakerDurationMs),
                OnOpened = args => { log.LogError("Circuit OPENED for {Break}ms", args.BreakDuration.TotalMilliseconds); return ValueTask.CompletedTask; },
                OnClosed = _ => { log.LogInformation("Circuit CLOSED"); return ValueTask.CompletedTask; }
            })
            .Build();
    }

    /// <summary>The delegate injected into BatchDispatcher. Returns false if the op ultimately fails.</summary>
    public BatchDispatcher.ResilientExecutor Executor => async (operation, action, ct) =>
    {
        try
        {
            await _pipeline.ExecuteAsync(async token => await action(token), ct);
            return true;
        }
        catch (BrokenCircuitException)
        {
            _log.LogError("{Operation} short-circuited (circuit open)", operation);
            return false;
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "{Operation} failed after all retries", operation);
            return false;
        }
    };

    public ResiliencePipeline Pipeline => _pipeline;
}
