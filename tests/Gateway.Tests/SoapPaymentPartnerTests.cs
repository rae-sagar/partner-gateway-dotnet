using System.Net;
using System.Text;
using Gateway.Core.Partners;
using Gateway.Core.Payments;
using Gateway.Infrastructure.Partners;

namespace Gateway.Tests;

public class SoapPaymentPartnerTests
{
    private const string Ok =
        "<r xmlns='http://fakepartner.example/payments'><TransactionId>TX-1</TransactionId><Result>OK</Result></r>";
    private const string Declined = "<r><faultstring>CARD_DECLINED</faultstring></r>";
    private const string Crash = "Server crashed";

    private sealed class StubHandler(Func<HttpResponseMessage> reply) : HttpMessageHandler
    {
        public string SentBody { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken ct)
        {
            SentBody = await request.Content!.ReadAsStringAsync(ct);
            return reply();
        }
    }

    private static HttpResponseMessage Reply(int code, string body) =>
        new((HttpStatusCode)code) { Content = new StringContent(body, Encoding.UTF8, "text/xml") };

    private static Task<ChargeResult> Charge(StubHandler handler, string currency = "USD")
    {
        var http = new HttpClient(handler) { BaseAddress = new Uri("http://partner") };
        var payment = new Payment(Guid.NewGuid(), new Money(1050, currency));
        return new SoapPaymentPartner(http).ChargeAsync(payment, CancellationToken.None);
    }

    [Theory]
    [InlineData(200, Ok, ChargeOutcome.Approved)]
    [InlineData(500, Declined, ChargeOutcome.Declined)]
    [InlineData(500, Crash, ChargeOutcome.Unknown)]
    public async Task Reply_becomes_outcome(int code, string body, ChargeOutcome expected)
    {
        var result = await Charge(new StubHandler(() => Reply(code, body)));

        Assert.Equal(expected, result.Outcome);
    }

    [Fact]
    public async Task Connection_failure_is_unavailable()
    {
        var result = await Charge(new StubHandler(() =>
            throw new HttpRequestException(HttpRequestError.ConnectionError)));

        Assert.Equal(ChargeOutcome.Unavailable, result.Outcome);
    }

    [Theory]
    [InlineData("USD", ">10.50<")]
    [InlineData("JPY", ">1050<")]
    public async Task Amount_is_sent_in_partner_format(string currency, string expected)
    {
        var handler = new StubHandler(() => Reply(200, Ok));

        await Charge(handler, currency);

        Assert.Contains(expected, handler.SentBody);
    }
}
