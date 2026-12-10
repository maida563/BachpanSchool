using System.Collections.Concurrent;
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
        private const int MaxFailedAttempts = 5;
        private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(10);

        // In-memory brute-force lockout tracker (since the users table does not store lockout columns)
        private static readonly ConcurrentDictionary<string, (int FailedAttempts, DateTime? LockoutEnd)> _lockoutTracker =
            new(StringComparer.OrdinalIgnoreCase);

        private readonly SchoolDbContext _context;
        private readonly IPasswordSecurityService _passwordService;
        private readonly ICaptchaService _captchaService;

        public AccountController(
            SchoolDbContext context,
            IPasswordSecurityService passwordService,
            ICaptchaService captchaService)
        {
            _context = context;
            _passwordService = passwordService;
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

            // 2. Check brute-force lockout
            if (_lockoutTracker.TryGetValue(normalizedUsername, out var lockInfo) &&
                lockInfo.LockoutEnd.HasValue &&
                lockInfo.LockoutEnd.Value > DateTime.UtcNow)
            {
                var remaining = Math.Ceiling((lockInfo.LockoutEnd.Value - DateTime.UtcNow).TotalMinutes);
                ModelState.AddModelError(string.Empty, $"Account temporarily locked. Try again in {remaining} minute(s).");
                return View(model);
            }

            var user = await _context.Users
                .Include(u => u.Role)
                .FirstOrDefaultAsync(u => u.Username.ToLower() == normalizedUsername.ToLower() && u.IsActive);

            if (user != null)
            {
                // 3. Verify hashed password (and auto-upgrade legacy plaintext passwords on login)
                var (isValid, needsRehash) = _passwordService.VerifyPassword(user.PasswordHash, model.Password);
                if (!isValid)
                {
                    RecordFailedAttempt(normalizedUsername);
                    ModelState.AddModelError(string.Empty, "Invalid username or password.");
                    return View(model);
                }

                _lockoutTracker.TryRemove(normalizedUsername, out _);

                if (needsRehash)
                {
                    user.PasswordHash = _passwordService.HashPassword(model.Password);
                    await _context.SaveChangesAsync();
                }

                await IssueAuthCookie(user.UserId, user.Username, user.Username, user.Role?.RoleName ?? "ADMIN", model.RememberMe);
                return RedirectAfterLogin(returnUrl);
            }

            // Fallback demo credentials from the original module
            if (normalizedUsername == "admin@bcp2620" && model.Password == "bc26admin")
            {
                _lockoutTracker.TryRemove(normalizedUsername, out _);
                await IssueAuthCookie(0, "admin@bcp2620", "System Admin", "ADMIN", model.RememberMe);
                return RedirectAfterLogin(returnUrl);
            }

            RecordFailedAttempt(normalizedUsername);
            ModelState.AddModelError(string.Empty, "Invalid username or password.");
            return View(model);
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
                return RedirectToAction(nameof(PortalOptions));
            }

            if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 8 || newPassword != confirmPassword)
            {
                TempData["ErrorMessage"] = "New password must be at least 8 characters and match confirmation.";
                return RedirectToAction(nameof(PortalOptions));
            }

            user.PasswordHash = _passwordService.HashPassword(newPassword);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Password updated and securely hashed.";
            return RedirectToAction(nameof(PortalOptions));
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

        private static void RecordFailedAttempt(string username)
        {
            _lockoutTracker.AddOrUpdate(
                username,
                _ => (1, null),
                (_, current) =>
                {
                    int attempts = current.FailedAttempts + 1;
                    if (attempts >= MaxFailedAttempts)
                    {
                        return (0, DateTime.UtcNow.Add(LockoutDuration));
                    }
                    return (attempts, null);
                });
        }

        private async Task<User?> GetCurrentDbUserAsync()
        {
            string? username = User.Identity?.Name;
            if (string.IsNullOrWhiteSpace(username))
                return null;

            return await _context.Users
                .FirstOrDefaultAsync(u => u.Username.ToLower() == username.ToLower() && u.IsActive);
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

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity),
                props);
        }
    }
}