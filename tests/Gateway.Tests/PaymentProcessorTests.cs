using Gateway.Core.Partners;
using Gateway.Core.Payments;

namespace Gateway.Tests;

public class PaymentProcessorTests
{
    private sealed class StubPartner(ChargeOutcome outcome) : IPaymentPartner
    {
        public string Name => "stub";

        public Task<ChargeResult> ChargeAsync(Payment payment, CancellationToken ct) =>
            Task.FromResult(new ChargeResult(outcome));
    }

    [Theory]
    [InlineData(ChargeOutcome.Approved, PaymentStatus.Paid)]
    [InlineData(ChargeOutcome.Declined, PaymentStatus.Failed)]
    [InlineData(ChargeOutcome.Unavailable, PaymentStatus.Failed)]
    [InlineData(ChargeOutcome.Unknown, PaymentStatus.Pending)]
    public async Task Outcome_sets_payment_status(ChargeOutcome outcome, PaymentStatus expected)
    {
        var payment = new Payment(Guid.NewGuid(), new Money(1050, "USD"));
        var processor = new PaymentProcessor(new StubPartner(outcome));

        await processor.ProcessAsync(payment, CancellationToken.None);

        Assert.Equal(expected, payment.Status);
    }
}
