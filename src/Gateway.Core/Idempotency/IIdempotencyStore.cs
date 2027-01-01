namespace Gateway.Core.Idempotency;

public interface IIdempotencyStore
{
    Task<bool> TryStartAsync(string key);
    Task CompleteAsync(string key, string response);
    Task<string?> GetResponseAsync(string key);
}
