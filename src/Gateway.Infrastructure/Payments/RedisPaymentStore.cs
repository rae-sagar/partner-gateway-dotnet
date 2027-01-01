using Gateway.Core.Payments;
using StackExchange.Redis;

namespace Gateway.Infrastructure.Payments;

public sealed class RedisPaymentStore(IConnectionMultiplexer redis) : IPaymentStore
{
    private static readonly TimeSpan EventLifetime = TimeSpan.FromDays(7);

    private readonly IDatabase _db = redis.GetDatabase();

    public Task AddAsync(Payment payment) =>
        _db.StringSetAsync(StatusKey(payment.Id), payment.Status.ToString());

    public async Task<PaymentStatus?> GetStatusAsync(Guid id)
    {
        var status = await _db.StringGetAsync(StatusKey(id));
        return status.IsNull ? null : Enum.Parse<PaymentStatus>(status.ToString());
    }

    public async Task<bool> TrySettleAsync(Guid id, PaymentStatus status, string? eventKey = null)
    {
        var transaction = _db.CreateTransaction();

        transaction.AddCondition(Condition.StringEqual(StatusKey(id), nameof(PaymentStatus.Pending)));

        if (eventKey is not null)
        {
            RedisKey key = $"webhook-event:{eventKey}";
            transaction.AddCondition(Condition.KeyNotExists(key));
            _ = transaction.StringSetAsync(key, "handled", EventLifetime, When.Always);
        }

        _ = transaction.StringSetAsync(StatusKey(id), status.ToString());

        return await transaction.ExecuteAsync();
    }

    private static RedisKey StatusKey(Guid id) => $"payment:{id}:status";
}
