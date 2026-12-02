
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NEXFIX.Data;
using NEXFIX.Models;
using NEXFIX.ViewModels;
using System.Text.Json;

namespace NEXFIX.Controllers;

[Authorize(Policy = "SuperAdminOnly")]
public class CompanyController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly PasswordHasher<User> _passwordHasher;

    public CompanyController(ApplicationDbContext db)
    {
        _db = db;
        _passwordHasher = new PasswordHasher<User>();
    }

    // ========================================
    // 1. SHOW COMPANY REGISTRATION PAGE
    // ========================================

    [HttpGet]
    public IActionResult Create()
    {
        return View();
    }

    // ========================================
    // 2. REGISTER COMPANY AND FIRST ADMIN
    // ========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CompanyCreateViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        string normalizedAdminEmail =
            model.AdminEmail.Trim().ToUpperInvariant();

        bool superAdminEmailExists = await _db.Users
            .AnyAsync(u =>
                u.CompanyId == null &&
                u.NormalizedEmail == normalizedAdminEmail);

        if (superAdminEmailExists)
        {
            ModelState.AddModelError(
                nameof(model.AdminEmail),
                "This email is already reserved for a system administrator.");

            return View(model);
        }

        var adminRole = await _db.UserRoles
            .SingleOrDefaultAsync(r => r.RoleName == "Admin");

        if (adminRole == null)
        {
            ModelState.AddModelError(
                string.Empty,
                "Admin role was not found. Check your role seed data.");

            return View(model);
        }

        await using var transaction =
            await _db.Database.BeginTransactionAsync();

        try
        {
            var company = new Company
            {
                CompanyName = model.CompanyName.Trim(),
                Phone = model.Phone?.Trim(),
                Email = model.Email?.Trim(),
                Address = model.Address?.Trim(),
                IsActive = true,
                CreatedAt = DateTimeOffset.UtcNow
            };

            _db.Companies.Add(company);

            await _db.SaveChangesAsync();

            var admin = new User
            {
                CompanyId = company.CompanyId,
                RoleId = adminRole.RoleId,
                FullName = model.AdminFullName.Trim(),
                Email = model.AdminEmail.Trim(),
                NormalizedEmail = normalizedAdminEmail,
                IsActive = true,
                FailedLoginAttempts = 0,
                CreatedAt = DateTimeOffset.UtcNow
            };

            admin.PasswordHash =
                _passwordHasher.HashPassword(
                    admin,
                    model.AdminPassword);

            _db.Users.Add(admin);

            await _db.SaveChangesAsync();

            await transaction.CommitAsync();

            TempData["SuccessMessage"] =
                "Company and first Admin account created successfully!";

            return RedirectToAction(nameof(Index));
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync();

            ModelState.AddModelError(
                string.Empty,
                "Could not register the company. Check the information and try again.");

            return View(model);
        }
        catch
        {
            await transaction.RollbackAsync();

            ModelState.AddModelError(
                string.Empty,
                "An unexpected error occurred during registration.");

            return View(model);
        }
    }

    // ========================================
    // 3. COMPANY DIRECTORY
    // SERVER-SIDE PAGINATION, SEARCH, SORTING
    // ========================================

    [HttpGet]
    public async Task<IActionResult> Index(
        bool data = false,
        string? search = null,
        int page = 1,
        int size = 20,
        string? sorters = null)
    {
        // Summary statistics use the complete company list.
        int totalCompanies = await _db.Companies.CountAsync();

        int activeCompanies = await _db.Companies
            .CountAsync(c => c.IsActive);

        int inactiveCompanies = totalCompanies - activeCompanies;

        ViewBag.TotalCompanies = totalCompanies;
        ViewBag.ActiveCompanies = activeCompanies;
        ViewBag.InactiveCompanies = inactiveCompanies;

        IQueryable<Company> query = _db.Companies
            .AsNoTracking();

        // Global search
        if (!string.IsNullOrWhiteSpace(search))
        {
            string searchTerm = search.Trim();
            string pattern = $"%{searchTerm}%";

            bool statusSearch =
                searchTerm.Equals("active", StringComparison.OrdinalIgnoreCase) ||
                searchTerm.Equals("inactive", StringComparison.OrdinalIgnoreCase);

            query = query.Where(c =>
                EF.Functions.ILike(c.CompanyName, pattern) ||
                (c.Phone != null && EF.Functions.ILike(c.Phone, pattern)) ||
                (c.Email != null && EF.Functions.ILike(c.Email, pattern)) ||
                (c.Address != null && EF.Functions.ILike(c.Address, pattern)) ||
                (statusSearch &&
                    c.IsActive == searchTerm.Equals(
                        "active",
                        StringComparison.OrdinalIgnoreCase))
            );
        }

        // Count filtered records before pagination.
        int totalRecords = await query.CountAsync();

        // Keep page size within a reasonable range.
        size = size switch
        {
            10 => 10,
            20 => 20,
            50 => 50,
            100 => 100,
            _ => 20
        };

        page = Math.Max(1, page);

        int lastPage = Math.Max(
            1,
            (int)Math.Ceiling(totalRecords / (double)size));

        page = Math.Min(page, lastPage);

        // Apply server-side sorting.
        var sortedQuery = ApplyCompanySorting(query, sorters);

        // Fetch only the requested page.
        var rows = await sortedQuery
            .Skip((page - 1) * size)
            .Take(size)
            .Select(c => new
            {
                companyId = c.CompanyId,
                companyName = c.CompanyName,
                phone = c.Phone,
                email = c.Email,
                address = c.Address,
                isActive = c.IsActive,
                createdAt = c.CreatedAt
            })
            .ToListAsync();

        // Tabulator remote pagination response.
        if (data)
        {
            return Json(new
            {
                last_page = lastPage,
                data = rows,
                totalRecords
            });
        }

        // Initial page load: do not load every company.
        return View(Enumerable.Empty<Company>());
    }

    // ========================================
    // 4. SERVER-SIDE COMPANY SORTING
    // ========================================

    private static IOrderedQueryable<Company> ApplyCompanySorting(
        IQueryable<Company> query,
        string? sorters)
    {
        string? field = null;
        string direction = "desc";

        if (!string.IsNullOrWhiteSpace(sorters))
        {
            try
            {
                using JsonDocument document = JsonDocument.Parse(sorters);

                if (document.RootElement.ValueKind == JsonValueKind.Array &&
                    document.RootElement.GetArrayLength() > 0)
                {
                    JsonElement firstSorter =
                        document.RootElement[0];

                    if (firstSorter.TryGetProperty("field", out var fieldElement))
                    {
                        field = fieldElement.GetString();
                    }

                    if (firstSorter.TryGetProperty("dir", out var directionElement))
                    {
                        direction = directionElement.GetString() ?? "desc";
                    }
                }
            }
            catch (JsonException)
            {
                // Invalid sorting input falls back to default sorting.
            }
        }

        bool ascending =
            direction.Equals("asc", StringComparison.OrdinalIgnoreCase);

        return field switch
        {
            "companyId" => ascending
                ? query.OrderBy(c => c.CompanyId)
                : query.OrderByDescending(c => c.CompanyId),

            "companyName" => ascending
                ? query.OrderBy(c => c.CompanyName).ThenBy(c => c.CompanyId)
                : query.OrderByDescending(c => c.CompanyName).ThenBy(c => c.CompanyId),

            "phone" => ascending
                ? query.OrderBy(c => c.Phone).ThenBy(c => c.CompanyId)
                : query.OrderByDescending(c => c.Phone).ThenBy(c => c.CompanyId),

            "email" => ascending
                ? query.OrderBy(c => c.Email).ThenBy(c => c.CompanyId)
                : query.OrderByDescending(c => c.Email).ThenBy(c => c.CompanyId),

            "address" => ascending
                ? query.OrderBy(c => c.Address).ThenBy(c => c.CompanyId)
                : query.OrderByDescending(c => c.Address).ThenBy(c => c.CompanyId),

            "isActive" => ascending
                ? query.OrderBy(c => c.IsActive).ThenBy(c => c.CompanyId)
                : query.OrderByDescending(c => c.IsActive).ThenBy(c => c.CompanyId),

            "createdAt" => ascending
                ? query.OrderBy(c => c.CreatedAt).ThenBy(c => c.CompanyId)
                : query.OrderByDescending(c => c.CreatedAt).ThenBy(c => c.CompanyId),

            _ => query
                .OrderByDescending(c => c.CreatedAt)
                .ThenByDescending(c => c.CompanyId)
        };
    }

    // ========================================
    // 5. ACTIVATE / DEACTIVATE COMPANY
    // ========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStatus(int id)
    {
        var company = await _db.Companies
            .FirstOrDefaultAsync(c => c.CompanyId == id);

        if (company == null)
        {
            TempData["ErrorMessage"] =
                "Company could not be found.";

            return RedirectToAction(nameof(Index));
        }

        try
        {
            company.IsActive = !company.IsActive;

            await _db.SaveChangesAsync();

            TempData["SuccessMessage"] = company.IsActive
                ? $"{company.CompanyName} has been activated successfully."
                : $"{company.CompanyName} has been deactivated successfully.";
        }
        catch (DbUpdateException)
        {
            TempData["ErrorMessage"] =
                "Could not update the company status. Please try again.";
        }

        return RedirectToAction(nameof(Index));
    }
}
