using Gateway.Core.Payments;

namespace Gateway.Tests;

public class PaymentTests
{
    private static Payment NewPayment() => new(Guid.NewGuid(), new Money(1050, "USD"));

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Money_rejects_amounts_that_are_not_positive(long amount) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Money(amount, "USD"));

    [Fact]
    public void Pending_payment_can_be_paid()
    {
        var payment = NewPayment();
        payment.MarkPaid();
        Assert.Equal(PaymentStatus.Paid, payment.Status);
    }

    [Fact]
    public void Failed_payment_cannot_become_paid()
    {
        var payment = NewPayment();
        payment.MarkFailed();
        Assert.Throws<InvalidOperationException>(() => payment.MarkPaid());
    }
}