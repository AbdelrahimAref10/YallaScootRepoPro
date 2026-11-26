namespace Infrastructure.Services
{
    /// <summary>Sign-in providers a customer can use instead of a password (stored as VO_UserLogin.LoginProvider).</summary>
    public static class ExternalLoginProviders
    {
        public const string Google = "Google";
        public const string Apple = "Apple";

        /// <summary>"google" / "APPLE" → the canonical name, or null for anything else.</summary>
        public static string? Normalize(string? provider) => provider?.Trim().ToLowerInvariant() switch
        {
            "google" => Google,
            "apple" => Apple,
            _ => null
        };
    }

    /// <summary>Who the provider says signed in. <see cref="Email"/> is only set when the provider vouches for it.</summary>
    public sealed record ExternalIdentity(string Provider, string Subject, string? Email, string? FullName);

    public sealed class ExternalTokenValidationResult
    {
        public bool IsValid { get; init; }
        public string? Error { get; init; }
        public ExternalIdentity? Identity { get; init; }

        public static ExternalTokenValidationResult Fail(string error) => new() { IsValid = false, Error = error };
        public static ExternalTokenValidationResult Ok(ExternalIdentity identity) => new() { IsValid = true, Identity = identity };
    }

    /// <summary>Checks a Google / Apple ID token server-side (signature, issuer, audience, expiry).</summary>
    public interface IExternalTokenValidator
    {
        Task<ExternalTokenValidationResult> ValidateAsync(string provider, string idToken, CancellationToken cancellationToken = default);
    }
}
