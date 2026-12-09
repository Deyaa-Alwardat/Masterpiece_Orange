using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
namespace NEXUS_Masterpiece_Orange.Areas.Users.Services;

// Per-account protection supplements the existing IP limiter. Keys never contain plaintext emails.
public sealed class LoginThrottle(TimeProvider clock)
{
    private sealed class Attempt { public int Failures; public DateTimeOffset Until; }
    private readonly ConcurrentDictionary<string, Attempt> attempts = new();
    private static string Key(string email) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(email.Trim().ToLowerInvariant())));
    public bool Blocked(string email)
    {
        if (!attempts.TryGetValue(Key(email), out var item)) return false;
        lock (item) return item.Until > clock.GetUtcNow() && item.Failures >= 5;
    }
    public void Failed(string email)
    {
        var now = clock.GetUtcNow();
        foreach (var pair in attempts) if (pair.Value.Until <= now) attempts.TryRemove(pair.Key, out _);
        var item = attempts.GetOrAdd(Key(email), _ => new Attempt { Until = now.AddMinutes(15) });
        lock (item) { if (item.Until <= now) { item.Failures = 0; item.Until = now.AddMinutes(15); } item.Failures++; }
    }
    public void Succeeded(string email) => attempts.TryRemove(Key(email), out _);
}
