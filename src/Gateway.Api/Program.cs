using System.Text.Json;
using Gateway.Core.Idempotency;
using Gateway.Core.Partners;
using Gateway.Core.Payments;
using Gateway.Infrastructure.Idempotency;
using Gateway.Infrastructure.Partners;
using Microsoft.AspNetCore.Mvc;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
    ConnectionMultiplexer.Connect(config["Redis:Connection"]!));
builder.Services.AddSingleton<IIdempotencyStore, RedisIdempotencyStore>();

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

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<PartnerCircuitBreakers>();

var partnerOrder = config.GetSection("Partners:Order").Get<string[]>() ?? [];
if (partnerOrder.Length == 0)
    throw new InvalidOperationException("Partners:Order must list at least one partner.");

builder.Services.AddTransient<IPaymentPartner>(services =>
    new PaymentRouter(partnerOrder.Select(name => CreatePartner(services, name)).ToList()));

builder.Services.AddTransient<PaymentProcessor>();

var app = builder.Build();

app.MapPost("/payments", async (
    [FromHeader(Name = "Idempotency-Key")] string? key,
    CreatePaymentRequest request,
    IIdempotencyStore store,
    PaymentProcessor processor) =>
{
    if (string.IsNullOrWhiteSpace(key))
        return Results.BadRequest(new { error = "The Idempotency-Key header is required." });

    Money amount;
    try
    {
        amount = new Money(request.Amount, request.Currency);
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }

    if (!await store.TryStartAsync(key))
    {
        var saved = await store.GetResponseAsync(key);
        return saved is null
            ? Results.Conflict(new { error = "This payment is already being processed." })
            : Results.Content(saved, "application/json");
    }

    var payment = new Payment(Guid.NewGuid(), amount);
    var result = await processor.ProcessAsync(payment, CancellationToken.None);

    var response = JsonSerializer.Serialize(new
    {
        id = payment.Id,
        status = payment.Status.ToString(),
        partner = result.Partner
    });
    await store.CompleteAsync(key, response);

    return Results.Content(response, "application/json");
});

app.Run();

static IPaymentPartner CreatePartner(IServiceProvider services, string name)
{
    IPaymentPartner partner = name switch
    {
        "rest" => services.GetRequiredService<RestPaymentPartner>(),
        "soap" => services.GetRequiredService<SoapPaymentPartner>(),
        _ => throw new InvalidOperationException($"Unknown partner '{name}'.")
    };

    var withRetries = new RetryingPaymentPartner(
        partner, services.GetRequiredService<ILogger<RetryingPaymentPartner>>());

    return new CircuitBreakingPaymentPartner(
        withRetries, services.GetRequiredService<PartnerCircuitBreakers>());
}

record CreatePaymentRequest(long Amount, string Currency);
