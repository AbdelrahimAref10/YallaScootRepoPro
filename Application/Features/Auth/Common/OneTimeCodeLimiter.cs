using Microsoft.Extensions.Caching.Memory;

namespace Application.Features.Auth.Common
{
    public enum CodePurpose
    {
        Activation,
        PasswordReset
    }

    /// <summary>
    /// Limits per mobile number, kept in memory: the code endpoints are public, so without them anyone
    /// could burn the SMS balance and the daily email quota, or try every code.
    /// </summary>
    public sealed class OneTimeCodeLimiter
    {
        public const string TooSoon = "Please wait a few seconds before asking for another code.";
        public const string TooManySends = "Too many codes were requested. Please try again later or contact support.";
        public const string TooManyGuesses = "Too many attempts. Please try again in 15 minutes.";

        private const int MaxSendsPerHour = 5;
        private const int MaxGuesses = 10;
        // The app counts 30 seconds; a little less here so its own timer never hits this.
        private static readonly TimeSpan SendGap = TimeSpan.FromSeconds(25);

        private readonly IMemoryCache _cache;
        private readonly object _gate = new();

        public OneTimeCodeLimiter(IMemoryCache cache)
        {
            _cache = cache;
        }

        /// <summary>Null when a code may be sent on this channel now, otherwise the reason it may not.</summary>
        public string? TrySend(CodePurpose purpose, string channel, string mobileNumber)
        {
            var key = $"code-send:{purpose}:{channel}:{mobileNumber}";
            lock (_gate)
            {
                if (_cache.TryGetValue(key + ":gap", out _))
                    return TooSoon;
                if (!Count(key, MaxSendsPerHour, TimeSpan.FromHours(1)))
                    return TooManySends;
                _cache.Set(key + ":gap", true, SendGap);
                return null;
            }
        }

        /// <summary>False after too many codes were tried for this number.</summary>
        public bool TryGuess(CodePurpose purpose, string? mobileNumber)
        {
            lock (_gate)
                return Count($"code-guess:{purpose}:{mobileNumber}", MaxGuesses, TimeSpan.FromMinutes(15));
        }

        private bool Count(string key, int max, TimeSpan window)
        {
            // The entry holds its own counter, so counting up does not move the end of the window.
            var counter = _cache.GetOrCreate(key, entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = window;
                return new int[1];
            })!;
            if (counter[0] >= max)
                return false;
            counter[0]++;
            return true;
        }
    }
}
