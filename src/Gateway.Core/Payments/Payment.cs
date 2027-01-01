namespace Gateway.Core.Payments;

public enum PaymentStatus { Pending, Paid, Failed }

public sealed class Payment(Guid id, Money amount)
{
    public Guid Id { get; } = id;
    public Money Amount { get; } = amount;
    public PaymentStatus Status { get; private set; } = PaymentStatus.Pending;

    public void MarkPaid()
    {
        if (Status != PaymentStatus.Pending)
            throw new InvalidOperationException($"Cannot mark a {Status} payment as paid.");

        Status = PaymentStatus.Paid;
    }

    public void MarkFailed()
    {
        if (Status != PaymentStatus.Pending)
            throw new InvalidOperationException($"Cannot mark a {Status} payment as failed.");

        Status = PaymentStatus.Failed;
    }
}
