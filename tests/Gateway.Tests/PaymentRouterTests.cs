using Gateway.Core.Partners;
using Gateway.Core.Payments;

namespace Gateway.Tests;

public class PaymentRouterTests
{
    private sealed class FakePartner(string name, ChargeOutcome outcome) : IPaymentPartner
    {
        public int Calls { get; private set; }
        public string Name => name;

        public Task<ChargeResult> ChargeAsync(Payment payment, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(new ChargeResult(outcome));
        }
    }

    private static Task<ChargeResult> Charge(params IPaymentPartner[] partners) =>
        new PaymentRouter(partners).ChargeAsync(
            new Payment(Guid.NewGuid(), new Money(1050, "USD")), CancellationToken.None);

    [Theory]
    [InlineData(ChargeOutcome.Unavailable)]
    [InlineData(ChargeOutcome.Unsupported)]
    public async Task Switches_when_nothing_was_sent(ChargeOutcome firstOutcome)
    {
        var first = new FakePartner("first", firstOutcome);
        var second = new FakePartner("second", ChargeOutcome.Approved);

        var result = await Charge(first, second);

        Assert.Equal(ChargeOutcome.Approved, result.Outcome);
        Assert.Equal("second", result.Partner);
    }

    [Theory]
    [InlineData(ChargeOutcome.Approved)]
    [InlineData(ChargeOutcome.Declined)]
    [InlineData(ChargeOutcome.Unknown)]
    public async Task Never_switches_after_the_partner_got_the_request(ChargeOutcome firstOutcome)
    {
        var first = new FakePartner("first", firstOutcome);
        var second = new FakePartner("second", ChargeOutcome.Approved);

        var result = await Charge(first, second);

        Assert.Equal(firstOutcome, result.Outcome);
        Assert.Equal(0, second.Calls);
    }

    [Fact]
    public async Task Is_unavailable_when_every_partner_is_down()
    {
        var first = new FakePartner("first", ChargeOutcome.Unavailable);
        var second = new FakePartner("second", ChargeOutcome.Unavailable);

        var result = await Charge(first, second);

        Assert.Equal(ChargeOutcome.Unavailable, result.Outcome);
        Assert.Equal(1, second.Calls);
    }
}
