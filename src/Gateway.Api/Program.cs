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

builder.Services.AddTransient<IPaymentPartner>(services =>
{
    IPaymentPartner partner = config["Partners:Active"] switch
    {
        "rest" => services.GetRequiredService<RestPaymentPartner>(),
        "soap" => services.GetRequiredService<SoapPaymentPartner>(),
        var other => throw new InvalidOperationException($"Unknown partner '{other}'.")
    };

    var withRetries = new RetryingPaymentPartner(
        partner, services.GetRequiredService<ILogger<RetryingPaymentPartner>>());

    return new CircuitBreakingPaymentPartner(
        withRetries, services.GetRequiredService<PartnerCircuitBreakers>());
});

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
    await processor.ProcessAsync(payment, CancellationToken.None);

    var response = JsonSerializer.Serialize(
        new { id = payment.Id, status = payment.Status.ToString() });
    await store.CompleteAsync(key, response);

    return Results.Content(response, "application/json");
});

app.Run();

record CreatePaymentRequest(long Amount, string Currency);
