using Gateway.Core.Idempotency;
using StackExchange.Redis;

namespace Gateway.Infrastructure.Idempotency;

public sealed class RedisIdempotencyStore(IConnectionMultiplexer redis) : IIdempotencyStore
{
    private const string Processing = "processing";
    private static readonly TimeSpan? Lifetime = TimeSpan.FromHours(24);

    private readonly IDatabase _db = redis.GetDatabase();

    public Task<bool> TryStartAsync(string key) =>
        _db.StringSetAsync(RedisKeyFor(key), Processing, Lifetime, When.NotExists);

    public Task CompleteAsync(string key, string response) =>
        _db.StringSetAsync(RedisKeyFor(key), response, Lifetime, When.Always);

    public async Task<string?> GetResponseAsync(string key)
    {
        string? value = await _db.StringGetAsync(RedisKeyFor(key));
        return value == Processing ? null : value;
    }

    private static RedisKey RedisKeyFor(string key) => $"idempotency:{key}";
}

