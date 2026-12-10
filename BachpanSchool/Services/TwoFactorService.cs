using System.Security.Cryptography;
using System.Text;

namespace BachpanSchool.Services.Security
{
    public interface ITwoFactorService
    {
        string GenerateBase32Secret(int byteLength = 20);
        string BuildAuthenticatorUri(string issuer, string accountEmail, string base32Secret);
        bool ValidateCode(string base32Secret, string userCode);
    }

    public class TwoFactorService : ITwoFactorService
    {
        private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

        public string GenerateBase32Secret(int byteLength = 20)
        {
            byte[] randomBytes = RandomNumberGenerator.GetBytes(byteLength);
            return ToBase32(randomBytes);
        }

        public string BuildAuthenticatorUri(string issuer, string accountEmail, string base32Secret)
        {
            string encodedIssuer = Uri.EscapeDataString(issuer);
            string encodedAccount = Uri.EscapeDataString(accountEmail);
            return $"otpauth://totp/{encodedIssuer}:{encodedAccount}?secret={base32Secret}&issuer={encodedIssuer}&digits=6&period=30";
        }

        public bool ValidateCode(string base32Secret, string userCode)
        {
            if (string.IsNullOrWhiteSpace(base32Secret) || string.IsNullOrWhiteSpace(userCode))
                return false;

            string cleanCode = userCode.Trim().Replace(" ", "");
            if (cleanCode.Length != 6 || !cleanCode.All(char.IsDigit))
                return false;

            byte[] secretBytes = FromBase32(base32Secret);
            long currentStep = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30;

            // Allow -1, 0, +1 time steps (30s tolerance for minor device clock drift)
            for (long offset = -1; offset <= 1; offset++)
            {
                string expected = ComputeTotp(secretBytes, currentStep + offset);
                if (CryptographicOperations.FixedTimeEquals(
                    Encoding.ASCII.GetBytes(expected),
                    Encoding.ASCII.GetBytes(cleanCode)))
                {
                    return true;
                }
            }

            return false;
        }

        private static string ComputeTotp(byte[] secret, long timestep)
        {
            byte[] counter = BitConverter.GetBytes(timestep);
            if (BitConverter.IsLittleEndian)
                Array.Reverse(counter);

            using var hmac = new HMACSHA1(secret);
            byte[] hash = hmac.ComputeHash(counter);

            int offset = hash[^1] & 0x0F;
            int binary = ((hash[offset] & 0x7F) << 24)
                       | ((hash[offset + 1] & 0xFF) << 16)
                       | ((hash[offset + 2] & 0xFF) << 8)
                       | (hash[offset + 3] & 0xFF);

            int otp = binary % 1_000_000;
            return otp.ToString("D6");
        }

        private static string ToBase32(byte[] data)
        {
            var sb = new StringBuilder();
            int buffer = 0, bitsLeft = 0;

            foreach (byte b in data)
            {
                buffer = (buffer << 8) | b;
                bitsLeft += 8;
                while (bitsLeft >= 5)
                {
                    sb.Append(Base32Alphabet[(buffer >> (bitsLeft - 5)) & 0x1F]);
                    bitsLeft -= 5;
                }
            }

            if (bitsLeft > 0)
            {
                sb.Append(Base32Alphabet[(buffer << (5 - bitsLeft)) & 0x1F]);
            }

            return sb.ToString();
        }

        private static byte[] FromBase32(string base32)
        {
            string clean = base32.Trim().TrimEnd('=').ToUpperInvariant();
            var bytes = new List<byte>();
            int buffer = 0, bitsLeft = 0;

            foreach (char c in clean)
            {
                int val = Base32Alphabet.IndexOf(c);
                if (val < 0) continue;

                buffer = (buffer << 5) | val;
                bitsLeft += 5;

                if (bitsLeft >= 8)
                {
                    bytes.Add((byte)((buffer >> (bitsLeft - 8)) & 0xFF));
                    bitsLeft -= 8;
                }
            }

            return bytes.ToArray();
        }
    }
}