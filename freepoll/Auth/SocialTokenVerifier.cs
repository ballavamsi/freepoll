using Microsoft.Extensions.Logging;
using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading.Tasks;

namespace freepoll.Auth
{
    /// <summary>
    /// Verifies social login credentials by asking each provider directly.
    ///
    /// We call the providers over HTTPS rather than validating JWTs locally so the
    /// same implementation works on netcoreapp3.1 and on current .NET, and so we
    /// never have to ship our own signature/JWKS handling.
    ///
    /// Required configuration (environment variables):
    ///   FREEPOLL_GOOGLE_CLIENT_ID   - audience the Google id_token must be issued to
    ///   FREEPOLL_FACEBOOK_APP_ID    - app the Facebook token must belong to
    ///   FREEPOLL_FACEBOOK_APP_SECRET
    /// GitHub needs no app credentials: the access token is exchanged for the user.
    /// </summary>
    public class SocialTokenVerifier : ISocialTokenVerifier
    {
        private readonly HttpClient _http;
        private readonly ILogger<SocialTokenVerifier> _logger;

        public SocialTokenVerifier(HttpClient http, ILogger<SocialTokenVerifier> logger)
        {
            _http = http;
            _logger = logger;
        }

        public Task<SocialIdentity> VerifyAsync(string platform, string token)
        {
            if (string.IsNullOrWhiteSpace(platform) || string.IsNullOrWhiteSpace(token))
            {
                return Task.FromResult<SocialIdentity>(null);
            }

            switch (platform.Trim().ToLowerInvariant())
            {
                case "google": return VerifyGoogleAsync(token);
                case "github": return VerifyGithubAsync(token);
                case "facebook": return VerifyFacebookAsync(token);
                default:
                    _logger.LogWarning("Login attempted with unsupported platform {Platform}", platform);
                    return Task.FromResult<SocialIdentity>(null);
            }
        }

