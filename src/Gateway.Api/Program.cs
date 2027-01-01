using Gateway.Core.Partners;
using Gateway.Core.Payments;
using Gateway.Infrastructure.Partners;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

builder.Services.AddHttpClient<RestPaymentPartner>(http =>
{
    http.BaseAddress = new Uri(config["Partners:Rest:BaseUrl"]!);
    http.Timeout = TimeSpan.FromSeconds(10);
});

builder.Services.AddHttpClient<SoapPaymentPartner>(http =>
{
    http.BaseAddress = new Uri(config["Partners:Soap:BaseUrl"]!);
    http.Timeout = TimeSpan.FromSeconds(10);
});

builder.Services.AddTransient<IPaymentPartner>(services => config["Partners:Active"] switch
{
    "rest" => services.GetRequiredService<RestPaymentPartner>(),
    "soap" => services.GetRequiredService<SoapPaymentPartner>(),
    var other => throw new InvalidOperationException($"Unknown partner '{other}'.")
});

builder.Services.AddTransient<PaymentProcessor>();

var app = builder.Build();

app.MapPost("/payments", async (CreatePaymentRequest request, PaymentProcessor processor) =>
{
    Money amount;
    try
    {
        amount = new Money(request.Amount, request.Currency);
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }

    var payment = new Payment(Guid.NewGuid(), amount);
    await processor.ProcessAsync(payment, CancellationToken.None);

    return Results.Ok(new { payment.Id, Status = payment.Status.ToString() });
});

app.Run();

record CreatePaymentRequest(long Amount, string Currency);
