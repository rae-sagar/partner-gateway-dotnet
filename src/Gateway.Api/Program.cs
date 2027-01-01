using System.Text.Json;
using Gateway.Core.Idempotency;
using Gateway.Core.Partners;
using Gateway.Core.Payments;
using Gateway.Infrastructure.Idempotency;
using Gateway.Infrastructure.Partners;
using Gateway.Infrastructure.Payments;
using Gateway.Infrastructure.Webhooks;
using Microsoft.AspNetCore.Mvc;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
    ConnectionMultiplexer.Connect(config["Redis:Connection"]!));
builder.Services.AddSingleton<IIdempotencyStore, RedisIdempotencyStore>();
builder.Services.AddSingleton<IPaymentStore, RedisPaymentStore>();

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
builder.Services.AddSingleton<WebhookVerifier>();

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
    IPaymentStore payments,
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
    await payments.AddAsync(payment);

    var result = await processor.ProcessAsync(payment, CancellationToken.None);
    if (payment.Status != PaymentStatus.Pending)
        await payments.TrySettleAsync(payment.Id, payment.Status);

    var status = await payments.GetStatusAsync(payment.Id);

    var response = JsonSerializer.Serialize(new
    {
        id = payment.Id,
        status = status.ToString(),
        partner = result.Partner
    });
    await store.CompleteAsync(key, response);

    return Results.Content(response, "application/json");
});

app.MapGet("/payments/{id:guid}", async (Guid id, IPaymentStore payments) =>
{
    var status = await payments.GetStatusAsync(id);
    return status is null
        ? Results.NotFound()
        : Results.Ok(new { id, status = status.ToString() });
});

app.MapPost("/webhooks/{partner}", async (
    string partner,
    [FromHeader(Name = "X-Timestamp")] string? timestamp,
    [FromHeader(Name = "X-Signature")] string? signature,
    HttpRequest request,
    WebhookVerifier verifier,
    IPaymentStore payments,
    ILogger<WebhookVerifier> logger) =>
{
    var secret = config[$"Webhooks:Secrets:{partner}"];
    if (string.IsNullOrEmpty(secret))
        return Results.NotFound();

    using var reader = new StreamReader(request.Body);
    var body = await reader.ReadToEndAsync();

    if (!verifier.IsValid(secret, timestamp, signature, body))
        return Results.Unauthorized();

    WebhookMessage? message;
    try
    {
        message = JsonSerializer.Deserialize<WebhookMessage>(body, JsonSerializerOptions.Web);
    }
    catch (JsonException)
    {
        return Results.BadRequest();
    }

    PaymentStatus? newStatus = message?.Status switch
    {
        "paid" => PaymentStatus.Paid,
        "failed" => PaymentStatus.Failed,
        _ => null
    };

    if (message is null || newStatus is null || string.IsNullOrWhiteSpace(message.EventId))
        return Results.BadRequest();

    if (await payments.GetStatusAsync(message.Reference) is null)
        return Results.NotFound();

    var changed = await payments.TrySettleAsync(
        message.Reference, newStatus.Value, $"{partner}:{message.EventId}");

    logger.LogInformation("Webhook {EventId} from {Partner}: {Result}.",
        message.EventId, partner, changed ? $"payment is now {newStatus}" : "ignored, repeated event or already settled");

    return Results.Ok();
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
record WebhookMessage(string? EventId, Guid Reference, string? Status);

