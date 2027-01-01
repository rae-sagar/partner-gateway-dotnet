using System.Collections.Concurrent;
using Gateway.Core.Partners;
using Microsoft.Extensions.Logging;
using Polly;
using Polly.CircuitBreaker;

namespace Gateway.Infrastructure.Partners;

public sealed class PartnerCircuitBreakers(ILogger<PartnerCircuitBreakers> logger, TimeProvider time)
{
    private readonly ConcurrentDictionary<string, ResiliencePipeline<ChargeResult>> _breakers = new();

    public ResiliencePipeline<ChargeResult> For(string partner) => _breakers.GetOrAdd(partner, Create);

    private ResiliencePipeline<ChargeResult> Create(string partner) =>
        new ResiliencePipelineBuilder<ChargeResult> { TimeProvider = time }
            .AddCircuitBreaker(new CircuitBreakerStrategyOptions<ChargeResult>
            {
                ShouldHandle = new PredicateBuilder<ChargeResult>()
                	.HandleResult(result =>
                        result.Outcome is ChargeOutcome.Unavailable or ChargeOutcome.Unknown),
                FailureRatio = 0.5,
                MinimumThroughput = 3,
                SamplingDuration = TimeSpan.FromMinutes(2),
                BreakDuration = TimeSpan.FromSeconds(15),
                OnOpened = _ =>
                {
                    logger.LogWarning("Circuit for {Partner} is OPEN. Calls are paused.", partner);
                    return ValueTask.CompletedTask;
                },
                OnClosed = _ =>
                {
                    logger.LogWarning("Circuit for {Partner} is CLOSED. Calls are back to normal.", partner);
                    return ValueTask.CompletedTask;
                }
            })
            .Build();
}
