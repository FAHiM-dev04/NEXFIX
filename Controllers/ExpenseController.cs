
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NEXFIX.Data;
using NEXFIX.Models;
using NEXFIX.ViewModels;
using System.Security.Claims;
using System.Text.Json;

namespace NEXFIX.Controllers
{
    [Authorize(Roles = "Admin")]
    public class ExpenseController : Controller
    {
        private readonly ApplicationDbContext _context;

        private static readonly string[] AllowedCategories =
        {
            "Rent",
            "Utilities",
            "Parts & Supplies",
            "Salaries",
            "Maintenance",
            "Transport",
            "Marketing",
            "Other"
        };

        private static readonly string[] AllowedPaymentMethods =
        {
            "Cash",
            "bKash",
            "Nagad",
            "Bank Transfer",
            "Card"
        };

        public ExpenseController(ApplicationDbContext context)
        {
            _context = context;
        }

        // =========================================================
        // EXPENSE HISTORY - SERVER-SIDE PAGINATION, SORTING, SEARCH
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> Index(
            bool data = false,
            string? search = null,
            int page = 1,
            int size = 20,
            string? sorters = null)
        {
            int? companyId = await GetCurrentCompanyIdAsync();

            if (companyId == null)
                return Forbid();

            page = Math.Max(page, 1);
            size = Math.Clamp(size, 10, 100);

            var query = _context.Expenses
                .AsNoTracking()
                .Where(e => e.CompanyId == companyId.Value);

            // GLOBAL SEARCH
            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.Trim();

                query = query.Where(e =>
                    EF.Functions.ILike(e.Category, $"%{search}%") ||
                    EF.Functions.ILike(e.Description, $"%{search}%") ||
                    EF.Functions.ILike(e.PaymentMethod, $"%{search}%") ||
                    (e.Notes != null &&
                     EF.Functions.ILike(e.Notes, $"%{search}%")));
            }

            // COUNT AFTER SEARCH
            int totalRecords = await query.CountAsync();

            int totalPages = Math.Max(
                1,
                (int)Math.Ceiling(totalRecords / (double)size));

            page = Math.Clamp(page, 1, totalPages);

            // SERVER-SIDE SORTING
            query = ApplyExpenseSorting(query, sorters);

            // FETCH ONLY REQUESTED PAGE
            var expenses = await query
                .Skip((page - 1) * size)
                .Take(size)
                .Select(e => new
                {
                    expenseId = e.ExpenseId,
                    expenseDate = e.ExpenseDate,
                    category = e.Category,
                    description = e.Description,
                    paymentMethod = e.PaymentMethod,
                    amount = e.Amount,
                    notes = e.Notes
                })
                .ToListAsync();

            // TABULATOR AJAX REQUEST
            if (data)
            {
                return Json(new
                {
                    last_page = totalPages,
                    data = expenses,
                    totalRecords
                });
            }

            // SUMMARY CARDS
            ViewBag.TotalExpenses = await _context.Expenses
                .AsNoTracking()
                .Where(e => e.CompanyId == companyId.Value)
                .SumAsync(e => (decimal?)e.Amount) ?? 0m;

            ViewBag.TotalRecords = await _context.Expenses
                .AsNoTracking()
                .CountAsync(e => e.CompanyId == companyId.Value);

            return View(Enumerable.Empty<Expense>());
        }

        // =========================================================
        // TABULATOR SERVER-SIDE SORTING
        // =========================================================

