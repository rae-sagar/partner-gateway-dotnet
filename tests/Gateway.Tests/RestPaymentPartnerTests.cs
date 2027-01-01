using System.Net;
using System.Text;
using Gateway.Core.Partners;
using Gateway.Core.Payments;
using Gateway.Infrastructure.Partners;

namespace Gateway.Tests;

public class RestPaymentPartnerTests
{
    private sealed class StubHandler(Func<HttpResponseMessage> reply) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken ct) => Task.FromResult(reply());
    }

    private static Task<ChargeResult> Charge(Func<HttpResponseMessage> reply)
    {
        var http = new HttpClient(new StubHandler(reply)) { BaseAddress = new Uri("http://partner") };
        var payment = new Payment(Guid.NewGuid(), new Money(1050, "USD"));
        return new RestPaymentPartner(http).ChargeAsync(payment, CancellationToken.None);
    }

    [Theory]
    [InlineData(200, "succeeded", ChargeOutcome.Approved)]
    [InlineData(402, "declined", ChargeOutcome.Declined)]
    [InlineData(500, "error", ChargeOutcome.Unknown)]
    public async Task Reply_becomes_outcome(int code, string status, ChargeOutcome expected)
    {
        var json = $"{{\"id\":\"ch_1\",\"status\":\"{status}\"}}";

        var result = await Charge(() => new HttpResponseMessage((HttpStatusCode)code)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        });

        Assert.Equal(expected, result.Outcome);
    }

    [Fact]
    public async Task Connection_failure_is_unavailable()
    {
        var result = await Charge(() =>
            throw new HttpRequestException(HttpRequestError.ConnectionError));

        Assert.Equal(ChargeOutcome.Unavailable, result.Outcome);
    }
}
