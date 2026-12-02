
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NEXFIX.Data;
using NEXFIX.Models;
using NEXFIX.Services;
using System.Globalization;

namespace NEXFIX.Controllers;

[Authorize(Policy = "SuperAdminOnly")]
public class CompanyExportController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly ExportService _exportService;

    public CompanyExportController(
        ApplicationDbContext db,
        ExportService exportService)
    {
        _db = db;
        _exportService = exportService;
    }

    // ========================================
    // PDF EXPORT
    // ========================================

    [HttpGet]
    public async Task<IActionResult> Pdf(string? search = null)
    {
        var companies = await GetCompaniesAsync(search);

        var headers = new List<string>
        {
            "Company ID",
            "Company Name",
            "Phone",
            "Email",
            "Address",
            "Status",
            "Created At"
        };

        var rows = companies.Select(c =>
            (IReadOnlyList<string>)new List<string>
            {
                c.CompanyId.ToString(),
                c.CompanyName ?? "",
                c.Phone ?? "",
                c.Email ?? "",
                c.Address ?? "",
                c.IsActive ? "Active" : "Inactive",
                c.CreatedAt.ToString(
                    "dd MMM yyyy",
                    CultureInfo.InvariantCulture)
            }).ToList();

        byte[] file = _exportService.GeneratePdf(
            "Registered Companies",
            "NEXFIX System",
            headers,
            rows);

        return File(
            file,
            "application/pdf",
            $"NEXFIX_Registered_Companies_{DateTime.UtcNow:yyyyMMdd_HHmmss}.pdf");
    }

    // ========================================
    // EXCEL EXPORT
    // ========================================

    [HttpGet]
    public async Task<IActionResult> Excel(string? search = null)
    {
        var companies = await GetCompaniesAsync(search);

        var headers = new List<string>
        {
            "Company ID",
            "Company Name",
            "Phone",
            "Email",
            "Address",
            "Status",
            "Created At"
        };

        var rows = companies.Select(c =>
            (IReadOnlyList<string>)new List<string>
            {
                c.CompanyId.ToString(),
                c.CompanyName ?? "",
                c.Phone ?? "",
                c.Email ?? "",
                c.Address ?? "",
                c.IsActive ? "Active" : "Inactive",
                c.CreatedAt.ToString(
                    "dd MMM yyyy",
                    CultureInfo.InvariantCulture)
            }).ToList();

        byte[] file = _exportService.GenerateExcel(
            "Registered Companies",
            "Companies",
            "NEXFIX System",
            headers,
            rows);

        return File(
            file,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"NEXFIX_Registered_Companies_{DateTime.UtcNow:yyyyMMdd_HHmmss}.xlsx");
    }

    // ========================================
    // SHARED COMPANY QUERY
    // SAME SEARCH AS COMPANY INDEX
    // NO PAGINATION
    // ========================================

    private async Task<List<Company>> GetCompaniesAsync(
        string? search)
    {
        IQueryable<Company> query = _db.Companies
            .AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            string searchTerm = search.Trim();
            string pattern = $"%{searchTerm}%";

            bool statusSearch =
                searchTerm.Equals(
                    "active",
                    StringComparison.OrdinalIgnoreCase) ||
                searchTerm.Equals(
                    "inactive",
                    StringComparison.OrdinalIgnoreCase);

            query = query.Where(c =>
                EF.Functions.ILike(c.CompanyName, pattern) ||
                (c.Phone != null &&
                    EF.Functions.ILike(c.Phone, pattern)) ||
                (c.Email != null &&
                    EF.Functions.ILike(c.Email, pattern)) ||
                (c.Address != null &&
                    EF.Functions.ILike(c.Address, pattern)) ||
                (statusSearch &&
                    c.IsActive == searchTerm.Equals(
                        "active",
                        StringComparison.OrdinalIgnoreCase))
            );
        }

        return await query
            .OrderByDescending(c => c.CreatedAt)
            .ThenByDescending(c => c.CompanyId)
            .ToListAsync();
    }
}
