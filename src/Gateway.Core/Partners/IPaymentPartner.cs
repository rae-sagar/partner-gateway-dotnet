using Gateway.Core.Payments;

namespace Gateway.Core.Partners;

public enum ChargeOutcome { Approved, Declined, Unavailable, Unknown, Unsupported }

public sealed record ChargeResult(
    ChargeOutcome Outcome, string? PartnerReference = null, string? Partner = null);

public interface IPaymentPartner
{
    string Name { get; }
    Task<ChargeResult> ChargeAsync(Payment payment, CancellationToken ct);
}
