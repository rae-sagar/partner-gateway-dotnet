using Gateway.Core.Partners;
using Gateway.Core.Payments;
using Gateway.Infrastructure.Partners;

namespace Gateway.Tests;

public class UnknownHostTests
{
    private sealed class UnknownHostHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken ct) =>
            throw new HttpRequestException(HttpRequestError.NameResolutionError);
    }

    private static readonly HttpClient Http =
        new(new UnknownHostHandler()) { BaseAddress = new Uri("http://partner") };

    private static async Task AssertUnavailable(IPaymentPartner partner)
    {
        var payment = new Payment(Guid.NewGuid(), new Money(1050, "USD"));

        var result = await partner.ChargeAsync(payment, CancellationToken.None);

        Assert.Equal(ChargeOutcome.Unavailable, result.Outcome);
    }

    [Fact]
    public Task Rest_partner_is_unavailable() => AssertUnavailable(new RestPaymentPartner(Http));

    [Fact]
    public Task Soap_partner_is_unavailable() => AssertUnavailable(new SoapPaymentPartner(Http));
}
