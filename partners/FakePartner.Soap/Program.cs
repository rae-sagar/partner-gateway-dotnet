using System.Globalization;
using System.Xml.Linq;

var app = WebApplication.CreateBuilder(args).Build();

XNamespace soap = "http://schemas.xmlsoap.org/soap/envelope/";
XNamespace pay = "http://fakepartner.example/payments";

app.MapPost("/PaymentService", async (HttpRequest request) =>
{
    var xml = await XDocument.LoadAsync(request.Body, LoadOptions.None, CancellationToken.None);
    var amount = decimal.Parse(
        xml.Descendants(pay + "Amount").Single().Value, CultureInfo.InvariantCulture);

    if (amount == 50.00m)
        return Envelope(500, new XElement(soap + "Fault",
            new XElement("faultcode", "soap:Client"),
            new XElement("faultstring", "CARD_DECLINED")));

    return Envelope(200, new XElement(pay + "ChargeResponse",
        new XElement(pay + "TransactionId", $"TX-{Guid.NewGuid():N}"),
        new XElement(pay + "Result", "OK")));
});

app.Run();

IResult Envelope(int statusCode, XElement content)
{
    var xml = new XElement(soap + "Envelope",
        new XAttribute(XNamespace.Xmlns + "soap", soap),
        new XElement(soap + "Body", content));

    return Results.Text(xml.ToString(), "text/xml", statusCode: statusCode);
}
