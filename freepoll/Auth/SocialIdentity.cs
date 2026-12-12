namespace freepoll.Auth
{
    /// <summary>
    /// An identity that has been confirmed with the upstream provider.
    /// Only ever produced by <see cref="ISocialTokenVerifier"/>; never built
    /// from values supplied by the caller.
    /// </summary>
    public class SocialIdentity
    {
        /// <summary>Provider name, lowercased: google, github or facebook.</summary>
        public string Platform { get; set; }

        /// <summary>The provider's own immutable id for this account ("sub", node id, etc).</summary>
        public string PlatformId { get; set; }

        /// <summary>Email as reported by the provider, lowercased. May be null.</summary>
        public string Email { get; set; }

        /// <summary>Whether the provider states the email is verified.</summary>
        public bool EmailVerified { get; set; }

        public string Name { get; set; }

        public string PhotoUrl { get; set; }
    }
}
