using freepoll.Mapping;
using freepoll.Auth;
using freepoll.Common;
using freepoll.Models;
using freepoll.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.RateLimiting;
using static freepoll.Common.ResponseMessages;

namespace freepoll.Controllers
{
    [Route("api/user")]
    public class UserController : ControllerBase
    {
        private readonly FreePollDBContext _dBContext;
        private readonly FreePollMapper _mapper;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IMemoryCache _memoryCache;
        private readonly ISocialTokenVerifier _tokenVerifier;
        private readonly ILogger<UserController> _logger;

        public UserController(
            FreePollDBContext dBContext,
            FreePollMapper mapper,
            IHttpContextAccessor httpContextAccessor,
            IMemoryCache memoryCache,
            ISocialTokenVerifier tokenVerifier,
            ILogger<UserController> logger)
        {
            _dBContext = dBContext;
            _mapper = mapper;
            _httpContextAccessor = httpContextAccessor;
            _memoryCache = memoryCache;
            _tokenVerifier = tokenVerifier;
            _logger = logger;
        }

        /// <summary>
        /// Exchanges a social provider credential for a freepoll session token.
        /// </summary>
        /// <remarks>
        /// The caller must send the credential it received from the provider
        /// (Google id_token, or a GitHub/Facebook access token). Identity is taken
        /// from whatever the provider confirms, never from the request body:
        /// previously the endpoint trusted the caller's own email and platform id,
        /// which let anyone obtain a session for any account.
        /// </remarks>
        [Route("login")]
        [HttpPost]
        [EnableRateLimiting("login")]
        public async Task<IActionResult> UserLogin([FromBody] LoginViewModel logindetails)
        {
            if (logindetails?.platformdetail == null)
            {
                return BadRequest(Messages.UnauthorizedUserError);
            }

            var identity = await _tokenVerifier.VerifyAsync(
                logindetails.platformdetail.platform,
                logindetails.platformdetail.token);

            if (identity == null)
            {
                _logger.LogWarning("Rejected a login: provider did not confirm the credential");
                return Unauthorized(Messages.UnauthorizedUserError);
            }

            if (string.IsNullOrWhiteSpace(identity.Email) || !identity.EmailVerified)
            {
                // Accounts are keyed by email, so an unverified one would let a
                // caller claim somebody else's address at the provider.
                _logger.LogWarning("Rejected a {Platform} login: no verified email", identity.Platform);
                return Unauthorized(Messages.UnauthorizedUserError);
            }

            var email = identity.Email;

            // Match on the provider id first: it survives the user changing their
            // email at the provider. Fall back to email for pre-existing accounts.
            var user = _dBContext.User.FirstOrDefault(x =>
                           (identity.Platform == "google" && x.Google == identity.PlatformId) ||
                           (identity.Platform == "github" && x.Github == identity.PlatformId) ||
                           (identity.Platform == "facebook" && x.Facebook == identity.PlatformId))
                       ?? _dBContext.User.FirstOrDefault(x => x.Email == email);

            if (user == null)
            {
                user = new User
                {
                    Name = identity.Name,
                    Email = email,
                    Password = string.Empty,
                    PhotoUrl = identity.PhotoUrl,
                    Github = string.Empty,
                    Google = string.Empty,
                    Facebook = string.Empty,
                    CreatedTime = DateTime.UtcNow,
                    Status = 1,
                    UserGuid = Guid.NewGuid().ToString(),
                };
                LinkPlatform(user, identity);
                _dBContext.User.Add(user);
                _dBContext.SaveChanges();
            }
            else
            {
                if (user.Status == 0)
                {
                    return BadRequest(Messages.Inactiveusererror);
                }

                // Only link a provider to an account whose verified email matches,
                // so a fresh provider account cannot attach itself to someone else.
                if (!PlatformLinked(user, identity.Platform))
                {
                    if (!string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase))
                    {
                        _logger.LogWarning("Refused to link a {Platform} identity to a different account", identity.Platform);
                        return Unauthorized(Messages.UnauthorizedUserError);
                    }
                    LinkPlatform(user, identity);
                    _dBContext.User.Update(user);
                    _dBContext.SaveChanges();
                }
                else if (!PlatformMatches(user, identity))
                {
                    // The account is already linked to a different provider account.
                    _logger.LogWarning("Rejected a {Platform} login: provider id does not match the linked account", identity.Platform);
                    return Unauthorized(Messages.UnauthorizedUserError);
                }
            }

            var sessionToken = Security.NewSessionToken();
            _memoryCache.Set(sessionToken, user, TimeSpan.FromHours(12));

            return Ok(new UserResponseViewModel
            {
                UserGuid = sessionToken,
                userName = user.Name,
                userEmail = user.Email,
                profileUrl = user.PhotoUrl,
            });
        }

        /// <summary>Ends the current session so its token stops working at once.</summary>
        [Route("logout")]
        [HttpPost]
        public IActionResult UserLogout()
        {
            string token = Request.Headers[Constants.UserToken];
            if (!string.IsNullOrEmpty(token)) _memoryCache.Remove(token);
            return Ok();
        }

        private static bool PlatformLinked(User user, string platform)
        {
            switch (platform)
            {
                case "google": return !string.IsNullOrEmpty(user.Google);
                case "github": return !string.IsNullOrEmpty(user.Github);
                case "facebook": return !string.IsNullOrEmpty(user.Facebook);
                default: return false;
            }
        }

        private static bool PlatformMatches(User user, SocialIdentity identity)
        {
            switch (identity.Platform)
            {
                case "google": return user.Google == identity.PlatformId;
                case "github": return user.Github == identity.PlatformId;
                case "facebook": return user.Facebook == identity.PlatformId;
                default: return false;
            }
        }

        private static void LinkPlatform(User user, SocialIdentity identity)
        {
            switch (identity.Platform)
            {
                case "google": user.Google = identity.PlatformId; break;
                case "github": user.Github = identity.PlatformId; break;
                case "facebook": user.Facebook = identity.PlatformId; break;
            }
        }
    }
}
