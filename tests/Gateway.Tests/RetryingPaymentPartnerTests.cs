using Gateway.Core.Partners;
using Gateway.Core.Payments;
using Gateway.Infrastructure.Partners;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gateway.Tests;

public class RetryingPaymentPartnerTests
{
    private sealed class ScriptedPartner(params ChargeOutcome[] outcomes) : IPaymentPartner
    {
        public int Calls { get; private set; }
        public string Name => "scripted";

        public Task<ChargeResult> ChargeAsync(Payment payment, CancellationToken ct)
        {
            var outcome = outcomes[Math.Min(Calls, outcomes.Length - 1)];
            Calls++;
            return Task.FromResult(new ChargeResult(outcome));
        }
    }

    private static Task<ChargeResult> Charge(IPaymentPartner partner) =>
        new RetryingPaymentPartner(partner, NullLogger.Instance).ChargeAsync(
            new Payment(Guid.NewGuid(), new Money(1050, "USD")), CancellationToken.None);

    [Fact]
    public async Task Brief_fault_recovers()
    {
        var partner = new ScriptedPartner(
            ChargeOutcome.Unavailable, ChargeOutcome.Unavailable, ChargeOutcome.Approved);

        var result = await Charge(partner);

        Assert.Equal(ChargeOutcome.Approved, result.Outcome);
        Assert.Equal(3, partner.Calls);
    }

    [Fact]
    public async Task Gives_up_after_three_retries()
    {
        var partner = new ScriptedPartner(ChargeOutcome.Unavailable);

        var result = await Charge(partner);

        Assert.Equal(ChargeOutcome.Unavailable, result.Outcome);
        Assert.Equal(4, partner.Calls);
    }

    [Theory]
    [InlineData(ChargeOutcome.Approved)]
    [InlineData(ChargeOutcome.Declined)]
    [InlineData(ChargeOutcome.Unknown)]
    [InlineData(ChargeOutcome.Unsupported)]
    public async Task Other_outcomes_are_tried_once(ChargeOutcome outcome)
    {
        var partner = new ScriptedPartner(outcome);

        await Charge(partner);

        Assert.Equal(1, partner.Calls);
    }
}
