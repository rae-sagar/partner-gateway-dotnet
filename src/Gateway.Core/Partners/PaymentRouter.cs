using Gateway.Core.Payments;

namespace Gateway.Core.Partners;

public sealed class PaymentRouter(IReadOnlyList<IPaymentPartner> partners) : IPaymentPartner
{
    public string Name => "router";

    public async Task<ChargeResult> ChargeAsync(Payment payment, CancellationToken ct)
    {
        var last = new ChargeResult(ChargeOutcome.Unavailable);

        foreach (var partner in partners)
        {
            var result = await partner.ChargeAsync(payment, ct);
            last = result with { Partner = partner.Name };

            if (!CanTryNext(last.Outcome))
                return last;
        }

        return last;
    }

    private static bool CanTryNext(ChargeOutcome outcome) =>
    	outcome is ChargeOutcome.Unavailable or ChargeOutcome.Unsupported;
}
