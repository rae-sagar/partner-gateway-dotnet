namespace Gateway.Core.Payments;

public interface IPaymentStore
{
    Task AddAsync(Payment payment);
    Task<PaymentStatus?> GetStatusAsync(Guid id);
    Task<bool> TrySettleAsync(Guid id, PaymentStatus status, string? eventKey = null);
}
