using System.Globalization;
using System.Text;
using System.Xml.Linq;
using Gateway.Core.Partners;
using Gateway.Core.Payments;

namespace Gateway.Infrastructure.Partners;

public sealed class SoapPaymentPartner(HttpClient http) : IPaymentPartner
{
    private static readonly XNamespace Soap = "http://schemas.xmlsoap.org/soap/envelope/";
    private static readonly XNamespace Pay = "http://fakepartner.example/payments";

    public string Name => "soap";

    public async Task<ChargeResult> ChargeAsync(Payment payment, CancellationToken ct)
    {
        var amount = ToPartnerAmount(payment.Amount);
        if (amount is null)
            return new ChargeResult(ChargeOutcome.Unsupported);

        var envelope = new XElement(Soap + "Envelope",
            new XElement(Soap + "Body",
                new XElement(Pay + "ChargeRequest",
                    new XElement(Pay + "Reference", payment.Id),
                    new XElement(Pay + "Amount", amount),
                    new XElement(Pay + "Currency", payment.Amount.Currency))));

        try
        {
            using var content = new StringContent(envelope.ToString(), Encoding.UTF8, "text/xml");
            using var response = await http.PostAsync("/PaymentService", content, ct);

            var reply = XDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            var fault = reply.Descendants("faultstring").FirstOrDefault()?.Value;

            if (fault == "CARD_DECLINED")
            	return new ChargeResult(ChargeOutcome.Declined);

            var result = reply.Descendants(Pay + "Result").FirstOrDefault()?.Value;
            var transactionId = reply.Descendants(Pay + "TransactionId").FirstOrDefault()?.Value;

            return response.IsSuccessStatusCode && result == "OK"
                ? new ChargeResult(ChargeOutcome.Approved, transactionId)
                : new ChargeResult(ChargeOutcome.Unknown);
        }
        catch (HttpRequestException ex) when (ex.HttpRequestError is HttpRequestError.ConnectionError or HttpRequestError.NameResolutionError)
        {
            return new ChargeResult(ChargeOutcome.Unavailable);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            return new ChargeResult(ChargeOutcome.Unknown);
        }
    }

    private static string? ToPartnerAmount(Money money) => money.Currency switch
    {
        "USD" or "EUR" or "GBP" => (money.MinorUnits / 100m).ToString("F2", CultureInfo.InvariantCulture),
        "JPY" => money.MinorUnits.ToString(CultureInfo.InvariantCulture),
        _ => null
    };
}

