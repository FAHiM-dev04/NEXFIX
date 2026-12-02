
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NEXFIX.Data;
using NEXFIX.Services;
using System.Security.Claims;

namespace NEXFIX.Controllers
{
    [Authorize(Roles = "Admin,Manager")]
    public class RepairJobExportController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly ExportService _exportService;

        public RepairJobExportController(
            ApplicationDbContext db,
            ExportService exportService)
        {
            _db = db;
            _exportService = exportService;
        }

        // =========================================================
        // EXPORT REPAIR JOBS TO EXCEL
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> Excel(string? search)
        {
            int? companyId = await GetCurrentCompanyIdAsync();

            if (companyId == null)
                return Forbid();

            var repairJobs = await GetRepairJobsQuery(
                    companyId.Value, search)
                .ToListAsync();

            var headers = new List<string>
            {
                "Job Number",
                "Customer",
                "Device",
                "Problem Reported",
                "Diagnosis",
                "Status",
                "Priority",
                "Estimated Cost",
                "Final Cost",
                "Assigned Technician",
                "Received Date",
                "Expected Delivery"
            };

            var rows = repairJobs.Select(r =>
                (IReadOnlyList<string>)new string[]
                {
                    r.JobNumber,
                    r.Customer?.FullName ?? "N/A",

                    r.Device != null
                        ? $"{r.Device.Brand} {r.Device.Model}"
                        : "N/A",

                    r.ProblemReported,
                    r.Diagnosis ?? "N/A",
                    r.Status,
                    r.Priority,

                    r.EstimatedCost.ToString("N2"),

                    r.FinalCost.HasValue
                        ? r.FinalCost.Value.ToString("N2")
                        : "N/A",

                    r.AssignedTechnician?.FullName ?? "Not Assigned",

                    r.ReceivedAt.ToLocalTime()
                        .ToString("dd MMM yyyy hh:mm tt"),

                    r.ExpectedDeliveryAt.HasValue
                        ? r.ExpectedDeliveryAt.Value
                            .ToLocalTime()
                            .ToString("dd MMM yyyy hh:mm tt")
                        : "N/A"
                }).ToList();

            byte[] fileBytes = _exportService.GenerateExcel(
                "Repair Jobs Report",
                "Repair Jobs",
                "NEXFIX - Repair Management System",
                headers,
                rows);

            string fileName =
                $"NEXFIX_RepairJobs_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";

            return File(
                fileBytes,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                fileName);
        }

        // =========================================================
        // EXPORT REPAIR JOBS TO PDF
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> Pdf(string? search)
        {
            int? companyId = await GetCurrentCompanyIdAsync();

            if (companyId == null)
                return Forbid();

            var repairJobs = await GetRepairJobsQuery(
                    companyId.Value, search)
                .ToListAsync();

            var headers = new List<string>
            {
                "Job Number",
                "Customer",
                "Device",
                "Status",
                "Priority",
                "Estimated Cost",
                "Final Cost",
                "Received Date"
            };

            var rows = repairJobs.Select(r =>
                (IReadOnlyList<string>)new string[]
                {
                    r.JobNumber,
                    r.Customer?.FullName ?? "N/A",

                    r.Device != null
                        ? $"{r.Device.Brand} {r.Device.Model}"
                        : "N/A",

                    r.Status,
                    r.Priority,
                    r.EstimatedCost.ToString("N2"),

                    r.FinalCost.HasValue
                        ? r.FinalCost.Value.ToString("N2")
                        : "N/A",

                    r.ReceivedAt.ToLocalTime()
                        .ToString("dd MMM yyyy")
                }).ToList();

            byte[] fileBytes = _exportService.GeneratePdf(
                "Repair Jobs Report",
                "NEXFIX - Repair Management System",
                headers,
                rows);

            string fileName =
                $"NEXFIX_RepairJobs_{DateTime.Now:yyyyMMdd_HHmmss}.pdf";

            return File(
                fileBytes,
                "application/pdf",
                fileName);
        }

        // =========================================================
        // COMMON REPAIR JOB QUERY
        // =========================================================

        private IQueryable<NEXFIX.Models.RepairJob> GetRepairJobsQuery(
            int companyId,
            string? search)
        {
            var query = _db.RepairJobs
                .AsNoTracking()
                .Where(r => r.CompanyId == companyId);

            // Use the same global search fields as RepairJob/Index.
            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.Trim();

                query = query.Where(r =>
                    r.JobNumber.Contains(search) ||

                    (r.Customer != null &&
                     r.Customer.FullName.Contains(search)) ||

                    (r.Device != null &&
                     (r.Device.Brand.Contains(search) ||
                      r.Device.Model.Contains(search))) ||

                    r.Status.Contains(search) ||
                    r.Priority.Contains(search));
            }

            return query
                .Include(r => r.Customer)
                .Include(r => r.Device)
                .Include(r => r.AssignedTechnician)
                .OrderByDescending(r => r.ReceivedAt)
                .ThenByDescending(r => r.RepairJobId);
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

            bool validUser = await _db.Users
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

            bool activeCompany = await _db.Companies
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
