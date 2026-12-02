
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NEXFIX.Data;
using NEXFIX.Services;
using System.Globalization;
using System.Security.Claims;

namespace NEXFIX.Controllers;

[Authorize(Roles = "Admin,Manager")]
public class EmployeeExportController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly ExportService _exportService;

    private static readonly string[] AllowedEmployeeRoles =
    {
        "Manager",
        "Technician",
        "Receptionist"
    };

    public EmployeeExportController(
        ApplicationDbContext db,
        ExportService exportService)
    {
        _db = db;
        _exportService = exportService;
    }

    // =====================================================
    // PDF EXPORT
    // =====================================================

    [HttpGet]
    public async Task<IActionResult> Pdf(string? search)
    {
        var report = await GetEmployeeReportAsync(search);

        if (report == null)
            return Forbid();

        var (companyName, employees) = report.Value;

        var headers = new List<string>
        {
            "Employee ID",
            "Full Name",
            "Email",
            "Role",
            "Status",
            "Created At"
        };

        var rows = employees.Select(u =>
            (IReadOnlyList<string>)new[]
            {
                u.UserId.ToString(),
                u.FullName ?? "",
                u.Email ?? "",
                u.RoleName,
                u.IsActive ? "Active" : "Inactive",
                u.CreatedAt.ToString(
                    "yyyy-MM-dd HH:mm",
                    CultureInfo.InvariantCulture)
            })
            .ToList();

        byte[] pdf = _exportService.GeneratePdf(
            "Employee Report",
            companyName,
            headers,
            rows);

        return File(
            pdf,
            "application/pdf",
            $"NEXFIX_Employee_Report_{DateTime.UtcNow:yyyyMMdd_HHmmss}.pdf");
    }

    // =====================================================
    // EXCEL EXPORT
    // =====================================================

    [HttpGet]
    public async Task<IActionResult> Excel(string? search)
    {
        var report = await GetEmployeeReportAsync(search);

        if (report == null)
            return Forbid();

        var (companyName, employees) = report.Value;

        var headers = new List<string>
        {
            "Employee ID",
            "Full Name",
            "Email",
            "Role",
            "Status",
            "Created At"
        };

        var rows = employees.Select(u =>
            (IReadOnlyList<string>)new[]
            {
                u.UserId.ToString(),
                u.FullName ?? "",
                u.Email ?? "",
                u.RoleName,
                u.IsActive ? "Active" : "Inactive",
                u.CreatedAt.ToString(
                    "yyyy-MM-dd HH:mm",
                    CultureInfo.InvariantCulture)
            })
            .ToList();

        byte[] excel = _exportService.GenerateExcel(
            "Employee Report",
            "Employees",
            companyName,
            headers,
            rows);

        return File(
            excel,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"NEXFIX_Employee_Report_{DateTime.UtcNow:yyyyMMdd_HHmmss}.xlsx");
    }

    // =====================================================
    // BUILD COMPANY-SCOPED EMPLOYEE REPORT
    // =====================================================

    private async Task<(
        string CompanyName,
        List<EmployeeExportRow> Employees
    )?> GetEmployeeReportAsync(string? search)
    {
        // Verify authenticated user ID.
        if (!int.TryParse(
                User.FindFirstValue(ClaimTypes.NameIdentifier),
                out int currentUserId))
        {
            return null;
        }

        // Verify company claim.
        if (!int.TryParse(
                User.FindFirstValue("CompanyId"),
                out int companyId))
        {
            return null;
        }

        // Verify active Admin or Manager account.
        bool validUser = await _db.Users.AnyAsync(u =>
            u.UserId == currentUserId &&
            u.CompanyId == companyId &&
            u.IsActive &&
            u.Role != null &&
            (u.Role.RoleName == "Admin" ||
             u.Role.RoleName == "Manager"));

        if (!validUser)
            return null;

        // Verify active company.
        var company = await _db.Companies
            .AsNoTracking()
            .FirstOrDefaultAsync(c =>
                c.CompanyId == companyId &&
                c.IsActive);

        if (company == null)
            return null;

        // Company-scoped employee query.
        var query = _db.Users
            .AsNoTracking()
            .Where(u =>
                u.CompanyId == companyId &&
                u.Role != null &&
                AllowedEmployeeRoles.Contains(u.Role.RoleName));

        // Same search behavior as AdminController.
        if (!string.IsNullOrWhiteSpace(search))
        {
            string term = search.Trim();
            string pattern = $"%{term}%";

            query = query.Where(u =>
                EF.Functions.ILike(u.FullName ?? "", pattern) ||
                EF.Functions.ILike(u.Email ?? "", pattern) ||
                (u.Role != null &&
                 EF.Functions.ILike(u.Role.RoleName, pattern)));

            if (term.Equals(
                "active",
                StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(u => u.IsActive);
            }
            else if (term.Equals(
                "inactive",
                StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(u => !u.IsActive);
            }
        }

        // Export all matching employees without pagination.
        var employees = await query
            .OrderBy(u => u.FullName)
            .ThenBy(u => u.UserId)
            .Select(u => new EmployeeExportRow
            {
                UserId = u.UserId,
                FullName = u.FullName,
                Email = u.Email,
                RoleName = u.Role != null
                    ? u.Role.RoleName
                    : "",
                IsActive = u.IsActive,
                CreatedAt = u.CreatedAt
            })
            .ToListAsync();

        return (company.CompanyName, employees);
    }

    // =====================================================
    // EXPORT ROW
    // =====================================================

    private sealed class EmployeeExportRow
    {
        public int UserId { get; set; }

        public string? FullName { get; set; }

        public string? Email { get; set; }

        public string RoleName { get; set; } = "";

        public bool IsActive { get; set; }

        // User.CreatedAt is DateTimeOffset.
        public DateTimeOffset CreatedAt { get; set; }
    }
}
