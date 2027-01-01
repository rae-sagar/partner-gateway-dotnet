using Gateway.Infrastructure.Webhooks;
using Microsoft.Extensions.Time.Testing;

namespace Gateway.Tests;

public class WebhookVerifierTests
{
    private const string Secret = "test-secret";
    private const string Body = """{"reference":"123","status":"paid"}""";

    private readonly FakeTimeProvider _time = new();
    private readonly WebhookVerifier _verifier;

    public WebhookVerifierTests() => _verifier = new(_time);

    private string Now(int minutesFromNow = 0) =>
        _time.GetUtcNow().AddMinutes(minutesFromNow).ToUnixTimeSeconds().ToString();

    [Fact]
    public void Real_message_is_accepted()
    {
        var signature = WebhookVerifier.Sign(Secret, Now(), Body);

        Assert.True(_verifier.IsValid(Secret, Now(), signature, Body));
    }

    [Fact]
    public void Changed_message_is_rejected()
    {
        var signature = WebhookVerifier.Sign(Secret, Now(), Body);

        Assert.False(_verifier.IsValid(Secret, Now(), signature, Body.Replace("123", "999")));
    }

    [Fact]
    public void Wrong_secret_is_rejected()
    {
        var signature = WebhookVerifier.Sign("attacker-guess", Now(), Body);

        Assert.False(_verifier.IsValid(Secret, Now(), signature, Body));
    }

    [Theory]
    [InlineData(-6)]
    [InlineData(6)]
    public void Message_from_the_wrong_time_is_rejected(int minutes)
    {
        var signature = WebhookVerifier.Sign(Secret, Now(minutes), Body);

        Assert.False(_verifier.IsValid(Secret, Now(minutes), signature, Body));
    }

    [Fact]
    public void Missing_timestamp_is_rejected() =>
        Assert.False(_verifier.IsValid(Secret, null, "abc", Body));

    [Fact]
    public void Missing_signature_is_rejected() =>
        Assert.False(_verifier.IsValid(Secret, Now(), null, Body));
}
