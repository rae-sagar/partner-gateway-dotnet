using Gateway.Core.Payments;

namespace Gateway.Tests;

public class PaidPaymentTests
{
    [Fact]
    public void Paid_payment_cannot_become_failed()
    {
        var payment = new Payment(Guid.NewGuid(), new Money(1050, "USD"));
        payment.MarkPaid();
        Assert.Throws<InvalidOperationException>(() => payment.MarkFailed());
    }
}
