using System.Security.Cryptography;
using System.Text;

namespace BachpanSchool.Services.Security
{
    public interface ICaptchaService
    {
        (string Code, byte[] SvgBytes) GenerateCaptchaImage();
        bool ValidateCaptcha(ISession session, string? userInput);
    }

    public class CaptchaService : ICaptchaService
    {
        public const string SessionKey = "LoginCaptchaCode";
        private const string Chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

        public (string Code, byte[] SvgBytes) GenerateCaptchaImage()
        {
            var sbCode = new StringBuilder(5);
            for (int i = 0; i < 5; i++)
            {
                sbCode.Append(Chars[RandomNumberGenerator.GetInt32(Chars.Length)]);
            }
            string code = sbCode.ToString();

            var svg = new StringBuilder();
            svg.Append(@"<svg xmlns=""http://www.w3.org/2000/svg"" width=""165"" height=""46"" viewBox=""0 0 165 46"">");
            svg.Append(@"<rect width=""165"" height=""46"" rx=""8"" fill=""#f1f5f9"" stroke=""#cbd5e1"" stroke-width=""1.5""/>");

            // Anti-OCR interference lines
            string[] lineColors = { "#94a3b8", "#e12529", "#001f3f", "#64748b" };
            for (int i = 0; i < 6; i++)
            {
                int x1 = RandomNumberGenerator.GetInt32(0, 165);
                int y1 = RandomNumberGenerator.GetInt32(0, 46);
                int x2 = RandomNumberGenerator.GetInt32(0, 165);
                int y2 = RandomNumberGenerator.GetInt32(0, 46);
                string color = lineColors[i % lineColors.Length];
                svg.Append($@"<line x1=""{x1}"" y1=""{y1}"" x2=""{x2}"" y2=""{y2}"" stroke=""{color}"" stroke-width=""1.2"" opacity=""0.45""/>");
            }

            // Render rotated characters
            for (int i = 0; i < code.Length; i++)
            {
                int x = 18 + (i * 28);
                int y = RandomNumberGenerator.GetInt32(28, 35);
                int angle = RandomNumberGenerator.GetInt32(-18, 19);
                string fill = (i % 2 == 0) ? "#001f3f" : "#c62828";
                svg.Append($@"<text x=""{x}"" y=""{y}"" font-family=""Consolas, monospace"" font-size=""24"" font-weight=""bold"" fill=""{fill}"" transform=""rotate({angle} {x} {y})"">{code[i]}</text>");
            }

            svg.Append("</svg>");
            return (code, Encoding.UTF8.GetBytes(svg.ToString()));
        }

        public bool ValidateCaptcha(ISession session, string? userInput)
        {
            string? expected = session.GetString(SessionKey);
            session.Remove(SessionKey); // Single-use token: always invalidate after check

            if (string.IsNullOrWhiteSpace(expected) || string.IsNullOrWhiteSpace(userInput))
                return false;

            return string.Equals(expected.Trim(), userInput.Trim(), StringComparison.OrdinalIgnoreCase);
        }
    }
}