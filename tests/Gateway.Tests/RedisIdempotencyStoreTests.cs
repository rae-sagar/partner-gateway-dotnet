using Gateway.Infrastructure.Idempotency;
using StackExchange.Redis;

namespace Gateway.Tests;

public class RedisIdempotencyStoreTests
{
    private static async Task<RedisIdempotencyStore> CreateStore() =>
        new(await ConnectionMultiplexer.ConnectAsync("localhost:6379"));

    [Fact]
    public async Task Only_one_of_many_simultaneous_requests_can_start()
    {
        var store = await CreateStore();
        var key = Guid.NewGuid().ToString();

        var results = await Task.WhenAll(
            Enumerable.Range(0, 10).Select(_ => store.TryStartAsync(key)));

        Assert.Single(results, started => started);
    }

    [Fact]
    public async Task Response_is_available_only_after_completion()
    {
        var store = await CreateStore();
        var key = Guid.NewGuid().ToString();

        await store.TryStartAsync(key);
        Assert.Null(await store.GetResponseAsync(key));

        await store.CompleteAsync(key, "paid");
        Assert.Equal("paid", await store.GetResponseAsync(key));
    }
}
