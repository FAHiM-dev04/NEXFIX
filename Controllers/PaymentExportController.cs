
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NEXFIX.Data;
using NEXFIX.Services;
using System.Globalization;
using System.Security.Claims;

namespace NEXFIX.Controllers
{
    [Authorize(Roles = "Admin,Manager")]
    public class PaymentExportController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly ExportService _exportService;

        public PaymentExportController(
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
        public async Task<IActionResult> Pdf(string? search)
        {
            var exportData = await GetPaymentExportDataAsync(search);

            if (exportData == null)
                return Forbid();

            var headers = new List<string>
            {
                "Payment ID",
                "Job Number",
                "Amount (BDT)",
                "Payment Method",
                "Transaction Reference",
                "Received By",
                "Payment Date",
                "Notes"
            };

            var fileBytes = _exportService.GeneratePdf(
                "Payment History Report",
                exportData.Value.CompanyName,
                headers,
                exportData.Value.Rows);

            return File(
                fileBytes,
                "application/pdf",
                $"NEXFIX_Payment_History_{DateTime.Now:yyyyMMdd_HHmmss}.pdf");
        }

        // ========================================
        // EXCEL EXPORT
        // ========================================

        [HttpGet]
        public async Task<IActionResult> Excel(string? search)
        {
            var exportData = await GetPaymentExportDataAsync(search);

            if (exportData == null)
                return Forbid();

            var headers = new List<string>
            {
                "Payment ID",
                "Job Number",
                "Amount (BDT)",
                "Payment Method",
                "Transaction Reference",
                "Received By",
                "Payment Date",
                "Notes"
            };

            var fileBytes = _exportService.GenerateExcel(
                "Payment History Report",
                "Payments",
                exportData.Value.CompanyName,
                headers,
                exportData.Value.Rows);

            return File(
                fileBytes,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"NEXFIX_Payment_History_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx");
        }

        // ========================================
        // GET COMPANY PAYMENT EXPORT DATA
        // ========================================

        private async Task<(
            string CompanyName,
            List<IReadOnlyList<string>> Rows
        )?> GetPaymentExportDataAsync(string? search)
        {
            // Get authenticated user and company IDs.
            var userIdClaim =
                User.FindFirstValue(ClaimTypes.NameIdentifier);

            var companyIdClaim =
                User.FindFirstValue("CompanyId");

            if (!int.TryParse(userIdClaim, out int userId) ||
                !int.TryParse(companyIdClaim, out int companyId))
            {
                return null;
            }

            // Validate the active user and their management role.
            bool validUser = await _db.Users.AnyAsync(u =>
                u.UserId == userId &&
                u.CompanyId == companyId &&
                u.IsActive &&
                u.Role != null &&
                (u.Role.RoleName == "Admin" ||
                 u.Role.RoleName == "Manager"));

            if (!validUser)
                return null;

            // Validate the active company.
            var companyName = await _db.Companies
                .Where(c =>
                    c.CompanyId == companyId &&
                    c.IsActive)
                .Select(c => c.CompanyName)
                .FirstOrDefaultAsync();

            if (companyName == null)
                return null;

            // Company-isolated payment query.
            var query = _db.Payments
                .AsNoTracking()
                .Where(p => p.CompanyId == companyId)
                .AsQueryable();

            // Use the same global search fields as Payment History.
            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.Trim();

                query = query.Where(p =>
                    p.PaymentId.ToString().Contains(search) ||
                    p.PaymentMethod.Contains(search) ||
                    (p.TransactionReference != null &&
                     p.TransactionReference.Contains(search)) ||
                    (p.Notes != null &&
                     p.Notes.Contains(search)) ||
                    (p.RepairJob != null &&
                     p.RepairJob.JobNumber.Contains(search)) ||
                    (p.ReceivedByUser != null &&
                     p.ReceivedByUser.FullName.Contains(search)));
            }

            // Export ALL matching records, not just the current page.
            var payments = await query
                .OrderByDescending(p => p.PaidAt)
                .ThenByDescending(p => p.PaymentId)
                .Select(p => new
                {
                    p.PaymentId,

                    JobNumber = p.RepairJob != null
                        ? p.RepairJob.JobNumber
                        : "N/A",

                    p.Amount,
                    p.PaymentMethod,
                    p.TransactionReference,

                    ReceivedBy = p.ReceivedByUser != null
                        ? p.ReceivedByUser.FullName
                        : "Unknown",

                    p.PaidAt,
                    p.Notes
                })
                .ToListAsync();

            var rows = new List<IReadOnlyList<string>>();

            foreach (var payment in payments)
            {
                rows.Add(new string[]
                {
                    payment.PaymentId.ToString(),

                    payment.JobNumber ?? "N/A",

                    payment.Amount.ToString(
                        "N2",
                        CultureInfo.InvariantCulture),

                    payment.PaymentMethod ?? "",

                    payment.TransactionReference ?? "Not provided",

                    payment.ReceivedBy ?? "Unknown",

                    payment.PaidAt
                        .ToLocalTime()
                        .ToString("dd MMM yyyy hh:mm tt"),

                    payment.Notes ?? ""
                });
            }

            return (companyName, rows);
        }
    }
}
