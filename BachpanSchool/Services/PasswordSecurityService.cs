using Microsoft.AspNetCore.Identity;

namespace BachpanSchool.Services.Security
{
    public interface IPasswordSecurityService
    {
        string HashPassword(string plainPassword);
        (bool IsValid, bool NeedsRehash) VerifyPassword(string storedPassword, string providedPassword);
    }

    public class PasswordSecurityService : IPasswordSecurityService
    {
        private readonly PasswordHasher<object> _hasher = new();

        public string HashPassword(string plainPassword)
        {
            return _hasher.HashPassword(null!, plainPassword);
        }

        public (bool IsValid, bool NeedsRehash) VerifyPassword(string storedPassword, string providedPassword)
        {
            if (string.IsNullOrEmpty(storedPassword) || string.IsNullOrEmpty(providedPassword))
                return (false, false);

            // ASP.NET Identity PBKDF2 hashes always start with "AQAAAA"
            if (storedPassword.StartsWith("AQAAAA", StringComparison.Ordinal))
            {
                var result = _hasher.VerifyHashedPassword(null!, storedPassword, providedPassword);
                return result switch
                {
                    PasswordVerificationResult.Success => (true, false),
                    PasswordVerificationResult.SuccessRehashNeeded => (true, true),
                    _ => (false, false)
                };
            }

            // Legacy plaintext fallback: verify once and flag for immediate automatic hashing
            if (storedPassword == providedPassword)
            {
                return (true, true);
            }

            return (false, false);
        }
    }
}