        private static IQueryable<Expense> ApplyExpenseSorting(
            IQueryable<Expense> query,
            string? sortersJson)
        {
            // DEFAULT SORTING
            if (string.IsNullOrWhiteSpace(sortersJson))
            {
                return query
                    .OrderByDescending(e => e.ExpenseDate)
                    .ThenByDescending(e => e.ExpenseId);
            }

            try
            {
                using JsonDocument document =
                    JsonDocument.Parse(sortersJson);

                if (document.RootElement.ValueKind != JsonValueKind.Array)
                {
                    return query
                        .OrderByDescending(e => e.ExpenseDate)
                        .ThenByDescending(e => e.ExpenseId);
                }

                var sorters = document.RootElement
                    .EnumerateArray()
                    .ToList();

                if (sorters.Count == 0)
                {
                    return query
                        .OrderByDescending(e => e.ExpenseDate)
                        .ThenByDescending(e => e.ExpenseId);
                }

                var firstSorter = sorters[0];

                if (!firstSorter.TryGetProperty(
                    "field", out var fieldElement))
                {
                    return query
                        .OrderByDescending(e => e.ExpenseDate)
                        .ThenByDescending(e => e.ExpenseId);
                }

                string? field = fieldElement.GetString();

                string direction = "asc";

                if (firstSorter.TryGetProperty(
                    "dir", out var dirElement))
                {
                    direction = dirElement.GetString() ?? "asc";
                }

                bool descending = direction.Equals(
                    "desc",
                    StringComparison.OrdinalIgnoreCase);

                // PRIMARY SORTING: SELECTED COLUMN
                // SECONDARY SORTING: NEWEST EXPENSE FIRST
                // FINAL SORTING: EXPENSE ID FOR STABLE PAGINATION

                return field switch
                {
                    "expenseId" => descending
                        ? query.OrderByDescending(e => e.ExpenseId)
                        : query.OrderBy(e => e.ExpenseId),

                    "expenseDate" => descending
                        ? query.OrderByDescending(e => e.ExpenseDate)
                            .ThenByDescending(e => e.ExpenseId)
                        : query.OrderBy(e => e.ExpenseDate)
                            .ThenByDescending(e => e.ExpenseId),

                    "category" => descending
                        ? query.OrderByDescending(e => e.Category)
                            .ThenByDescending(e => e.ExpenseDate)
                            .ThenByDescending(e => e.ExpenseId)
                        : query.OrderBy(e => e.Category)
                            .ThenByDescending(e => e.ExpenseDate)
                            .ThenByDescending(e => e.ExpenseId),

                    "description" => descending
                        ? query.OrderByDescending(e => e.Description)
                            .ThenByDescending(e => e.ExpenseDate)
                            .ThenByDescending(e => e.ExpenseId)
                        : query.OrderBy(e => e.Description)
                            .ThenByDescending(e => e.ExpenseDate)
                            .ThenByDescending(e => e.ExpenseId),

                    "paymentMethod" => descending
                        ? query.OrderByDescending(e => e.PaymentMethod)
                            .ThenByDescending(e => e.ExpenseDate)
                            .ThenByDescending(e => e.ExpenseId)
                        : query.OrderBy(e => e.PaymentMethod)
                            .ThenByDescending(e => e.ExpenseDate)
                            .ThenByDescending(e => e.ExpenseId),

                    "amount" => descending
                        ? query.OrderByDescending(e => e.Amount)
                            .ThenByDescending(e => e.ExpenseDate)
                            .ThenByDescending(e => e.ExpenseId)
                        : query.OrderBy(e => e.Amount)
                            .ThenByDescending(e => e.ExpenseDate)
                            .ThenByDescending(e => e.ExpenseId),

                    "notes" => descending
                        ? query.OrderByDescending(e => e.Notes)
                            .ThenByDescending(e => e.ExpenseDate)
                            .ThenByDescending(e => e.ExpenseId)
                        : query.OrderBy(e => e.Notes)
                            .ThenByDescending(e => e.ExpenseDate)
                            .ThenByDescending(e => e.ExpenseId),

                    _ => query
                        .OrderByDescending(e => e.ExpenseDate)
                        .ThenByDescending(e => e.ExpenseId)
                };
            }
            catch (JsonException)
            {
                return query
                    .OrderByDescending(e => e.ExpenseDate)
                    .ThenByDescending(e => e.ExpenseId);
            }
        }

        // =========================================================
        // CREATE EXPENSE - GET
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            int? companyId = await GetCurrentCompanyIdAsync();

            if (companyId == null)
                return Forbid();

            LoadExpenseFormData();

            var model = new ExpenseCreateViewModel
            {
                ExpenseDate = DateTime.Today,
                PaymentMethod = "Cash"
            };

