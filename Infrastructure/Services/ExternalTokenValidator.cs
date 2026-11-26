using Google.Apis.Auth;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Infrastructure.Services
{
    /// <summary>
    /// Google: <see cref="GoogleJsonWebSignature"/> with the app's OAuth client IDs as audience
    /// (config <c>ExternalAuth:Google:ClientIds</c>). Apple: the JWT is checked against Apple's
    /// published keys (https://appleid.apple.com/auth/keys, cached), issuer https://appleid.apple.com
    /// and audience <c>ExternalAuth:Apple:ClientIds</c> (the iOS bundle id by default).
    /// </summary>
    public class ExternalTokenValidator : IExternalTokenValidator
    {
        private const string AppleIssuer = "https://appleid.apple.com";
        private const string AppleKeysUrl = "https://appleid.apple.com/auth/keys";
        private const string AppleKeysCacheKey = "ExternalAuth:AppleJwks";
        private static readonly string[] DefaultAppleClientIds = ["com.yallascoot.app"];

        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IMemoryCache _cache;
        private readonly ILogger<ExternalTokenValidator> _logger;

        public ExternalTokenValidator(
            IConfiguration configuration,
            IHttpClientFactory httpClientFactory,
            IMemoryCache cache,
            ILogger<ExternalTokenValidator> logger)
        {
            _configuration = configuration;
            _httpClientFactory = httpClientFactory;
            _cache = cache;
            _logger = logger;
        }

        public async Task<ExternalTokenValidationResult> ValidateAsync(string provider, string idToken, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(idToken))
                return ExternalTokenValidationResult.Fail("ID token is required");

            return ExternalLoginProviders.Normalize(provider) switch
            {
                ExternalLoginProviders.Google => await ValidateGoogleAsync(idToken.Trim()),
                ExternalLoginProviders.Apple => await ValidateAppleAsync(idToken.Trim(), cancellationToken),
                _ => ExternalTokenValidationResult.Fail("Provider must be 'Google' or 'Apple'")
            };
        }

        private async Task<ExternalTokenValidationResult> ValidateGoogleAsync(string idToken)
        {
            var clientIds = ReadClientIds("ExternalAuth:Google:ClientIds");
            if (clientIds.Length == 0)
                return ExternalTokenValidationResult.Fail("Google sign-in is not configured");

            GoogleJsonWebSignature.Payload payload;
            try
            {
                payload = await GoogleJsonWebSignature.ValidateAsync(idToken, new GoogleJsonWebSignature.ValidationSettings
                {
                    Audience = clientIds
                });
            }
            catch (InvalidJwtException ex)
            {
                _logger.LogInformation("Rejected Google ID token: {Reason}", ex.Message);
                return ExternalTokenValidationResult.Fail("Invalid Google token");
            }

            if (string.IsNullOrWhiteSpace(payload.Subject))
                return ExternalTokenValidationResult.Fail("Invalid Google token");

            // Only an address Google has verified is used to match an existing customer.
            var email = payload.EmailVerified && !string.IsNullOrWhiteSpace(payload.Email) ? payload.Email.Trim() : null;
            var name = string.IsNullOrWhiteSpace(payload.Name) ? null : payload.Name.Trim();
            return ExternalTokenValidationResult.Ok(new ExternalIdentity(ExternalLoginProviders.Google, payload.Subject, email, name));
        }

        private async Task<ExternalTokenValidationResult> ValidateAppleAsync(string idToken, CancellationToken cancellationToken)
        {
            var clientIds = ReadClientIds("ExternalAuth:Apple:ClientIds");
            if (clientIds.Length == 0)
                clientIds = DefaultAppleClientIds;

            var handler = new JsonWebTokenHandler();
            string? keyId;
            try
            {
                keyId = handler.ReadJsonWebToken(idToken).Kid;
            }
            catch (Exception)
            {
                return ExternalTokenValidationResult.Fail("Invalid Apple token");
            }

            IList<SecurityKey> keys;
            try
            {
                keys = await GetAppleKeysAsync(forceRefresh: false, cancellationToken);
                // Apple rotates its keys: a kid that is not in the cached set means the set is old.
                if (!string.IsNullOrEmpty(keyId) && keys.All(k => k.KeyId != keyId))
                    keys = await GetAppleKeysAsync(forceRefresh: true, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not load Apple sign-in keys");
                return ExternalTokenValidationResult.Fail("Apple sign-in is temporarily unavailable. Please try again.");
            }

            var result = await handler.ValidateTokenAsync(idToken, new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = AppleIssuer,
                ValidateAudience = true,
                ValidAudiences = clientIds,
                ValidateLifetime = true,
                RequireExpirationTime = true,
                ClockSkew = TimeSpan.FromMinutes(5),
                ValidateIssuerSigningKey = true,
                RequireSignedTokens = true,
                IssuerSigningKeys = keys
            });

            if (!result.IsValid)
            {
                _logger.LogInformation("Rejected Apple ID token: {Reason}", result.Exception?.Message);
                return ExternalTokenValidationResult.Fail("Invalid Apple token");
            }

            var subject = ClaimString(result.Claims, "sub");
            if (string.IsNullOrWhiteSpace(subject))
                return ExternalTokenValidationResult.Fail("Invalid Apple token");

            // Apple puts only addresses it has verified (or its private relay address) in the token
            // and sends email_verified as "true" / true. An address marked unverified is not trusted.
            var email = ClaimString(result.Claims, "email");
            var verified = ClaimString(result.Claims, "email_verified");
            if (string.IsNullOrWhiteSpace(email) || string.Equals(verified, "false", StringComparison.OrdinalIgnoreCase))
                email = null;

            return ExternalTokenValidationResult.Ok(new ExternalIdentity(ExternalLoginProviders.Apple, subject, email?.Trim(), null));
        }

        private async Task<IList<SecurityKey>> GetAppleKeysAsync(bool forceRefresh, CancellationToken cancellationToken)
        {
            if (!forceRefresh && _cache.TryGetValue(AppleKeysCacheKey, out IList<SecurityKey>? cached) && cached is { Count: > 0 })
                return cached;

            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(10);
            var json = await client.GetStringAsync(AppleKeysUrl, cancellationToken);
            var keys = new JsonWebKeySet(json).GetSigningKeys();
            if (keys.Count == 0)
                throw new InvalidOperationException("Apple returned no signing keys");

            _cache.Set(AppleKeysCacheKey, keys, TimeSpan.FromHours(12));
            return keys;
        }

        private string[] ReadClientIds(string section) =>
            (_configuration.GetSection(section).Get<string[]>() ?? [])
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Select(id => id.Trim())
                .ToArray();

        private static string? ClaimString(IDictionary<string, object> claims, string name) =>
            claims.TryGetValue(name, out var value) ? value?.ToString() : null;
    }
}
