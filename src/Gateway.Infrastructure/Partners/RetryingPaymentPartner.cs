using Gateway.Core.Partners;
using Gateway.Core.Payments;
using Microsoft.Extensions.Logging;
using Polly;
using Polly.Retry;

namespace Gateway.Infrastructure.Partners;

public sealed class RetryingPaymentPartner(IPaymentPartner inner, ILogger logger) : IPaymentPartner
{
    private readonly ResiliencePipeline<ChargeResult> _pipeline =
        new ResiliencePipelineBuilder<ChargeResult>()
            .AddRetry(new RetryStrategyOptions<ChargeResult>
            {
                ShouldHandle = new PredicateBuilder<ChargeResult>()
                    .HandleResult(result => result.Outcome == ChargeOutcome.Unavailable),
                MaxRetryAttempts = 3,
                Delay = TimeSpan.FromMilliseconds(200),
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                OnRetry = args =>
                {
                    logger.LogWarning("Partner {Partner} is unavailable. Retry {Number} in {Delay} ms.",
                        inner.Name, args.AttemptNumber + 1, (int)args.RetryDelay.TotalMilliseconds);
                    return ValueTask.CompletedTask;
                }
            })
            .Build();

    public string Name => inner.Name;

    public async Task<ChargeResult> ChargeAsync(Payment payment, CancellationToken ct) =>
        await _pipeline.ExecuteAsync(async token => await inner.ChargeAsync(payment, token), ct);
}
