
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NEXFIX.Data;
using NEXFIX.Services;
using NEXFIX.Models;
using System.Security.Claims;

namespace NEXFIX.Controllers
{
    [Authorize(Roles = "Admin,Manager")]
    public class DeviceExportController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly ExportService _exportService;

        public DeviceExportController(
            ApplicationDbContext db,
            ExportService exportService)
        {
            _db = db;
            _exportService = exportService;
        }

        // Prepare all matching devices for export.
        private async Task<DeviceExportData?> GetExportDataAsync(
            string? search)
        {
            // Validate logged-in user ID.
            var userIdClaim = User.FindFirstValue(
                ClaimTypes.NameIdentifier
            );

            if (!int.TryParse(userIdClaim, out int userId))
            {
                return null;
            }

            // Read company ID from authenticated claims.
            var companyIdClaim = User.FindFirstValue("CompanyId");

            if (!int.TryParse(companyIdClaim, out int companyId))
            {
                return null;
            }

            // Verify that the user is active and belongs
            // to the claimed company.
            bool userIsActive = await _db.Users
                .AsNoTracking()
                .AnyAsync(u =>
                    u.UserId == userId &&
                    u.CompanyId == companyId &&
                    u.IsActive);

            if (!userIsActive)
            {
                return null;
            }

            // Verify that the company is active.
            var companyName = await _db.Companies
                .AsNoTracking()
                .Where(c =>
                    c.CompanyId == companyId &&
                    c.IsActive)
                .Select(c => c.CompanyName)
                .FirstOrDefaultAsync();

            if (companyName == null)
            {
                return null;
            }

            // Start with devices belonging to this company.
            IQueryable<Device> devices = _db.Devices
                .AsNoTracking()
                .Where(d =>
                    d.Customer != null &&
                    d.Customer.CompanyId == companyId);

            // Apply the same global search as DeviceController.
            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.Trim();

                devices = devices.Where(d =>
                    (d.Brand ?? "").Contains(search) ||
                    (d.Model ?? "").Contains(search) ||
                    (d.DeviceType ?? "").Contains(search) ||
                    (d.SerialNumber ?? "").Contains(search) ||
                    (d.Customer != null &&
                     (d.Customer.FullName ?? "").Contains(search))
                );
            }

            // Export every matching record.
            // No Skip() or Take() is used here.
            var deviceRecords = await devices
                .OrderByDescending(d => d.CreatedAt)
                .ThenByDescending(d => d.DeviceId)
                .Select(d => new
                {
                    d.DeviceId,
                    CustomerName = d.Customer != null
                        ? d.Customer.FullName
                        : "Unknown",
                    d.DeviceType,
                    d.Brand,
                    d.Model,
                    d.SerialNumber,
                    d.CreatedAt
                })
                .ToListAsync();

            var rows = new List<IReadOnlyList<string>>();

            foreach (var device in deviceRecords)
            {
                rows.Add(new List<string>
                {
                    device.DeviceId.ToString(),
                    device.CustomerName ?? "Unknown",
                    device.DeviceType ?? "",
                    device.Brand ?? "",
                    device.Model ?? "",
                    device.SerialNumber ?? "",
                    device.CreatedAt.ToString("yyyy-MM-dd HH:mm")
                });
            }

            return new DeviceExportData
            {
                CompanyName = companyName,
                Rows = rows
            };
        }

        // GET: DeviceExport/Pdf
        [HttpGet]
        public async Task<IActionResult> Pdf(string? search)
        {
            var exportData = await GetExportDataAsync(search);

            if (exportData == null)
            {
                return Forbid();
            }

            var headers = new List<string>
            {
                "Device ID",
                "Customer",
                "Device Type",
                "Brand",
                "Model",
                "Serial Number",
                "Registered At"
            };

            byte[] fileBytes = _exportService.GeneratePdf(
                "Device Management Report",
                exportData.CompanyName,
                headers,
                exportData.Rows
            );

            string fileName =
                $"NEXFIX_Devices_{DateTime.Now:yyyyMMdd_HHmmss}.pdf";

            return File(
                fileBytes,
                "application/pdf",
                fileName
            );
        }

        // GET: DeviceExport/Excel
        [HttpGet]
        public async Task<IActionResult> Excel(string? search)
        {
            var exportData = await GetExportDataAsync(search);

            if (exportData == null)
            {
                return Forbid();
            }

            var headers = new List<string>
            {
                "Device ID",
                "Customer",
                "Device Type",
                "Brand",
                "Model",
                "Serial Number",
                "Registered At"
            };

            byte[] fileBytes = _exportService.GenerateExcel(
                "Device Management Report",
                "Devices",
                exportData.CompanyName,
                headers,
                exportData.Rows
            );

            string fileName =
                $"NEXFIX_Devices_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";

            return File(
                fileBytes,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                fileName
            );
        }

        // Internal export data container.
        private class DeviceExportData
        {
            public string CompanyName { get; set; } = string.Empty;

            public List<IReadOnlyList<string>> Rows { get; set; }
                = new();
        }
    }
}
