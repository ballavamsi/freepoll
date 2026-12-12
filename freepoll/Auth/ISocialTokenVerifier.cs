using System.Threading.Tasks;

namespace freepoll.Auth
{
    public interface ISocialTokenVerifier
    {
        /// <summary>
        /// Verifies a credential issued by <paramref name="platform"/> and returns the
        /// identity the provider vouches for, or null if the token is missing,
        /// malformed, expired, or not issued to this application.
        /// </summary>
        Task<SocialIdentity> VerifyAsync(string platform, string token);
    }
}
