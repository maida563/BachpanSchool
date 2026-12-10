using BachpanSchool.Areas.Examination.Data;
using BachpanSchool.Areas.Examination.Services;
using BachpanSchool.Data;
using BachpanSchool.Services.Security;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// One PostgreSQL database for the whole school
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

// Shared context: Users, Students, Teachers and Budget modules
builder.Services.AddDbContext<SchoolDbContext>(options =>
    options.UseNpgsql(connectionString));

// Examination module keeps its own context (same database)
builder.Services.AddDbContext<ExamDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.Services.AddHttpClient();

// Examination & AI Evaluation Services
builder.Services.AddScoped<IClassEvaluationService, ClassEvaluationService>();
builder.Services.AddScoped<IExamService, ExamService>();

// WhatsApp notifications (Student module -> Send Notification)
builder.Services.AddScoped<BachpanSchool.Services.WhatsAppSender>();

// School money: Total Budget / Spent / Remaining (Budget module + teacher salaries)
builder.Services.AddScoped<BachpanSchool.Services.SchoolFunds>();

// Security Services (Password Hashing, 2FA TOTP, and CAPTCHA)
builder.Services.AddScoped<IPasswordSecurityService, PasswordSecurityService>();
builder.Services.AddScoped<ITwoFactorService, TwoFactorService>();
builder.Services.AddScoped<ICaptchaService, CaptchaService>();

// Session (required for single-use CAPTCHA tokens & pending 2FA login verification)
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(15);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
});

// Admin login (cookie). Every page requires login except [AllowAnonymous] actions.
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
    });

builder.Services.AddControllersWithViews(options =>
{
    var policy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
    options.Filters.Add(new AuthorizeFilter(policy));
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

// /Students/..., /Teachers/..., /Examination/..., /Budget/...
app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}");

// Login + portal
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Account}/{action=Login}/{id?}");

app.Run();