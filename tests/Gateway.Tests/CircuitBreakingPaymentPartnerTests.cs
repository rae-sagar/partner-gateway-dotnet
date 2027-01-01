using Gateway.Core.Partners;
using Gateway.Core.Payments;
using Gateway.Infrastructure.Partners;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Gateway.Tests;

public class CircuitBreakingPaymentPartnerTests
{
    private sealed class FakePartner(ChargeOutcome outcome) : IPaymentPartner
    {
        public ChargeOutcome Outcome { get; set; } = outcome;
        public int Calls { get; private set; }
        public string Name => "fake";

        public Task<ChargeResult> ChargeAsync(Payment payment, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(new ChargeResult(Outcome));
        }
    }

    private readonly FakeTimeProvider _time = new();
    private readonly PartnerCircuitBreakers _breakers;

    public CircuitBreakingPaymentPartnerTests() =>
        _breakers = new(NullLogger<PartnerCircuitBreakers>.Instance, _time);

    private async Task<ChargeOutcome> Charge(IPaymentPartner partner, int times = 1)
    {
        var outcome = ChargeOutcome.Unknown;
        for (var i = 0; i < times; i++)
        {
            var payment = new Payment(Guid.NewGuid(), new Money(1050, "USD"));
            var result = await new CircuitBreakingPaymentPartner(partner, _breakers)
                .ChargeAsync(payment, CancellationToken.None);
            outcome = result.Outcome;
        }
        return outcome;
    }

    [Theory]
    [InlineData(ChargeOutcome.Unavailable)]
    [InlineData(ChargeOutcome.Unknown)]
    public async Task Stops_calling_after_three_failures(ChargeOutcome failure)
    {
        var partner = new FakePartner(failure);

        var last = await Charge(partner, times: 5);

        Assert.Equal(ChargeOutcome.Unavailable, last);
        Assert.Equal(3, partner.Calls);
    }

    [Theory]
    [InlineData(ChargeOutcome.Approved)]
    [InlineData(ChargeOutcome.Declined)]
    [InlineData(ChargeOutcome.Unsupported)]
    public async Task Healthy_partner_is_always_called(ChargeOutcome outcome)
    {
        var partner = new FakePartner(outcome);

        await Charge(partner, times: 5);

        Assert.Equal(5, partner.Calls);
    }

    [Fact]
    public async Task Tries_again_after_the_break()
    {
        var partner = new FakePartner(ChargeOutcome.Unavailable);
        await Charge(partner, times: 3);

        partner.Outcome = ChargeOutcome.Approved;
        Assert.Equal(ChargeOutcome.Unavailable, await Charge(partner));

        _time.Advance(TimeSpan.FromSeconds(16));
        Assert.Equal(ChargeOutcome.Approved, await Charge(partner));
    }
}
