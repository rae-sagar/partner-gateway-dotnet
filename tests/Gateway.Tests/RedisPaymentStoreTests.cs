using Gateway.Core.Payments;
using Gateway.Infrastructure.Payments;
using StackExchange.Redis;

namespace Gateway.Tests;

public sealed class RedisPaymentStoreTests : IAsyncLifetime
{
    private readonly Payment _payment = new(Guid.NewGuid(), new Money(1050, "USD"));
    private IConnectionMultiplexer _redis = null!;
    private RedisPaymentStore _store = null!;

    public async Task InitializeAsync()
    {
        _redis = await ConnectionMultiplexer.ConnectAsync("localhost:6379");
        _store = new RedisPaymentStore(_redis);
        await _store.AddAsync(_payment);
    }

    public async Task DisposeAsync() => await _redis.DisposeAsync();

    private static string NewEvent() => Guid.NewGuid().ToString();

    [Fact]
    public async Task New_payment_is_pending() =>
        Assert.Equal(PaymentStatus.Pending, await _store.GetStatusAsync(_payment.Id));

    [Fact]
    public async Task Webhook_settles_a_pending_payment()
    {
        Assert.True(await _store.TrySettleAsync(_payment.Id, PaymentStatus.Paid, NewEvent()));
        Assert.Equal(PaymentStatus.Paid, await _store.GetStatusAsync(_payment.Id));
    }

    [Theory]
    [InlineData(PaymentStatus.Paid, PaymentStatus.Failed)]
    [InlineData(PaymentStatus.Failed, PaymentStatus.Paid)]
    public async Task Settled_payment_never_changes(PaymentStatus first, PaymentStatus second)
    {
        await _store.TrySettleAsync(_payment.Id, first, NewEvent());

        Assert.False(await _store.TrySettleAsync(_payment.Id, second, NewEvent()));
        Assert.Equal(first, await _store.GetStatusAsync(_payment.Id));
    }

    [Fact]
    public async Task Repeated_event_is_ignored()
    {
        var eventKey = NewEvent();
        await _store.TrySettleAsync(_payment.Id, PaymentStatus.Paid, eventKey);

        Assert.False(await _store.TrySettleAsync(_payment.Id, PaymentStatus.Paid, eventKey));
    }

    [Fact]
    public async Task Only_one_of_ten_simultaneous_events_wins()
    {
        var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ =>
            _store.TrySettleAsync(_payment.Id, PaymentStatus.Paid, NewEvent())));

        Assert.Single(results, won => won);
    }

    [Fact]
    public async Task Unknown_payment_is_not_created()
    {
        var id = Guid.NewGuid();

        Assert.False(await _store.TrySettleAsync(id, PaymentStatus.Paid, NewEvent()));
        Assert.Null(await _store.GetStatusAsync(id));
    }
}
