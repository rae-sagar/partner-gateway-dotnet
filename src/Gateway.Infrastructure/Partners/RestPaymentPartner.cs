using System.Net;
using System.Net.Http.Json;
using Gateway.Core.Partners;
using Gateway.Core.Payments;

namespace Gateway.Infrastructure.Partners;

public sealed class RestPaymentPartner(HttpClient http) : IPaymentPartner
{
    public string Name => "rest";

    public async Task<ChargeResult> ChargeAsync(Payment payment, CancellationToken ct)
    {
        var request = new RestChargeRequest(
            payment.Id.ToString(), payment.Amount.MinorUnits, payment.Amount.Currency);

        try
        {
            using var response = await http.PostAsJsonAsync("/v1/charges", request, ct);

            if (response.StatusCode == HttpStatusCode.PaymentRequired)
                return new ChargeResult(ChargeOutcome.Declined);

            if (!response.IsSuccessStatusCode)
                return new ChargeResult(ChargeOutcome.Unknown);

            var body = await response.Content.ReadFromJsonAsync<RestChargeResponse>(ct);

            return body?.Status == "succeeded"
                ? new ChargeResult(ChargeOutcome.Approved, body.Id)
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

    private sealed record RestChargeRequest(string Reference, long Amount, string Currency);
    private sealed record RestChargeResponse(string? Id, string Status);
}
