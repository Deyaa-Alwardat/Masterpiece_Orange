using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
namespace NEXUS_Masterpiece_Orange.Areas.Users.Services;

// Per-account protection supplements the existing IP limiter. Keys never contain plaintext emails.
public sealed class LoginThrottle(TimeProvider clock)
{
    private const int MaxEntries = 50_000;
    private static readonly TimeSpan CleanupInterval = TimeSpan.FromMinutes(1);
    private sealed class Attempt { public int Failures; public DateTimeOffset Until; }
    private readonly ConcurrentDictionary<string, Attempt> attempts = new();
    private long lastCleanupTicks;
    private static string Key(string email) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(email.Trim().ToLowerInvariant())));
    public bool Blocked(string email)
    {
        if (!attempts.TryGetValue(Key(email), out var item)) return false;
        lock (item) return item.Until > clock.GetUtcNow() && item.Failures >= 5;
    }
    public void Failed(string email)
    {
        var now = clock.GetUtcNow();
        PruneIfDue(now, force: attempts.Count >= MaxEntries);
        var key = Key(email);
        if (!attempts.TryGetValue(key, out var item))
        {
            // Keep memory bounded under distributed spraying without dropping existing lockouts.
            if (attempts.Count >= MaxEntries) return;
            item = attempts.GetOrAdd(key, _ => new Attempt { Until = now.AddMinutes(15) });
        }
        lock (item) { if (item.Until <= now) { item.Failures = 0; item.Until = now.AddMinutes(15); } item.Failures++; }
    }
    public void Succeeded(string email) => attempts.TryRemove(Key(email), out _);

    private void PruneIfDue(DateTimeOffset now, bool force)
    {
        var previous = Interlocked.Read(ref lastCleanupTicks);
        var intervalTicks = force ? TimeSpan.FromSeconds(5).Ticks : CleanupInterval.Ticks;
        if (now.UtcTicks - previous < intervalTicks) return;
        if (Interlocked.CompareExchange(ref lastCleanupTicks, now.UtcTicks, previous) != previous) return;
        foreach (var pair in attempts)
        {
            lock (pair.Value)
            {
                if (pair.Value.Until <= now) attempts.TryRemove(pair.Key, out _);
            }
        }
    }
}
