using Gateway.Core.Partners;

namespace Gateway.Core.Payments;

public sealed class PaymentProcessor(IPaymentPartner partner)
{
    public async Task<ChargeResult> ProcessAsync(Payment payment, CancellationToken ct)
    {
        var result = await partner.ChargeAsync(payment, ct);

        switch (result.Outcome)
        {
            case ChargeOutcome.Approved:
                payment.MarkPaid();
                break;

            case ChargeOutcome.Declined:
            case ChargeOutcome.Unavailable:
            case ChargeOutcome.Unsupported:
                payment.MarkFailed();
                break;
        }

        return result;
    }
}
