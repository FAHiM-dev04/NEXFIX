
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NEXFIX.Data;
using NEXFIX.Models;
using NEXFIX.Services;
using System.Globalization;
using System.Linq.Expressions;
using System.Security.Claims;
using System.Text.Json;

namespace NEXFIX.Controllers;

[Authorize(Roles = "Admin,Manager")]
public class CustomerExportController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly ExportService _exportService;

    public CustomerExportController(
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
    public async Task<IActionResult> Pdf(
        string? search,
        string? filter,
        string? sorters)
    {
        var report = await GetCustomerReportAsync(
            search, filter, sorters);

        if (report == null)
            return Forbid();

        var (companyName, customers) = report.Value;

        var headers = new List<string>
        {
            "Customer ID",
            "Full Name",
            "Phone",
            "Email",
            "Address",
            "Registration Date"
        };

        var rows = customers.Select(c =>
            (IReadOnlyList<string>)new[]
            {
                c.CustomerId.ToString(),
                c.FullName ?? "",
                c.Phone ?? "",
                c.Email ?? "",
                c.Address ?? "",
                c.CreatedAt.ToString(
                    "yyyy-MM-dd HH:mm",
                    CultureInfo.InvariantCulture)
            })
            .ToList();

        byte[] pdf = _exportService.GeneratePdf(
            "Customer Report",
            companyName,
            headers,
            rows);

        return File(
            pdf,
            "application/pdf",
            $"NEXFIX_Customer_Report_{DateTime.UtcNow:yyyyMMdd_HHmmss}.pdf");
    }

    // =====================================================
    // EXCEL EXPORT
    // =====================================================

    [HttpGet]
    public async Task<IActionResult> Excel(
        string? search,
        string? filter,
        string? sorters)
    {
        var report = await GetCustomerReportAsync(
            search, filter, sorters);

        if (report == null)
            return Forbid();

        var (companyName, customers) = report.Value;

        var headers = new List<string>
        {
            "Customer ID",
            "Full Name",
            "Phone",
            "Email",
            "Address",
            "Registration Date"
        };

        var rows = customers.Select(c =>
            (IReadOnlyList<string>)new[]
            {
                c.CustomerId.ToString(),
                c.FullName ?? "",
                c.Phone ?? "",
                c.Email ?? "",
                c.Address ?? "",
                c.CreatedAt.ToString(
                    "yyyy-MM-dd HH:mm",
                    CultureInfo.InvariantCulture)
            })
            .ToList();

        byte[] excel = _exportService.GenerateExcel(
            "Customer Report",
            "Customers",
            companyName,
            headers,
            rows);

        return File(
            excel,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"NEXFIX_Customer_Report_{DateTime.UtcNow:yyyyMMdd_HHmmss}.xlsx");
    }

    // =====================================================
    // BUILD CUSTOMER REPORT
    // =====================================================

    private async Task<(
        string CompanyName,
        List<CustomerExportRow> Customers
    )?> GetCustomerReportAsync(
        string? search,
        string? filter,
        string? sorters)
    {
        // Verify logged-in user ID.
        if (!int.TryParse(
                User.FindFirstValue(ClaimTypes.NameIdentifier),
                out int currentUserId))
        {
            return null;
        }

        // Verify company ID.
        if (!int.TryParse(
                User.FindFirstValue("CompanyId"),
                out int companyId))
        {
            return null;
        }

        // Verify that the logged-in account is active
        // and belongs to this company.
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

        // Only active customers belonging to this company.
        IQueryable<Customer> query = _db.Customers
            .AsNoTracking()
            .Where(c =>
                c.CompanyId == companyId &&
                c.IsActive);

        // =================================================
        // GLOBAL SEARCH
        // Same fields and behavior as CustomerController.
        // =================================================

        if (!string.IsNullOrWhiteSpace(search))
        {
            string term = search.Trim();

            query = query.Where(c =>
                c.FullName.Contains(term) ||
                c.Phone.Contains(term) ||
                (c.Email != null && c.Email.Contains(term)));
        }

        // =================================================
        // TABULATOR COLUMN FILTERS
        // =================================================

        query = ApplyTabulatorFilters(query, filter);

        // =================================================
        // SORTING
        // =================================================

        query = ApplyTabulatorSorting(query, sorters);

        // =================================================
        // EXPORT ALL MATCHING RECORDS
        // No pagination.
        // =================================================

        var customers = await query
            .Select(c => new CustomerExportRow
            {
                CustomerId = c.CustomerId,
                FullName = c.FullName,
                Phone = c.Phone,
                Email = c.Email,
                Address = c.Address,
                CreatedAt = c.CreatedAt
            })
            .ToListAsync();

        return (company.CompanyName, customers);
    }

    // =====================================================
    // TABULATOR FILTERING
    // =====================================================

    private static IQueryable<Customer> ApplyTabulatorFilters(
        IQueryable<Customer> query,
        string? filterJson)
    {
        if (string.IsNullOrWhiteSpace(filterJson))
            return query;

        try
        {
            using var document = JsonDocument.Parse(filterJson);

            if (document.RootElement.ValueKind != JsonValueKind.Array)
                return query;

            foreach (var item in document.RootElement.EnumerateArray())
            {
                if (!item.TryGetProperty("field", out var fieldElement) ||
                    !item.TryGetProperty("value", out var valueElement))
                {
                    continue;
                }

                var field = fieldElement.GetString();
                var value = valueElement.ToString().Trim();

                var operation = "like";

                if (item.TryGetProperty("type", out var typeElement))
                {
                    operation = typeElement.GetString() ?? "like";
                }

                if (string.IsNullOrWhiteSpace(value))
                    continue;

                switch (field)
                {
                    case "fullName":
                        query = ApplyStringFilter(
                            query,
                            c => c.FullName,
                            value,
                            operation);
                        break;

                    case "phone":
                        query = ApplyStringFilter(
                            query,
                            c => c.Phone,
                            value,
                            operation);
                        break;

                    case "email":
                        query = ApplyStringFilter(
                            query,
                            c => c.Email ?? "",
                            value,
                            operation);
                        break;

                    case "customerId":
                        if (int.TryParse(value, out int customerId))
                        {
                            query = operation == "!="
                                ? query.Where(c => c.CustomerId != customerId)
                                : query.Where(c => c.CustomerId == customerId);
                        }
                        break;
                }
            }
        }
        catch (JsonException)
        {
            // Ignore invalid filter JSON.
        }

        return query;
    }

    // =====================================================
    // STRING FILTER HELPER
    // =====================================================

    private static IQueryable<Customer> ApplyStringFilter(
        IQueryable<Customer> query,
        Expression<Func<Customer, string>> selector,
        string value,
        string operation)
    {
        var parameter = selector.Parameters[0];
        var property = selector.Body;

        var valueExpression = Expression.Constant(value);

        Expression comparison;

        switch (operation.ToLowerInvariant())
        {
            case "=":
            case "equals":
                comparison = Expression.Equal(
                    property, valueExpression);
                break;

            case "!=":
                comparison = Expression.NotEqual(
                    property, valueExpression);
                break;

            case "starts":
            case "startswith":
                comparison = Expression.Call(
                    property,
                    typeof(string).GetMethod(
                        nameof(string.StartsWith),
                        new[] { typeof(string) })!,
                    valueExpression);
                break;

            case "ends":
            case "endswith":
                comparison = Expression.Call(
                    property,
                    typeof(string).GetMethod(
                        nameof(string.EndsWith),
                        new[] { typeof(string) })!,
                    valueExpression);
                break;

            default:
                comparison = Expression.Call(
                    property,
                    typeof(string).GetMethod(
                        nameof(string.Contains),
                        new[] { typeof(string) })!,
                    valueExpression);
                break;
        }

        var predicate =
            Expression.Lambda<Func<Customer, bool>>(
                comparison, parameter);

        return query.Where(predicate);
    }

    // =====================================================
    // TABULATOR SORTING
    // =====================================================

    private static IQueryable<Customer> ApplyTabulatorSorting(
        IQueryable<Customer> query,
        string? sortersJson)
    {
        string? sortField = null;
        string sortDirection = "asc";

        if (!string.IsNullOrWhiteSpace(sortersJson))
        {
            try
            {
                using var document = JsonDocument.Parse(sortersJson);

                if (document.RootElement.ValueKind == JsonValueKind.Array &&
                    document.RootElement.GetArrayLength() > 0)
                {
                    var firstSorter = document.RootElement[0];

                    if (firstSorter.TryGetProperty("field", out var field))
                    {
                        sortField = field.GetString();
                    }
                    else if (firstSorter.TryGetProperty("column", out var column))
                    {
                        sortField = column.GetString();
                    }

                    if (firstSorter.TryGetProperty("dir", out var direction))
                    {
                        sortDirection = direction.GetString() ?? "asc";
                    }
                }
            }
            catch (JsonException)
            {
                // Use default sorting.
            }
        }

        bool descending = sortDirection.Equals(
            "desc",
            StringComparison.OrdinalIgnoreCase);

        return sortField switch
        {
            "customerId" => descending
                ? query.OrderByDescending(c => c.CustomerId)
                    .ThenByDescending(c => c.CreatedAt)
                : query.OrderBy(c => c.CustomerId)
                    .ThenByDescending(c => c.CreatedAt),

            "fullName" => descending
                ? query.OrderByDescending(c => c.FullName)
                    .ThenByDescending(c => c.CreatedAt)
                    .ThenByDescending(c => c.CustomerId)
                : query.OrderBy(c => c.FullName)
                    .ThenByDescending(c => c.CreatedAt)
                    .ThenByDescending(c => c.CustomerId),

            "phone" => descending
                ? query.OrderByDescending(c => c.Phone)
                    .ThenByDescending(c => c.CreatedAt)
                    .ThenByDescending(c => c.CustomerId)
                : query.OrderBy(c => c.Phone)
                    .ThenByDescending(c => c.CreatedAt)
                    .ThenByDescending(c => c.CustomerId),

            "email" => descending
                ? query.OrderByDescending(c => c.Email)
                    .ThenByDescending(c => c.CreatedAt)
                    .ThenByDescending(c => c.CustomerId)
                : query.OrderBy(c => c.Email)
                    .ThenByDescending(c => c.CreatedAt)
                    .ThenByDescending(c => c.CustomerId),

            "createdAt" => descending
                ? query.OrderByDescending(c => c.CreatedAt)
                    .ThenByDescending(c => c.CustomerId)
                : query.OrderBy(c => c.CreatedAt)
                    .ThenByDescending(c => c.CustomerId),

            _ => query
                .OrderByDescending(c => c.CreatedAt)
                .ThenByDescending(c => c.CustomerId)
        };
    }

    // =====================================================
    // EXPORT ROW MODEL
    // =====================================================

    private sealed class CustomerExportRow
    {
        public int CustomerId { get; set; }

        public string? FullName { get; set; }

        public string? Phone { get; set; }

        public string? Email { get; set; }

        public string? Address { get; set; }

        public DateTimeOffset CreatedAt { get; set; }
    }
}
