
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using NEXFIX.Data;
using NEXFIX.Models;
using NEXFIX.ViewModels;
using System.Globalization;
using System.Security.Claims;
using System.Text.Json;

namespace NEXFIX.Controllers;

[Authorize(Roles = "Admin")]
public class AdminController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly PasswordHasher<User> _passwordHasher;

    private static readonly string[] AllowedEmployeeRoles =
    {
        "Manager",
        "Technician",
        "Receptionist"
    };

    public AdminController(ApplicationDbContext db)
    {
        _db = db;
        _passwordHasher = new PasswordHasher<User>();
    }

    private bool TryGetCompanyId(out int companyId)
    {
        return int.TryParse(
            User.FindFirstValue("CompanyId"),
            out companyId);
    }

    private async Task<bool> IsCompanyActive(int companyId)
    {
        return await _db.Companies.AnyAsync(c =>
            c.CompanyId == companyId && c.IsActive);
    }

    // =====================================================
    // ADMIN DASHBOARD
    // =====================================================

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        if (!TryGetCompanyId(out int companyId))
            return Forbid();

        var company = await _db.Companies
            .FirstOrDefaultAsync(c => c.CompanyId == companyId);

        if (company == null || !company.IsActive)
            return Forbid();

        ViewBag.CompanyName = company.CompanyName;

        ViewBag.TotalEmployees = await _db.Users
            .CountAsync(u =>
                u.CompanyId == companyId &&
                AllowedEmployeeRoles.Contains(u.Role.RoleName));

        ViewBag.ActiveEmployees = await _db.Users
            .CountAsync(u =>
                u.CompanyId == companyId &&
                u.IsActive &&
                AllowedEmployeeRoles.Contains(u.Role.RoleName));

        ViewBag.InactiveEmployees = await _db.Users
            .CountAsync(u =>
                u.CompanyId == companyId &&
                !u.IsActive &&
                AllowedEmployeeRoles.Contains(u.Role.RoleName));

        ViewBag.TotalCustomers = await _db.Customers
            .CountAsync(c => c.CompanyId == companyId);

        var companyJobs = _db.RepairJobs
            .Where(j => j.CompanyId == companyId);

        ViewBag.TotalRepairJobs = await companyJobs.CountAsync();

        ViewBag.PendingRepairs = await companyJobs
            .CountAsync(j => j.Status == "Pending");

        ViewBag.InProgressRepairs = await companyJobs
            .CountAsync(j => j.Status == "InProgress");

        ViewBag.WaitingForPartsRepairs = await companyJobs
            .CountAsync(j => j.Status == "WaitingForParts");

        ViewBag.CompletedRepairs = await companyJobs
            .CountAsync(j => j.Status == "Completed");

        ViewBag.DeliveredRepairs = await companyJobs
            .CountAsync(j => j.Status == "Delivered");

        var companyPayments = _db.Payments
            .Where(p => p.CompanyId == companyId);

        decimal totalRevenue = await companyPayments
            .Select(p => (decimal?)p.Amount)
            .SumAsync() ?? 0m;

        ViewBag.TotalRevenue = totalRevenue;

        ViewBag.CashRevenue = await companyPayments
            .Where(p => p.PaymentMethod == "Cash")
            .Select(p => (decimal?)p.Amount)
            .SumAsync() ?? 0m;

        ViewBag.BkashRevenue = await companyPayments
            .Where(p => p.PaymentMethod == "bKash")
            .Select(p => (decimal?)p.Amount)
            .SumAsync() ?? 0m;

        ViewBag.NagadRevenue = await companyPayments
            .Where(p => p.PaymentMethod == "Nagad")
            .Select(p => (decimal?)p.Amount)
            .SumAsync() ?? 0m;

        ViewBag.BankRevenue = await companyPayments
            .Where(p => p.PaymentMethod == "Bank Transfer")
            .Select(p => (decimal?)p.Amount)
            .SumAsync() ?? 0m;

        ViewBag.CardRevenue = await companyPayments
            .Where(p => p.PaymentMethod == "Card")
            .Select(p => (decimal?)p.Amount)
            .SumAsync() ?? 0m;

        decimal totalExpenses = await _db.Expenses
            .Where(e => e.CompanyId == companyId)
            .Select(e => (decimal?)e.Amount)
            .SumAsync() ?? 0m;

        ViewBag.TotalExpenses = totalExpenses;
        ViewBag.NetProfit = totalRevenue - totalExpenses;

        DateTime currentMonth = DateTime.SpecifyKind(
            new DateTime(
                DateTime.UtcNow.Year,
                DateTime.UtcNow.Month,
                1),
            DateTimeKind.Utc);

        DateTime chartStartDate = currentMonth.AddMonths(-11);
        DateTime chartEndDate = currentMonth.AddMonths(1);

        DateTimeOffset chartStartDateOffset =
            new DateTimeOffset(chartStartDate, TimeSpan.Zero);

        DateTimeOffset chartEndDateOffset =
            new DateTimeOffset(chartEndDate, TimeSpan.Zero);

        var chartPayments = await _db.Payments
            .Where(p =>
                p.CompanyId == companyId &&
                p.PaidAt >= chartStartDateOffset &&
                p.PaidAt < chartEndDateOffset)
            .Select(p => new
            {
                p.Amount,
                p.PaidAt,
                p.PaymentMethod
            })
            .ToListAsync();

        var chartExpenses = await _db.Expenses
            .Where(e =>
                e.CompanyId == companyId &&
                e.ExpenseDate >= chartStartDate &&
                e.ExpenseDate < chartEndDate)
            .Select(e => new
            {
                e.Amount,
                e.ExpenseDate
            })
            .ToListAsync();

        var monthDates = Enumerable.Range(0, 12)
            .Select(i => chartStartDate.AddMonths(i))
            .ToList();

        var monthLabels = monthDates
            .Select(d => d.ToString(
                "MMM yyyy",
                CultureInfo.InvariantCulture))
            .ToArray();

        var monthlyRevenue = monthDates
            .Select(month => chartPayments
                .Where(p =>
                    p.PaidAt.Year == month.Year &&
                    p.PaidAt.Month == month.Month)
                .Sum(p => p.Amount))
            .ToArray();

        var monthlyExpenses = monthDates
            .Select(month => chartExpenses
                .Where(e =>
                    e.ExpenseDate.Year == month.Year &&
                    e.ExpenseDate.Month == month.Month)
                .Sum(e => e.Amount))
            .ToArray();

        ViewBag.MonthlyFinancialChart = JsonSerializer.Serialize(new
        {
            labels = monthLabels,
            revenue = monthlyRevenue,
            expenses = monthlyExpenses
        });

        var paymentMethods = chartPayments
            .GroupBy(p => p.PaymentMethod)
            .Select(g => new
            {
                Method = g.Key,
                Total = g.Sum(p => p.Amount)
            })
            .OrderByDescending(g => g.Total)
            .ToList();

        ViewBag.PaymentMethodChart = JsonSerializer.Serialize(new
        {
            labels = paymentMethods
                .Select(p => p.Method)
                .ToArray(),

            amounts = paymentMethods
                .Select(p => p.Total)
                .ToArray()
        });

        ViewBag.RepairStatusChart = JsonSerializer.Serialize(new
        {
            labels = new[]
            {
                "Pending",
                "In Progress",
                "Waiting for Parts",
                "Completed",
                "Delivered"
            },

            counts = new[]
            {
                (int)ViewBag.PendingRepairs,
                (int)ViewBag.InProgressRepairs,
                (int)ViewBag.WaitingForPartsRepairs,
                (int)ViewBag.CompletedRepairs,
                (int)ViewBag.DeliveredRepairs
            }
        });

        ViewBag.RecentJobs = await _db.RepairJobs
            .Where(j => j.CompanyId == companyId)
            .Include(j => j.Customer)
            .Include(j => j.Device)
            .OrderByDescending(j => j.ReceivedAt)
            .Take(5)
            .ToListAsync();

        ViewBag.RecentPayments = await _db.Payments
            .Where(p => p.CompanyId == companyId)
            .Include(p => p.RepairJob)
                .ThenInclude(j => j!.Customer)
            .Include(p => p.ReceivedByUser)
            .OrderByDescending(p => p.PaidAt)
            .Take(5)
            .ToListAsync();

        return View();
    }

    // =====================================================
    // CREATE EMPLOYEE
    // =====================================================

    [HttpGet]
    public async Task<IActionResult> CreateEmployee()
    {
        if (!TryGetCompanyId(out int companyId))
            return Forbid();

        if (!await IsCompanyActive(companyId))
            return Forbid();

        await LoadEmployeeRoles();

        return View(new EmployeeCreateViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateEmployee(
        EmployeeCreateViewModel model)
    {
        if (!TryGetCompanyId(out int companyId))
            return Forbid();

        if (!await IsCompanyActive(companyId))
            return Forbid();

        if (!ModelState.IsValid)
        {
            await LoadEmployeeRoles();
            return View(model);
        }

        string email = model.Email.Trim();
        string normalizedEmail = email.ToUpperInvariant();

        bool emailExists = await _db.Users.AnyAsync(u =>
            u.CompanyId == companyId &&
            u.NormalizedEmail == normalizedEmail);

        if (emailExists)
        {
            ModelState.AddModelError(
                nameof(model.Email),
                "This email is already registered in your company.");

            await LoadEmployeeRoles();
            return View(model);
        }

        var selectedRole = await _db.UserRoles
            .FirstOrDefaultAsync(r =>
                r.RoleId == model.RoleId &&
                AllowedEmployeeRoles.Contains(r.RoleName));

        if (selectedRole == null)
        {
            ModelState.AddModelError(
                nameof(model.RoleId),
                "Please select a valid employee role.");

            await LoadEmployeeRoles();
            return View(model);
        }

        var employee = new User
        {
            CompanyId = companyId,
            RoleId = selectedRole.RoleId,
            FullName = model.FullName.Trim(),
            Email = email,
            NormalizedEmail = normalizedEmail,
            IsActive = true,
            FailedLoginAttempts = 0,
            CreatedAt = DateTime.UtcNow
        };

        employee.PasswordHash = _passwordHasher.HashPassword(
            employee,
            model.Password);

        _db.Users.Add(employee);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            ModelState.AddModelError(
                nameof(model.Email),
                "The employee could not be created. Check whether this email is already registered.");

            await LoadEmployeeRoles();
            return View(model);
        }

        TempData["Success"] =
            $"{employee.FullName} was successfully added as {selectedRole.RoleName}.";

        return RedirectToAction(nameof(Employees));
    }

    // =====================================================
    // EMPLOYEE LIST - TABULATOR SERVER-SIDE
    // =====================================================

    [HttpGet]
    public async Task<IActionResult> Employees(
        bool data = false,
        string? search = null,
        int page = 1,
        int size = 20,
        string? sorters = null)
    {
        if (!TryGetCompanyId(out int companyId))
            return Forbid();

        if (!await IsCompanyActive(companyId))
            return Forbid();

        // Base query: current company and allowed employee roles only.

        var employeesQuery = _db.Users
            .AsNoTracking()
            .Where(u =>
                u.CompanyId == companyId &&
                AllowedEmployeeRoles.Contains(u.Role!.RoleName));

        // =================================================
        // GLOBAL SEARCH
        // =================================================

        if (!string.IsNullOrWhiteSpace(search))
        {
            string term = search.Trim();
            string pattern = $"%{term}%";

            employeesQuery = employeesQuery.Where(u =>
                EF.Functions.ILike(u.FullName, pattern) ||
                EF.Functions.ILike(u.Email, pattern) ||
                EF.Functions.ILike(u.Role!.RoleName, pattern));

            if (term.Equals("active", StringComparison.OrdinalIgnoreCase))
            {
                employeesQuery = employeesQuery.Where(u => u.IsActive);
            }
            else if (term.Equals("inactive", StringComparison.OrdinalIgnoreCase))
            {
                employeesQuery = employeesQuery.Where(u => !u.IsActive);
            }
        }

        // =================================================
        // TOTAL RECORDS
        // =================================================

        int totalRecords = await employeesQuery.CountAsync();

        // =================================================
        // SERVER-SIDE SORTING
        // =================================================

        var sortedQuery = ApplyEmployeeSorting(
            employeesQuery,
            sorters);

        // =================================================
        // SERVER-SIDE PAGINATION
        // =================================================

        size = Math.Clamp(size, 1, 100);
        int lastPage = Math.Max(
            1,
            (int)Math.Ceiling(totalRecords / (double)size));

        page = Math.Clamp(page, 1, lastPage);

        var employeeData = await sortedQuery
            .Skip((page - 1) * size)
            .Take(size)
            .Select(u => new
            {
                userId = u.UserId,
                fullName = u.FullName,
                email = u.Email,
                roleName = u.Role!.RoleName,
                isActive = u.IsActive,
                createdAt = u.CreatedAt
            })
            .ToListAsync();

        // =================================================
        // TABULATOR AJAX RESPONSE
        // =================================================

        if (data)
        {
            return Json(new
            {
                last_page = lastPage,
                data = employeeData,
                totalRecords
            });
        }

        // =================================================
        // EMPLOYEE STATISTICS
        // =================================================

        // Statistics are calculated for ALL employees,
        // not only the current page or search results.

        var allEmployeesQuery = _db.Users
            .AsNoTracking()
            .Where(u =>
                u.CompanyId == companyId &&
                AllowedEmployeeRoles.Contains(u.Role!.RoleName));

        ViewBag.TotalEmployees = await allEmployeesQuery.CountAsync();

        ViewBag.ActiveEmployees = await allEmployeesQuery
            .CountAsync(u => u.IsActive);

        ViewBag.InactiveEmployees = await allEmployeesQuery
            .CountAsync(u => !u.IsActive);

        return View(Enumerable.Empty<User>());
    }

    // =====================================================
    // EMPLOYEE SORTING
    // =====================================================

    private static IOrderedQueryable<User> ApplyEmployeeSorting(
        IQueryable<User> query,
        string? sorters)
    {
        string field = "fullName";
        string direction = "asc";

        if (!string.IsNullOrWhiteSpace(sorters))
        {
            try
            {
                using JsonDocument document =
                    JsonDocument.Parse(sorters);

                if (document.RootElement.ValueKind == JsonValueKind.Array &&
                    document.RootElement.GetArrayLength() > 0)
                {
                    JsonElement firstSorter =
                        document.RootElement[0];

                    if (firstSorter.TryGetProperty(
                        "field", out JsonElement fieldElement))
                    {
                        field = fieldElement.GetString() ?? "fullName";
                    }

                    if (firstSorter.TryGetProperty(
                        "dir", out JsonElement directionElement))
                    {
                        direction = directionElement.GetString() ?? "asc";
                    }
                }
            }
            catch (JsonException)
            {
                // Invalid sorting input falls back to default sorting.
            }
        }

        bool descending =
            direction.Equals("desc", StringComparison.OrdinalIgnoreCase);

        return field switch
        {
            "userId" => descending
                ? query.OrderByDescending(u => u.UserId)
                : query.OrderBy(u => u.UserId),

            "fullName" => descending
                ? query.OrderByDescending(u => u.FullName).ThenBy(u => u.UserId)
                : query.OrderBy(u => u.FullName).ThenBy(u => u.UserId),

            "email" => descending
                ? query.OrderByDescending(u => u.Email).ThenBy(u => u.UserId)
                : query.OrderBy(u => u.Email).ThenBy(u => u.UserId),

            "roleName" => descending
                ? query.OrderByDescending(u => u.Role!.RoleName).ThenBy(u => u.UserId)
                : query.OrderBy(u => u.Role!.RoleName).ThenBy(u => u.UserId),

            "isActive" => descending
                ? query.OrderByDescending(u => u.IsActive).ThenBy(u => u.UserId)
                : query.OrderBy(u => u.IsActive).ThenBy(u => u.UserId),

            "createdAt" => descending
                ? query.OrderByDescending(u => u.CreatedAt).ThenBy(u => u.UserId)
                : query.OrderBy(u => u.CreatedAt).ThenBy(u => u.UserId),

            _ => query
                .OrderBy(u => u.FullName)
                .ThenBy(u => u.UserId)
        };
    }

    // =====================================================
    // EDIT EMPLOYEE
    // =====================================================

    [HttpGet]
    public async Task<IActionResult> EditEmployee(int id)
    {
        if (!TryGetCompanyId(out int companyId))
            return Forbid();

        if (!await IsCompanyActive(companyId))
            return Forbid();

        var employee = await _db.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u =>
                u.UserId == id &&
                u.CompanyId == companyId &&
                AllowedEmployeeRoles.Contains(u.Role!.RoleName));

        if (employee == null)
            return NotFound();

        var model = new EmployeeEditViewModel
        {
            UserId = employee.UserId,
            FullName = employee.FullName,
            Email = employee.Email,
            RoleId = employee.RoleId
        };

        await LoadEmployeeRoles(model.RoleId);

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditEmployee(
        EmployeeEditViewModel model)
    {
        if (!TryGetCompanyId(out int companyId))
            return Forbid();

        if (!await IsCompanyActive(companyId))
            return Forbid();

        var employee = await _db.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u =>
                u.UserId == model.UserId &&
                u.CompanyId == companyId &&
                AllowedEmployeeRoles.Contains(u.Role!.RoleName));

        if (employee == null)
            return NotFound();

        if (!ModelState.IsValid)
        {
            await LoadEmployeeRoles(model.RoleId);
            return View(model);
        }

        string email = model.Email.Trim();
        string normalizedEmail = email.ToUpperInvariant();

        bool emailExists = await _db.Users.AnyAsync(u =>
            u.CompanyId == companyId &&
            u.UserId != model.UserId &&
            u.NormalizedEmail == normalizedEmail);

        if (emailExists)
        {
            ModelState.AddModelError(
                nameof(model.Email),
                "This email is already registered in your company.");

            await LoadEmployeeRoles(model.RoleId);
            return View(model);
        }

        var selectedRole = await _db.UserRoles
            .FirstOrDefaultAsync(r =>
                r.RoleId == model.RoleId &&
                AllowedEmployeeRoles.Contains(r.RoleName));

        if (selectedRole == null)
        {
            ModelState.AddModelError(
                nameof(model.RoleId),
                "Please select a valid employee role.");

            await LoadEmployeeRoles(model.RoleId);
            return View(model);
        }

        employee.FullName = model.FullName.Trim();
        employee.Email = email;
        employee.NormalizedEmail = normalizedEmail;
        employee.RoleId = selectedRole.RoleId;

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            ModelState.AddModelError(
                nameof(model.Email),
                "Unable to update employee. Check whether the email is already registered.");

            await LoadEmployeeRoles(model.RoleId);
            return View(model);
        }

        TempData["Success"] =
            $"{employee.FullName}'s information was updated successfully.";

        return RedirectToAction(nameof(Employees));
    }

    // =====================================================
    // ACTIVATE / DEACTIVATE EMPLOYEE
    // =====================================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleEmployeeStatus(int id)
    {
        if (!TryGetCompanyId(out int companyId))
            return Forbid();

        if (!await IsCompanyActive(companyId))
            return Forbid();

        var employee = await _db.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u =>
                u.UserId == id &&
                u.CompanyId == companyId &&
                AllowedEmployeeRoles.Contains(u.Role!.RoleName));

        if (employee == null)
            return NotFound();

        employee.IsActive = !employee.IsActive;

        await _db.SaveChangesAsync();

        TempData["Success"] = employee.IsActive
            ? $"{employee.FullName} has been activated successfully."
            : $"{employee.FullName} has been deactivated successfully.";

        return RedirectToAction(nameof(Employees));
    }

    // =====================================================
    // LOAD ALLOWED EMPLOYEE ROLES
    // =====================================================

    private async Task LoadEmployeeRoles(int? selectedRoleId = null)
    {
        var roles = await _db.UserRoles
            .Where(r => AllowedEmployeeRoles.Contains(r.RoleName))
            .OrderBy(r => r.RoleId)
            .ToListAsync();

        ViewBag.EmployeeRoles = new SelectList(
            roles,
            "RoleId",
            "RoleName",
            selectedRoleId);
    }
}
