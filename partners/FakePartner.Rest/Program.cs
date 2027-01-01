var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.MapPost("/v1/charges", (ChargeRequest request) =>
{
    if (request.Amount == 5000)
        return Results.Json(new ChargeResponse(null, "declined"), statusCode: 402);

    if (request.Amount == 7000)
        return Results.StatusCode(500);

    return Results.Ok(new ChargeResponse($"ch_{Guid.NewGuid():N}", "succeeded"));
});

app.Run();

record ChargeRequest(string Reference, long Amount, string Currency);
record ChargeResponse(string? Id, string Status);

