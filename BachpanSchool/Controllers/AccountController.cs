using System.Security.Claims;
using BachpanSchool.Data;
using BachpanSchool.Models;
using BachpanSchool.Services.Security;
using BachpanSchool.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BachpanSchool.Controllers
{
    public class AccountController : Controller
    {
        private readonly SchoolDbContext _context;
        private readonly IPasswordSecurityService _passwordService;
        private readonly ITwoFactorService _twoFactorService;
        private readonly ICaptchaService _captchaService;

        public AccountController(
            SchoolDbContext context,
            IPasswordSecurityService passwordService,
            ITwoFactorService twoFactorService,
            ICaptchaService captchaService)
        {
            _context = context;
            _passwordService = passwordService;
            _twoFactorService = twoFactorService;
            _captchaService = captchaService;
        }

        // GET: /Account/CaptchaImage
        [AllowAnonymous]
        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public IActionResult CaptchaImage()
        {
            var (code, svgBytes) = _captchaService.GenerateCaptchaImage();
            HttpContext.Session.SetString(CaptchaService.SessionKey, code);
            return base.File(svgBytes, "image/svg+xml");
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity != null && User.Identity.IsAuthenticated)
            {
                return RedirectToAction(nameof(PortalOptions));
            }
            ViewData["ReturnUrl"] = returnUrl;
            return View();
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;

            // 1. Validate single-use CAPTCHA first
            if (!_captchaService.ValidateCaptcha(HttpContext.Session, model.CaptchaCode))
            {
                ModelState.AddModelError(string.Empty, "Invalid CAPTCHA code. Please try again.");
                return View(model);
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            string normalizedUsername = model.Username.Trim();

            var user = await _context.Users
                .Include(u => u.Role)
                .FirstOrDefaultAsync(u => u.Username.ToLower() == normalizedUsername.ToLower() && u.IsActive);

            if (user != null)
            {
                // 2. Check brute-force lockout
                if (user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTime.UtcNow)
                {
                    var remaining = Math.Ceiling((user.LockoutEnd.Value - DateTime.UtcNow).TotalMinutes);
                    ModelState.AddModelError(string.Empty, $"Account temporarily locked. Try again in {remaining} minute(s).");
                    return View(model);
                }

                // 3. Verify hashed password (and auto-upgrade legacy plaintext passwords on login)
                var (isValid, needsRehash) = _passwordService.VerifyPassword(user.PasswordHash, model.Password);
                if (!isValid)
                {
                    user.FailedLoginAttempts++;
                    if (user.FailedLoginAttempts >= 5)
                    {
                        user.LockoutEnd = DateTime.UtcNow.AddMinutes(10);
                        user.FailedLoginAttempts = 0;
                    }
                    await _context.SaveChangesAsync();

                    ModelState.AddModelError(string.Empty, "Invalid username or password.");
                    return View(model);
                }

                user.FailedLoginAttempts = 0;
                user.LockoutEnd = null;
                if (needsRehash)
                {
                    user.PasswordHash = _passwordService.HashPassword(model.Password);
                }
                await _context.SaveChangesAsync();

                // 4. If 2FA is enabled, hold pending login in Session and redirect to 2FA verification
                if (user.TwoFactorEnabled && !string.IsNullOrWhiteSpace(user.TwoFactorSecret))
                {
                    HttpContext.Session.SetInt32("Pending2FAUserId", user.UserId);
                    HttpContext.Session.SetString("Pending2FARememberMe", model.RememberMe ? "1" : "0");
                    if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                    {
                        HttpContext.Session.SetString("Pending2FAReturnUrl", returnUrl);
                    }
                    return RedirectToAction(nameof(VerifyTwoFactor));
                }

                await IssueAuthCookie(user.UserId, user.Username, user.Username, user.Role?.RoleName ?? "ADMIN", model.RememberMe);
                return RedirectAfterLogin(returnUrl);
            }

            // Fallback demo credentials from the original module
            if (normalizedUsername == "admin@bcp2620" && model.Password == "bc26admin")
            {
                await IssueAuthCookie(0, "admin@bcp2620", "System Admin", "ADMIN", model.RememberMe);
                return RedirectAfterLogin(returnUrl);
            }

            // Unified message when either username OR password is wrong
            ModelState.AddModelError(string.Empty, "Invalid username or password.");
            return View(model);
        }

        // GET: /Account/VerifyTwoFactor
        [HttpGet]
        [AllowAnonymous]
        public IActionResult VerifyTwoFactor()
        {
            if (!HttpContext.Session.GetInt32("Pending2FAUserId").HasValue)
            {
                return RedirectToAction(nameof(Login));
            }
            return View();
        }

        // POST: /Account/VerifyTwoFactor
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> VerifyTwoFactor(string code)
        {
            int? pendingUserId = HttpContext.Session.GetInt32("Pending2FAUserId");
            if (!pendingUserId.HasValue)
            {
                return RedirectToAction(nameof(Login));
            }

            var user = await _context.Users
                .Include(u => u.Role)
                .FirstOrDefaultAsync(u => u.UserId == pendingUserId.Value && u.IsActive);

            if (user == null || string.IsNullOrWhiteSpace(user.TwoFactorSecret))
            {
                ClearPending2FaSession();
                return RedirectToAction(nameof(Login));
            }

            if (!_twoFactorService.ValidateCode(user.TwoFactorSecret, code))
            {
                ViewBag.Error = "Invalid or expired 6-digit authenticator code.";
                return View();
            }

            bool rememberMe = HttpContext.Session.GetString("Pending2FARememberMe") == "1";
            string? returnUrl = HttpContext.Session.GetString("Pending2FAReturnUrl");
            ClearPending2FaSession();

            await IssueAuthCookie(user.UserId, user.Username, user.Username, user.Role?.RoleName ?? "ADMIN", rememberMe);
            return RedirectAfterLogin(returnUrl);
        }

        // GET: /Account/SecuritySettings
        [HttpGet]
        public async Task<IActionResult> SecuritySettings()
        {
            var user = await GetCurrentDbUserAsync();
            if (user == null)
            {
                TempData["ErrorMessage"] = "2FA and password changes require a database-backed user account.";
                return RedirectToAction(nameof(PortalOptions));
            }

            string setupSecret = user.TwoFactorEnabled && !string.IsNullOrWhiteSpace(user.TwoFactorSecret)
                ? user.TwoFactorSecret
                : _twoFactorService.GenerateBase32Secret();

            HttpContext.Session.SetString("Setup2FASecret", setupSecret);

            ViewBag.TwoFactorEnabled = user.TwoFactorEnabled;
            ViewBag.SetupSecret = setupSecret;
            ViewBag.QrUri = _twoFactorService.BuildAuthenticatorUri("Bachpan School", user.Username, setupSecret);
            return View();
        }

        // POST: /Account/EnableTwoFactor
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EnableTwoFactor(string verificationCode)
        {
            var user = await GetCurrentDbUserAsync();
            string? secret = HttpContext.Session.GetString("Setup2FASecret");

            if (user == null || string.IsNullOrWhiteSpace(secret))
            {
                return RedirectToAction(nameof(SecuritySettings));
            }

            if (!_twoFactorService.ValidateCode(secret, verificationCode))
            {
                TempData["ErrorMessage"] = "The 6-digit code did not match. Scan the QR code again and enter the current code.";
                return RedirectToAction(nameof(SecuritySettings));
            }

            user.TwoFactorSecret = secret;
            user.TwoFactorEnabled = true;
            await _context.SaveChangesAsync();
            HttpContext.Session.Remove("Setup2FASecret");

            TempData["SuccessMessage"] = "Two-Factor Authentication is now enabled on your account.";
            return RedirectToAction(nameof(SecuritySettings));
        }

        // POST: /Account/DisableTwoFactor
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DisableTwoFactor()
        {
            var user = await GetCurrentDbUserAsync();
            if (user != null)
            {
                user.TwoFactorEnabled = false;
                user.TwoFactorSecret = null;
                await _context.SaveChangesAsync();
            }

            TempData["SuccessMessage"] = "Two-Factor Authentication has been disabled.";
            return RedirectToAction(nameof(SecuritySettings));
        }

        // POST: /Account/ChangePassword
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(string currentPassword, string newPassword, string confirmPassword)
        {
            var user = await GetCurrentDbUserAsync();
            if (user == null)
            {
                return RedirectToAction(nameof(Login));
            }

            var (isValid, _) = _passwordService.VerifyPassword(user.PasswordHash, currentPassword);
            if (!isValid)
            {
                TempData["ErrorMessage"] = "Current password is incorrect.";
                return RedirectToAction(nameof(SecuritySettings));
            }

            if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 8 || newPassword != confirmPassword)
            {
                TempData["ErrorMessage"] = "New password must be at least 8 characters and match confirmation.";
                return RedirectToAction(nameof(SecuritySettings));
            }

            user.PasswordHash = _passwordService.HashPassword(newPassword);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Password updated and securely hashed.";
            return RedirectToAction(nameof(SecuritySettings));
        }

        // Shown when a logged-in user who is not an ADMIN tries to add, edit or delete
        [HttpGet]
        [AllowAnonymous]
        public IActionResult AccessDenied()
        {
            return View();
        }

        [HttpGet]
        public IActionResult PortalOptions()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            HttpContext.Session.Clear();
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction(nameof(Login));
        }

        private async Task<User?> GetCurrentDbUserAsync()
        {
            string? username = User.Identity?.Name;
            if (string.IsNullOrWhiteSpace(username))
                return null;

            return await _context.Users
                .FirstOrDefaultAsync(u => u.Username.ToLower() == username.ToLower() && u.IsActive);
        }

        private void ClearPending2FaSession()
        {
            HttpContext.Session.Remove("Pending2FAUserId");
            HttpContext.Session.Remove("Pending2FARememberMe");
            HttpContext.Session.Remove("Pending2FAReturnUrl");
        }

        private IActionResult RedirectAfterLogin(string? returnUrl)
        {
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return LocalRedirect(returnUrl);
            }
            return RedirectToAction(nameof(PortalOptions));
        }

        private async Task IssueAuthCookie(int userId, string username, string displayName, string role, bool rememberMe)
        {
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim(ClaimTypes.Name, username),
                new Claim("DisplayName", displayName),
                new Claim(ClaimTypes.Role, role)
            };

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var props = new AuthenticationProperties
            {
                IsPersistent = rememberMe,
                ExpiresUtc = rememberMe ? DateTimeOffset.UtcNow.AddDays(7) : DateTimeOffset.UtcNow.AddHours(8)
            };

            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity), props);
        }
    }
}