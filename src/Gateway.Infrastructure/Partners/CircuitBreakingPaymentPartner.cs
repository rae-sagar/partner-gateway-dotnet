using Gateway.Core.Partners;
using Gateway.Core.Payments;
using Polly.CircuitBreaker;

namespace Gateway.Infrastructure.Partners;

public sealed class CircuitBreakingPaymentPartner(
    IPaymentPartner inner, PartnerCircuitBreakers breakers) : IPaymentPartner
{
    public string Name => inner.Name;

    public async Task<ChargeResult> ChargeAsync(Payment payment, CancellationToken ct)
    {
        try
        {
            return await breakers.For(Name).ExecuteAsync(
                async token => await inner.ChargeAsync(payment, token), ct);
        }
        catch (BrokenCircuitException)
        {
            return new ChargeResult(ChargeOutcome.Unavailable);
        }
    }
}
