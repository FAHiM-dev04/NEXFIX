
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NEXFIX.Data;
using NEXFIX.Services;
using System.Security.Claims;

namespace NEXFIX.Controllers
{
    [Authorize(Roles = "Admin,Manager")]
    public class ExpenseExportController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ExportService _exportService;

        public ExpenseExportController(
            ApplicationDbContext context,
            ExportService exportService)
        {
            _context = context;
            _exportService = exportService;
        }

        // =========================================================
        // PDF EXPORT
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> Pdf(string? search = null)
        {
            var exportData = await GetExpenseExportDataAsync(search);

            if (exportData == null)
                return Forbid();

            var headers = new List<string>
            {
                "Expense ID",
                "Expense Date",
                "Category",
                "Description",
                "Payment Method",
                "Amount",
                "Notes"
            };

            var rows = exportData.Expenses
                .Select(e => (IReadOnlyList<string>)new List<string>
                {
                    e.ExpenseId.ToString(),
                    e.ExpenseDate.ToString("dd MMM yyyy"),
                    e.Category ?? string.Empty,
                    e.Description ?? string.Empty,
                    e.PaymentMethod ?? string.Empty,
                    e.Amount.ToString("N2"),
                    e.Notes ?? string.Empty
                })
                .ToList();

            byte[] fileBytes = _exportService.GeneratePdf(
                "Expense Management Report",
                exportData.CompanyName,
                headers,
                rows);

            return File(
                fileBytes,
                "application/pdf",
                $"Expense_Report_{DateTime.Now:yyyyMMdd_HHmmss}.pdf");
        }

        // =========================================================
        // EXCEL EXPORT
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> Excel(string? search = null)
        {
            var exportData = await GetExpenseExportDataAsync(search);

            if (exportData == null)
                return Forbid();

            var headers = new List<string>
            {
                "Expense ID",
                "Expense Date",
                "Category",
                "Description",
                "Payment Method",
                "Amount",
                "Notes"
            };

            var rows = exportData.Expenses
                .Select(e => (IReadOnlyList<string>)new List<string>
                {
                    e.ExpenseId.ToString(),
                    e.ExpenseDate.ToString("dd MMM yyyy"),
                    e.Category ?? string.Empty,
                    e.Description ?? string.Empty,
                    e.PaymentMethod ?? string.Empty,
                    e.Amount.ToString("N2"),
                    e.Notes ?? string.Empty
                })
                .ToList();

            byte[] fileBytes = _exportService.GenerateExcel(
                "Expense Management Report",
                "Expenses",
                exportData.CompanyName,
                headers,
                rows);

            return File(
                fileBytes,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"Expense_Report_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx");
        }

        // =========================================================
        // GET ALL MATCHING EXPENSES FOR EXPORT
        // =========================================================

        private async Task<ExpenseExportData?> GetExpenseExportDataAsync(
            string? search)
        {
            // Validate authenticated user ID.
            if (!int.TryParse(
                User.FindFirstValue(ClaimTypes.NameIdentifier),
                out int userId))
            {
                return null;
            }

            // Validate company ID from authenticated claims.
            if (!int.TryParse(
                User.FindFirstValue("CompanyId"),
                out int companyId))
            {
                return null;
            }

            // Verify that the user is active and has an export-allowed role.
            bool validUser = await _context.Users
                .AsNoTracking()
                .AnyAsync(u =>
                    u.UserId == userId &&
                    u.CompanyId == companyId &&
                    u.IsActive &&
                    u.Role != null &&
                    (u.Role.RoleName == "Admin" ||
                     u.Role.RoleName == "Manager"));

            if (!validUser)
                return null;

            // Verify that the company is active.
            string? companyName = await _context.Companies
                .AsNoTracking()
                .Where(c =>
                    c.CompanyId == companyId &&
                    c.IsActive)
                .Select(c => c.CompanyName)
                .FirstOrDefaultAsync();

            if (companyName == null)
                return null;

            // Company-specific expense query.
            var query = _context.Expenses
                .AsNoTracking()
                .Where(e => e.CompanyId == companyId);

            // Apply exactly the same search fields as ExpenseController.Index.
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

            // Export ALL matching records.
            // Do not apply pagination here.
            var expenses = await query
                .OrderByDescending(e => e.ExpenseDate)
                .ThenByDescending(e => e.ExpenseId)
                .ToListAsync();

            return new ExpenseExportData
            {
                CompanyName = companyName,
                Expenses = expenses
            };
        }

        // =========================================================
        // EXPORT DATA
        // =========================================================

        private sealed class ExpenseExportData
        {
            public string CompanyName { get; set; } = string.Empty;

            public List<Models.Expense> Expenses { get; set; } = new();
        }
    }
}
