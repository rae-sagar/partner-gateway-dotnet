using Gateway.Core.Partners;
using Gateway.Core.Payments;
using Gateway.Infrastructure.Partners;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpClient<IPaymentPartner, RestPaymentPartner>(http =>
{
    http.BaseAddress = new Uri(builder.Configuration["Partners:Rest:BaseUrl"]!);
    http.Timeout = TimeSpan.FromSeconds(10);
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
