
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NEXFIX.Data;
using NEXFIX.Models;
using System.Security.Claims;
using System.Text.Json;
using System.Linq.Expressions;

namespace NEXFIX.Controllers;

[Authorize(Roles = "Admin,Manager,Receptionist")]
public class CustomerController : Controller
{
    private readonly ApplicationDbContext _db;

    public CustomerController(ApplicationDbContext db)
    {
        _db = db;
    }

    // Get the active company belonging to the logged-in user
    private async Task<int?> GetActiveCompanyIdAsync()
    {
        var companyIdValue = User.FindFirstValue("CompanyId");

        if (!int.TryParse(companyIdValue, out int companyId))
        {
            return null;
        }

        var companyExists = await _db.Companies
            .AnyAsync(c =>
                c.CompanyId == companyId &&
                c.IsActive);

        return companyExists ? companyId : null;
    }

    // Customer list with server-side pagination, sorting and filtering
    public async Task<IActionResult> Index(
        string? search,
        int page = 1,
        int? size = null,
        string? sorters = null,
        string? filter = null)
    {
        var companyId = await GetActiveCompanyIdAsync();

        if (companyId == null)
        {
            return Forbid();
        }

        IQueryable<Customer> customers = _db.Customers
            .AsNoTracking()
            .Where(c =>
                c.CompanyId == companyId.Value &&
                c.IsActive);

        // Global search
        if (!string.IsNullOrWhiteSpace(search))
        {
            search = search.Trim();

            customers = customers.Where(c =>
                c.FullName.Contains(search) ||
                c.Phone.Contains(search) ||
                (c.Email != null && c.Email.Contains(search)));
        }

        // Column filters
        customers = ApplyTabulatorFilters(customers, filter);

        // Count before pagination
        var totalRecords = await customers.CountAsync();

        // Apply sorting
        customers = ApplyTabulatorSorting(customers, sorters);

        // Normal page request
        if (!Request.Query.ContainsKey("size"))
        {
            return View();
        }

        // Remote pagination
        var pageSize = Math.Clamp(size ?? 20, 1, 100);
        var currentPage = Math.Max(page, 1);

        var lastPage = Math.Max(
            1,
            (int)Math.Ceiling(totalRecords / (double)pageSize));

        if (currentPage > lastPage)
        {
            currentPage = lastPage;
        }

        var data = await customers
            .Skip((currentPage - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new
            {
                customerId = c.CustomerId,
                fullName = c.FullName,
                phone = c.Phone,
                email = c.Email,
                createdAt = c.CreatedAt
            })
            .ToListAsync();

        return Json(new
        {
            last_page = lastPage,
            data,
            totalRecords
        });
    }

    // Apply Tabulator column filters
    private static IQueryable<Customer> ApplyTabulatorFilters(
        IQueryable<Customer> query,
        string? filterJson)
    {
        if (string.IsNullOrWhiteSpace(filterJson))
        {
            return query;
        }

        try
        {
            using var document = JsonDocument.Parse(filterJson);

            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return query;
            }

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
                {
                    continue;
                }

                switch (field)
                {
                    case "fullName":
                        query = ApplyStringFilter(
                            query, c => c.FullName, value, operation);
                        break;

                    case "phone":
                        query = ApplyStringFilter(
                            query, c => c.Phone, value, operation);
                        break;

                    case "email":
                        query = ApplyStringFilter(
                            query, c => c.Email ?? "", value, operation);
                        break;

                    case "customerId":
                        if (int.TryParse(value, out var customerId))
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
            // Ignore invalid filter JSON
        }

        return query;
    }

    // Apply string filtering at database level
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

    // Server-side sorting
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

                    // Read the field sent by Tabulator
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
                // Use default sorting
            }
        }

        var descending = sortDirection.Equals(
            "desc", StringComparison.OrdinalIgnoreCase);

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

    // Customer registration page
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var companyId = await GetActiveCompanyIdAsync();

        if (companyId == null)
        {
            return Forbid();
        }

        return View();
    }

    // Save new customer
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("FullName,Phone,Email,Address")] Customer customer)
    {
        var companyId = await GetActiveCompanyIdAsync();

        if (companyId == null)
        {
            return Forbid();
        }

        if (!ModelState.IsValid)
        {
            return View(customer);
        }

        customer.CompanyId = companyId.Value;
        customer.CreatedAt = DateTimeOffset.UtcNow;
        customer.IsActive = true;

        _db.Customers.Add(customer);

        await _db.SaveChangesAsync();

        TempData["Success"] = "Customer registered successfully.";

        return RedirectToAction(nameof(Index));
    }

    // Customer details
    public async Task<IActionResult> Details(int id)
    {
        var companyId = await GetActiveCompanyIdAsync();

        if (companyId == null)
        {
            return Forbid();
        }

        var customer = await _db.Customers
            .AsNoTracking()
            .FirstOrDefaultAsync(c =>
                c.CustomerId == id &&
                c.CompanyId == companyId.Value);

        if (customer == null)
        {
            return NotFound();
        }

        return View(customer);
    }

    // Edit customer page
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var companyId = await GetActiveCompanyIdAsync();

        if (companyId == null)
        {
            return Forbid();
        }

        var customer = await _db.Customers
            .FirstOrDefaultAsync(c =>
                c.CustomerId == id &&
                c.CompanyId == companyId.Value &&
                c.IsActive);

        if (customer == null)
        {
            return NotFound();
        }

        return View(customer);
    }

    // Save customer changes
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        [Bind("CustomerId,FullName,Phone,Email,Address")] Customer updatedCustomer)
    {
        var companyId = await GetActiveCompanyIdAsync();

        if (companyId == null)
        {
            return Forbid();
        }

        if (id != updatedCustomer.CustomerId)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            return View(updatedCustomer);
        }

        var customer = await _db.Customers
            .FirstOrDefaultAsync(c =>
                c.CustomerId == id &&
                c.CompanyId == companyId.Value &&
                c.IsActive);

        if (customer == null)
        {
            return NotFound();
        }

        customer.FullName = updatedCustomer.FullName;
        customer.Phone = updatedCustomer.Phone;
        customer.Email = updatedCustomer.Email;
        customer.Address = updatedCustomer.Address;

        await _db.SaveChangesAsync();

        TempData["Success"] = "Customer updated successfully.";

        return RedirectToAction(nameof(Index));
    }

    // Deactivate customer instead of permanently deleting
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Deactivate(int id)
    {
        var companyId = await GetActiveCompanyIdAsync();

        if (companyId == null)
        {
            return Forbid();
        }

        var customer = await _db.Customers
            .FirstOrDefaultAsync(c =>
                c.CustomerId == id &&
                c.CompanyId == companyId.Value &&
                c.IsActive);

        if (customer == null)
        {
            return NotFound();
        }

        customer.IsActive = false;

        await _db.SaveChangesAsync();

        TempData["Success"] = "Customer deactivated successfully.";

        return RedirectToAction(nameof(Index));
    }
}
