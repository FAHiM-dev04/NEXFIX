
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NEXFIX.Data;
using NEXFIX.Models;
using NEXFIX.Services;
using System.Security.Claims;

var builder = WebApplication.CreateBuilder(args);

// ========================================
// 0. CONFIGURE QUESTPDF
// ========================================

QuestPDF.Settings.License =
    QuestPDF.Infrastructure.LicenseType.Community;

// ========================================
// 1. CONNECT TO POSTGRESQL
// ========================================

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection")));

// ========================================
// 2. REGISTER MVC SERVICES
// ========================================

builder.Services.AddControllersWithViews();
builder.Services.AddMemoryCache();

// ========================================
// 2.1 REGISTER APPLICATION SERVICES
// ========================================

builder.Services.AddScoped<ExportService>();
builder.Services.AddScoped<IInventoryService, InventoryService>();
builder.Services.Configure<SslCommerzOptions>(
    builder.Configuration.GetSection("SSLCommerz"));
builder.Services.AddHttpClient<ISslCommerzService, SslCommerzService>();

// ========================================
// 3. CONFIGURE COOKIE AUTHENTICATION
// ========================================

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = ".NEXFIX.Authentication";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;

        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";

        options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
        options.SlidingExpiration = true;

        // Validate the logged-in account against PostgreSQL.
        options.Events.OnValidatePrincipal = async context =>
        {
            var db = context.HttpContext.RequestServices
                .GetRequiredService<ApplicationDbContext>();

            var userIdValue = context.Principal?
                .FindFirstValue(ClaimTypes.NameIdentifier);

            var cookieRole = context.Principal?
                .FindFirstValue(ClaimTypes.Role);

            var cookieCompanyId = context.Principal?
                .FindFirstValue("CompanyId");

            bool rejectSession = false;

            if (!int.TryParse(userIdValue, out int userId) ||
                string.IsNullOrWhiteSpace(cookieRole))
            {
                rejectSession = true;
            }
            else
            {
                var user = await db.Users
                    .Include(u => u.Role)
                    .Include(u => u.Company)
                    .SingleOrDefaultAsync(u => u.UserId == userId);

                if (user == null ||
                    !user.IsActive ||
                    user.Role == null ||
                    user.Role.RoleName != cookieRole)
                {
                    rejectSession = true;
                }
                else if (user.CompanyId.HasValue)
                {
                    // Company users must have a matching company claim.
                    if (!int.TryParse(cookieCompanyId, out int companyId) ||
                        companyId != user.CompanyId.Value ||
                        user.Company == null ||
                        !user.Company.IsActive)
                    {
                        rejectSession = true;
                    }
                }
                else
                {
                    // Only SuperAdmin can have no company.
                    if (cookieCompanyId != null ||
                        user.Role.RoleName != "SuperAdmin")
                    {
                        rejectSession = true;
                    }
                }
            }

            if (rejectSession)
            {
                context.RejectPrincipal();

                await context.HttpContext.SignOutAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme);
            }
        };
    });

// ========================================
// 4. CONFIGURE AUTHORIZATION
// ========================================

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("SuperAdminOnly", policy =>
        policy.RequireRole("SuperAdmin"));

    options.AddPolicy("AdminOrSuperAdmin", policy =>
        policy.RequireRole("Admin", "SuperAdmin"));
});

// ========================================
// 5. BUILD APPLICATION
// ========================================

var app = builder.Build();

// ========================================
// 6. INITIALIZE FIRST SUPERADMIN ACCOUNT
// ========================================

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider
        .GetRequiredService<ApplicationDbContext>();

    await db.Database.MigrateAsync();

    var configuration = scope.ServiceProvider
        .GetRequiredService<IConfiguration>();

    var superAdminRole = await db.UserRoles
        .SingleOrDefaultAsync(r => r.RoleName == "SuperAdmin");

    if (superAdminRole == null)
    {
        throw new Exception(
            "SuperAdmin role not found. Run Update-Database first.");
    }

    bool superAdminExists = await db.Users.AnyAsync(u =>
        u.RoleId == superAdminRole.RoleId &&
        u.CompanyId == null);

    if (!superAdminExists)
    {
        string fullName =
            configuration["BootstrapAdmin:FullName"] ?? "";

        string email =
            configuration["BootstrapAdmin:Email"] ?? "";

        string password =
            configuration["BootstrapAdmin:Password"] ?? "";

        if (string.IsNullOrWhiteSpace(fullName) ||
            string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(password))
        {
            throw new Exception(
                "SuperAdmin configuration is missing. Check User Secrets.");
        }

        email = email.Trim();

        if (password.Length < 12)
        {
            throw new Exception(
                "SuperAdmin password must contain at least 12 characters.");
        }

        string normalizedEmail = email.ToUpperInvariant();

        bool emailExists = await db.Users.AnyAsync(u =>
            u.NormalizedEmail == normalizedEmail);

        if (emailExists)
        {
            throw new Exception(
                "This email already belongs to another user account.");
        }

        var superAdmin = new User
        {
            FullName = fullName.Trim(),
            Email = email,
            NormalizedEmail = normalizedEmail,
            CompanyId = null,
            RoleId = superAdminRole.RoleId,
            IsActive = true,
            FailedLoginAttempts = 0,
            CreatedAt = DateTimeOffset.UtcNow
        };

        var passwordHasher = new PasswordHasher<User>();

        superAdmin.PasswordHash =
            passwordHasher.HashPassword(superAdmin, password);

        db.Users.Add(superAdmin);

        await db.SaveChangesAsync();

        Console.WriteLine(
            "NEXFIX SuperAdmin created successfully.");
    }
    else
    {
        Console.WriteLine(
            "NEXFIX SuperAdmin already exists.");
    }
}

// ========================================
// 7. DATABASE CONNECTION TEST
// ========================================

if (app.Environment.IsDevelopment())
{
    app.MapGet("/db-check", async (ApplicationDbContext db) =>
    {
        bool connected = await db.Database.CanConnectAsync();

        return connected
            ? Results.Ok("NEXFIX successfully connected to PostgreSQL!")
            : Results.Problem("Could not connect to PostgreSQL.");
    });
}

// ========================================
// 8. CONFIGURE HTTP REQUEST PIPELINE
// ========================================

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRouting();

app.UseAuthentication();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

// ========================================
// 9. RUN APPLICATION
// ========================================

app.Run();