        private async Task<JsonElement?> GetJsonAsync(HttpRequestMessage request, string provider)
        {
            try
            {
                using (var response = await _http.SendAsync(request))
                {
                    var body = await response.Content.ReadAsStringAsync();
                    if (!response.IsSuccessStatusCode)
                    {
                        // Deliberately not logging the body: it can echo the token.
                        _logger.LogWarning("{Provider} rejected a token with status {Status}", provider, (int)response.StatusCode);
                        return null;
                    }
                    using (var doc = JsonDocument.Parse(body))
                    {
                        return doc.RootElement.Clone();
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Could not reach {Provider} to verify a login token", provider);
                return null;
            }
        }

        private static string Str(JsonElement e, string name)
        {
            return e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        }

        private static bool Flag(JsonElement e, string name)
        {
            if (!e.TryGetProperty(name, out var v)) return false;
            if (v.ValueKind == JsonValueKind.True) return true;
            if (v.ValueKind == JsonValueKind.String) return string.Equals(v.GetString(), "true", StringComparison.OrdinalIgnoreCase);
            return false;
        }

        // ---- Google -----------------------------------------------------------

        private async Task<SocialIdentity> VerifyGoogleAsync(string idToken)
        {
            var expectedAudience = Environment.GetEnvironmentVariable("FREEPOLL_GOOGLE_CLIENT_ID");
            if (string.IsNullOrWhiteSpace(expectedAudience))
            {
                // Fail closed: without an audience to check, a valid Google token
                // minted for any other site would be accepted here.
                _logger.LogError("FREEPOLL_GOOGLE_CLIENT_ID is not configured; refusing Google logins");
                return null;
            }

            // Google verifies the signature and expiry for us on this endpoint.
            var request = new HttpRequestMessage(HttpMethod.Get,
                "https://oauth2.googleapis.com/tokeninfo?id_token=" + Uri.EscapeDataString(idToken));

            var payload = await GetJsonAsync(request, "Google");
            if (payload == null) return null;
            var claims = payload.Value;

            var audience = Str(claims, "aud");
            if (!string.Equals(audience, expectedAudience, StringComparison.Ordinal))
            {
                _logger.LogWarning("Google token audience mismatch; rejecting login");
                return null;
            }

            var issuer = Str(claims, "iss");
            if (issuer != "accounts.google.com" && issuer != "https://accounts.google.com")
            {
                _logger.LogWarning("Google token issuer {Issuer} not recognised; rejecting login", issuer);
                return null;
            }

            var subject = Str(claims, "sub");
            if (string.IsNullOrWhiteSpace(subject)) return null;

            return new SocialIdentity
            {
                Platform = "google",
                PlatformId = subject,
                Email = Str(claims, "email")?.ToLowerInvariant(),
                EmailVerified = Flag(claims, "email_verified"),
                Name = Str(claims, "name"),
                PhotoUrl = Str(claims, "picture"),
            };
        }

        // ---- GitHub -----------------------------------------------------------

        private async Task<SocialIdentity> VerifyGithubAsync(string accessToken)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/user");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            request.Headers.UserAgent.ParseAdd("freepoll");
            request.Headers.Accept.ParseAdd("application/vnd.github+json");

            var payload = await GetJsonAsync(request, "GitHub");
            if (payload == null) return null;
            var profile = payload.Value;

            string platformId = null;
            if (profile.TryGetProperty("id", out var id))
            {
                platformId = id.ValueKind == JsonValueKind.Number
                    ? id.GetInt64().ToString()
                    : id.GetString();
            }
            if (string.IsNullOrWhiteSpace(platformId)) return null;

            // /user only returns a public email; ask for the verified primary one.
            var email = Str(profile, "email")?.ToLowerInvariant();
            var emailVerified = false;

            var emailsRequest = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/user/emails");
            emailsRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            emailsRequest.Headers.UserAgent.ParseAdd("freepoll");
            emailsRequest.Headers.Accept.ParseAdd("application/vnd.github+json");

            var emails = await GetJsonAsync(emailsRequest, "GitHub");
            if (emails != null && emails.Value.ValueKind == JsonValueKind.Array)
            {
                foreach (var entry in emails.Value.EnumerateArray())
                {
                    if (Flag(entry, "primary") && Flag(entry, "verified"))
                    {
                        email = Str(entry, "email")?.ToLowerInvariant();
                        emailVerified = true;
                        break;
                    }
                }
            }

            return new SocialIdentity
            {
                Platform = "github",
                PlatformId = platformId,
                Email = email,
                EmailVerified = emailVerified,
                Name = Str(profile, "name") ?? Str(profile, "login"),
                PhotoUrl = Str(profile, "avatar_url"),
            };
        }

        // ---- Facebook ---------------------------------------------------------

        private async Task<SocialIdentity> VerifyFacebookAsync(string accessToken)
        {
            var appId = Environment.GetEnvironmentVariable("FREEPOLL_FACEBOOK_APP_ID");
            var appSecret = Environment.GetEnvironmentVariable("FREEPOLL_FACEBOOK_APP_SECRET");
            if (string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(appSecret))
            {
                _logger.LogError("Facebook app credentials are not configured; refusing Facebook logins");
                return null;
            }

            // debug_token tells us which app the token was minted for. Without this
            // check, a token from any other Facebook app would be accepted.
            var debugUrl = "https://graph.facebook.com/debug_token"
                + "?input_token=" + Uri.EscapeDataString(accessToken)
                + "&access_token=" + Uri.EscapeDataString(appId + "|" + appSecret);

            var debug = await GetJsonAsync(new HttpRequestMessage(HttpMethod.Get, debugUrl), "Facebook");
            if (debug == null || !debug.Value.TryGetProperty("data", out var data)) return null;

            if (!Flag(data, "is_valid"))
            {
                _logger.LogWarning("Facebook reported the token as invalid; rejecting login");
                return null;
            }
            if (!string.Equals(Str(data, "app_id"), appId, StringComparison.Ordinal))
            {
                _logger.LogWarning("Facebook token belongs to a different app; rejecting login");
                return null;
            }

            var userId = Str(data, "user_id");
            if (string.IsNullOrWhiteSpace(userId)) return null;

            var profileUrl = "https://graph.facebook.com/v18.0/me"
                + "?fields=id,name,email,picture.type(large)"
                + "&access_token=" + Uri.EscapeDataString(accessToken);

            var profile = await GetJsonAsync(new HttpRequestMessage(HttpMethod.Get, profileUrl), "Facebook");

            string photo = null;
            string email = null;
            string name = null;
            if (profile != null)
            {
                var p = profile.Value;
                email = Str(p, "email")?.ToLowerInvariant();
                name = Str(p, "name");
                if (p.TryGetProperty("picture", out var pic)
                    && pic.TryGetProperty("data", out var picData))
                {
                    photo = Str(picData, "url");
                }
            }

            return new SocialIdentity
            {
                Platform = "facebook",
                PlatformId = userId,
                Email = email,
                // Facebook only surfaces emails it has already confirmed.
                EmailVerified = !string.IsNullOrWhiteSpace(email),
                Name = name,
                PhotoUrl = photo,
            };
        }
    }
}
