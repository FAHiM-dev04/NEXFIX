
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NEXFIX.Data;
using NEXFIX.Models;
using NEXFIX.ViewModels;
using System.Security.Claims;

namespace NEXFIX.Controllers;

public class AccountController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly PasswordHasher<User> _passwordHasher;

    public AccountController(ApplicationDbContext db)
    {
        _db = db;
        _passwordHasher = new PasswordHasher<User>();
    }

    // LOGIN PAGE
    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToDashboard();
        }

        ViewBag.ReturnUrl = returnUrl;
        return View();
    }

    // LOGIN PROCESS
    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(
        LoginViewModel model,
        string? returnUrl = null)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.ReturnUrl = returnUrl;
            return View(model);
        }

        string normalizedEmail =
            model.Email.Trim().ToUpperInvariant();

        var user = await _db.Users
            .Include(u => u.Role)
            .Include(u => u.Company)
            .FirstOrDefaultAsync(u =>
                u.NormalizedEmail == normalizedEmail);

        if (user == null)
        {
            ModelState.AddModelError(
                "",
                "Invalid email or password.");

            return View(model);
        }

        // CHECK ACCOUNT LOCKOUT
        if (user.LockoutEnd.HasValue &&
            user.LockoutEnd.Value > DateTime.UtcNow)
        {
            ModelState.AddModelError(
                "",
                "Your account is temporarily locked. Please try again later.");

            return View(model);
        }

        // CHECK USER AND COMPANY STATUS
        if (!user.IsActive ||
            (user.CompanyId.HasValue &&
             (user.Company == null || !user.Company.IsActive)))
        {
            ModelState.AddModelError(
                "",
                "Your account is inactive. Please contact the administrator.");

            return View(model);
        }

        // VERIFY PASSWORD
        var passwordResult =
            _passwordHasher.VerifyHashedPassword(
                user,
                user.PasswordHash,
                model.Password);

        if (passwordResult == PasswordVerificationResult.Failed)
        {
            user.FailedLoginAttempts++;

            if (user.FailedLoginAttempts >= 5)
            {
                user.LockoutEnd =
                    DateTime.UtcNow.AddMinutes(15);

                user.FailedLoginAttempts = 0;
            }

            await _db.SaveChangesAsync();

            ModelState.AddModelError(
                "",
                "Invalid email or password.");

            return View(model);
        }

        // RESET FAILED LOGIN ATTEMPTS
        user.FailedLoginAttempts = 0;
        user.LockoutEnd = null;
        user.LastLoginAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        // BUILD AUTHENTICATION CLAIMS
        var claims = new List<Claim>
        {
            new Claim(
                ClaimTypes.NameIdentifier,
                user.UserId.ToString()),

            new Claim(
                ClaimTypes.Name,
                user.FullName),

            new Claim(
                ClaimTypes.Email,
                user.Email),

            new Claim(
                ClaimTypes.Role,
                user.Role.RoleName)
        };

        if (user.CompanyId.HasValue)
        {
            claims.Add(
                new Claim(
                    "CompanyId",
                    user.CompanyId.Value.ToString()));
        }

        var identity = new ClaimsIdentity(
            claims,
            CookieAuthenticationDefaults.AuthenticationScheme);

        var principal = new ClaimsPrincipal(identity);

        var authProperties = new AuthenticationProperties
        {
            IsPersistent = model.RememberMe
        };

        // CREATE LOGIN COOKIE
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            authProperties);

        // HONOR VALID LOCAL RETURN URL
        if (!string.IsNullOrEmpty(returnUrl) &&
            Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        // REDIRECT BASED ON USER ROLE
        return RedirectToDashboard(user.Role.RoleName);
    }

    // ROLE-BASED DASHBOARD REDIRECTION
    private IActionResult RedirectToDashboard(
        string? roleName = null)
    {
        roleName ??=
            User.FindFirstValue(ClaimTypes.Role);

        return roleName switch
        {
            "SuperAdmin" =>
                RedirectToAction("Index", "SuperAdmin"),

            "Admin" =>
                RedirectToAction("Index", "Admin"),

            "Manager" =>
                RedirectToAction("Index", "Manager"),

            "Technician" =>
                RedirectToAction("Index", "Technician"),

            "Receptionist" =>
                RedirectToAction("Index", "Receptionist"),

            _ =>
                RedirectToAction("AccessDenied", "Account")
        };
    }

    // LOGOUT
    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(
            CookieAuthenticationDefaults.AuthenticationScheme);

        return RedirectToAction(
            "Login",
            "Account");
    }

    // ACCESS DENIED PAGE
    [AllowAnonymous]
    [HttpGet]
    public IActionResult AccessDenied()
    {
        return View();
    }
}
