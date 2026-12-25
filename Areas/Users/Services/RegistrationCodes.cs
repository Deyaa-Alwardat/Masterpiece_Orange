using System.Globalization;
using System.Security.Cryptography;
using Microsoft.Extensions.Caching.Memory;

namespace NEXUS_Masterpiece_Orange.Areas.Users.Services;

public sealed class RegistrationCodes : IDisposable
{
    private const long MaxEntries = 50_000;
    private readonly MemoryCache cache = new(new MemoryCacheOptions { SizeLimit = MaxEntries });
    private readonly object gate = new();
    private sealed record Challenge(string Code) { public int Failures; }

    public string? Issue(string email)
    {
        lock (gate)
        {
            if (cache.TryGetValue(("cooldown", email), out _)) return null;
            var code = RandomNumberGenerator.GetInt32(1_000_000).ToString("D6", CultureInfo.InvariantCulture);
            cache.Set(("cooldown", email), true, new MemoryCacheEntryOptions { Size = 1, AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(1) });
            cache.Set(("code", email), new Challenge(code), new MemoryCacheEntryOptions { Size = 1, AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2) });
            return code;
        }
    }

    public string? Verify(string email, string code)
    {
        lock (gate)
        {
            var key = ("code", email);
            if (!cache.TryGetValue<Challenge>(key, out var challenge) || challenge is null) return null;
            if (challenge.Code != code)
            {
                if (++challenge.Failures >= 5) cache.Remove(key);
                return null;
            }
            cache.Remove(key);
            var ticket = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            cache.Set(("ticket", ticket), email, new MemoryCacheEntryOptions { Size = 1, AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(30) });
            return ticket;
        }
    }

    public bool Consume(string email, string? ticket)
    {
        lock (gate)
        {
            if (ticket?.Length != 64 || cache.Get<string>(("ticket", ticket)) != email) return false;
            cache.Remove(("ticket", ticket));
            return true;
        }
    }

    public void Dispose() => cache.Dispose();
}