            return View(model);
        }

        // =========================================================
        // CREATE EXPENSE - POST
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            ExpenseCreateViewModel model)
        {
            int? companyId = await GetCurrentCompanyIdAsync();

            if (companyId == null)
                return Forbid();

            // VERIFY CURRENT USER
            if (!int.TryParse(
                User.FindFirstValue(ClaimTypes.NameIdentifier),
                out int userId))
            {
                return Forbid();
            }

            // VALIDATE CATEGORY
            if (!AllowedCategories.Contains(model.Category))
            {
                ModelState.AddModelError(
                    nameof(model.Category),
                    "Please select a valid expense category.");
            }

            // VALIDATE PAYMENT METHOD
            if (!AllowedPaymentMethods.Contains(model.PaymentMethod))
            {
                ModelState.AddModelError(
                    nameof(model.PaymentMethod),
                    "Please select a valid payment method.");
            }

            // VALIDATE EXPENSE DATE
            if (model.ExpenseDate.Date > DateTime.Today)
            {
                ModelState.AddModelError(
                    nameof(model.ExpenseDate),
                    "Expense date cannot be in the future.");
            }

            // VALIDATE AMOUNT
            if (model.Amount <= 0)
            {
                ModelState.AddModelError(
                    nameof(model.Amount),
                    "Expense amount must be greater than zero.");
            }

            // VALIDATE DESCRIPTION
            if (string.IsNullOrWhiteSpace(model.Description))
            {
                ModelState.AddModelError(
                    nameof(model.Description),
                    "Description is required.");
            }

            // RETURN FORM IF VALIDATION FAILS
            if (!ModelState.IsValid)
            {
                LoadExpenseFormData();
                return View(model);
            }

            // MAP VIEWMODEL TO DATABASE ENTITY
            var expense = new Expense
            {
                Category = model.Category.Trim(),
                Description = model.Description.Trim(),
                Amount = model.Amount,
                PaymentMethod = model.PaymentMethod.Trim(),
                ExpenseDate = model.ExpenseDate.Date,
                Notes = string.IsNullOrWhiteSpace(model.Notes)
                    ? null
                    : model.Notes.Trim(),

                // SERVER-CONTROLLED VALUES
                CompanyId = companyId.Value,
                RecordedByUserId = userId,
                CreatedAt = DateTime.UtcNow
            };

            _context.Expenses.Add(expense);

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] =
                "Expense recorded successfully.";

            return RedirectToAction(nameof(Index));
        }

        // =========================================================
        // EXPENSE DETAILS
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            int? companyId = await GetCurrentCompanyIdAsync();

            if (companyId == null)
                return Forbid();

            var expense = await _context.Expenses
                .AsNoTracking()
                .Include(e => e.RecordedByUser)
                .FirstOrDefaultAsync(e =>
                    e.ExpenseId == id &&
                    e.CompanyId == companyId.Value);

            if (expense == null)
                return NotFound();

            return View(expense);
        }

        // =========================================================
        // LOAD EXPENSE FORM DATA
        // =========================================================

        private void LoadExpenseFormData()
        {
            ViewBag.Categories = AllowedCategories;
            ViewBag.PaymentMethods = AllowedPaymentMethods;
        }

        // =========================================================
        // VERIFY CURRENT USER AND COMPANY
        // =========================================================

        private async Task<int?> GetCurrentCompanyIdAsync()
        {
            if (!int.TryParse(
                User.FindFirstValue("CompanyId"),
                out int companyId))
            {
                return null;
            }

            if (!int.TryParse(
                User.FindFirstValue(ClaimTypes.NameIdentifier),
                out int userId))
            {
                return null;
            }

            bool validUser = await _context.Users
                .AsNoTracking()
                .AnyAsync(u =>
                    u.UserId == userId &&
                    u.CompanyId == companyId &&
                    u.IsActive);

            if (!validUser)
                return null;

            bool activeCompany = await _context.Companies
                .AsNoTracking()
                .AnyAsync(c =>
                    c.CompanyId == companyId &&
                    c.IsActive);

            if (!activeCompany)
                return null;

            return companyId;
        }
    }
}
