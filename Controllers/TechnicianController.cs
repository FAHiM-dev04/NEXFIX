
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using NEXFIX.Data;
using NEXFIX.Models;
using NEXFIX.Services;
using NEXFIX.ViewModels;
using System.Security.Claims;
using System.Text.Json;

namespace NEXFIX.Controllers
{
    [Authorize(Roles = "Technician")]
    public class TechnicianController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly IInventoryService _inventory;

        private static readonly int[] AllowedPageSizes = { 10, 20, 50, 100 };

        public TechnicianController(
            ApplicationDbContext db,
            IInventoryService inventory)
        {
            _db = db;
            _inventory = inventory;
        }

        // =========================================================
        // TECHNICIAN DASHBOARD - SERVER-SIDE PAGINATION, SEARCH, SORTING
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> Index(
            string? search,
            int page = 1,
            int size = 20,
            string? sorters = null)
        {
            if (!TryGetCurrentUser(out int companyId, out int technicianId))
                return Forbid();

            if (!await IsActiveTechnicianAsync(companyId, technicianId))
                return Forbid();

            page = Math.Max(page, 1);

            if (!AllowedPageSizes.Contains(size))
                size = 20;

            // Only jobs assigned to this technician in their own company.
            var baseQuery = _db.RepairJobs
                .AsNoTracking()
                .Where(j =>
                    j.CompanyId == companyId &&
                    j.AssignedTechnicianId == technicianId);

            // Dashboard statistics always cover ALL assigned jobs.
            ViewBag.PendingCount = await baseQuery.CountAsync(
                j => j.Status == "Pending");

            ViewBag.InProgressCount = await baseQuery.CountAsync(
                j => j.Status == "InProgress");

            ViewBag.CompletedCount = await baseQuery.CountAsync(
                j => j.Status == "Completed");

            ViewBag.TotalRecords = await baseQuery.CountAsync();
            ViewBag.Search = search ?? "";

            // Project only the fields required by the dashboard.
            var query = baseQuery.Select(j => new TechnicianRepairJobViewModel
            {
                RepairJobId = j.RepairJobId,
                JobNumber = j.JobNumber,

                CustomerName = j.Customer != null
                    ? j.Customer.FullName
                    : "",

                CustomerPhone = j.Customer != null
                    ? j.Customer.Phone
                    : "",

                DeviceName = j.Device != null
                    ? j.Device.Brand + " " + j.Device.Model
                    : "",

                DeviceType = j.Device != null
                    ? j.Device.DeviceType
                    : "",

                ProblemReported = j.ProblemReported,
                Diagnosis = j.Diagnosis,
                Status = j.Status,
                Priority = j.Priority,
                EstimatedCost = j.EstimatedCost,
                FinalCost = j.FinalCost,
                ReceivedAt = j.ReceivedAt,
                ExpectedDeliveryAt = j.ExpectedDeliveryAt
            });

            // GLOBAL SEARCH
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                var pattern = $"%{term}%";

                query = query.Where(j =>
                    EF.Functions.ILike(j.JobNumber ?? "", pattern) ||
                    EF.Functions.ILike(j.CustomerName ?? "", pattern) ||
                    EF.Functions.ILike(j.CustomerPhone ?? "", pattern) ||
                    EF.Functions.ILike(j.DeviceName ?? "", pattern) ||
                    EF.Functions.ILike(j.DeviceType ?? "", pattern) ||
                    EF.Functions.ILike(j.Priority ?? "", pattern) ||
                    EF.Functions.ILike(j.Status ?? "", pattern));
            }

            // COUNT AFTER SEARCH, BEFORE PAGINATION
            int filteredRecords = await query.CountAsync();

            int lastPage = Math.Max(
                1,
                (int)Math.Ceiling(filteredRecords / (double)size));

            page = Math.Clamp(page, 1, lastPage);

            // SERVER-SIDE SORTING
            query = ApplySorting(query, sorters);

            // SERVER-SIDE PAGINATION
            var jobs = await query
                .Skip((page - 1) * size)
                .Take(size)
                .ToListAsync();

            // TABULATOR AJAX REQUEST
            if (Request.Query.ContainsKey("size"))
            {
                return Json(new
                {
                    last_page = lastPage,
                    data = jobs,
                    totalRecords = filteredRecords
                });
            }

            // INITIAL PAGE LOAD
            return View(jobs);
        }

        // =========================================================
        // TABULATOR SERVER-SIDE SORTING
        // =========================================================

        private static IQueryable<TechnicianRepairJobViewModel> ApplySorting(
            IQueryable<TechnicianRepairJobViewModel> query,
            string? sortersJson)
        {
            // Default sorting: newest repair jobs first.
            if (string.IsNullOrWhiteSpace(sortersJson))
            {
                return query
                    .OrderByDescending(j => j.ReceivedAt)
                    .ThenByDescending(j => j.RepairJobId);
            }

            try
            {
                using JsonDocument document =
                    JsonDocument.Parse(sortersJson);

                if (document.RootElement.ValueKind != JsonValueKind.Array)
                {
                    return query
                        .OrderByDescending(j => j.ReceivedAt)
                        .ThenByDescending(j => j.RepairJobId);
                }

                var sorters = document.RootElement
                    .EnumerateArray()
                    .ToList();

                if (sorters.Count == 0)
                {
                    return query
                        .OrderByDescending(j => j.ReceivedAt)
                        .ThenByDescending(j => j.RepairJobId);
                }

                var firstSorter = sorters[0];

                if (!firstSorter.TryGetProperty(
                    "field", out var fieldElement))
                {
                    return query
                        .OrderByDescending(j => j.ReceivedAt)
                        .ThenByDescending(j => j.RepairJobId);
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

                // Match the field names used in the Tabulator columns.
                // Keep deterministic ordering for pagination.

                return field switch
                {
                    "jobNumber" => descending
                        ? query.OrderByDescending(j => j.JobNumber)
                            .ThenByDescending(j => j.RepairJobId)
                        : query.OrderBy(j => j.JobNumber)
                            .ThenByDescending(j => j.RepairJobId),

                    "customerName" => descending
                        ? query.OrderByDescending(j => j.CustomerName)
                            .ThenByDescending(j => j.RepairJobId)
                        : query.OrderBy(j => j.CustomerName)
                            .ThenByDescending(j => j.RepairJobId),

                    "deviceName" => descending
                        ? query.OrderByDescending(j => j.DeviceName)
                            .ThenByDescending(j => j.RepairJobId)
                        : query.OrderBy(j => j.DeviceName)
                            .ThenByDescending(j => j.RepairJobId),

                    "priority" => descending
                        ? query.OrderByDescending(j => j.Priority)
                            .ThenByDescending(j => j.RepairJobId)
                        : query.OrderBy(j => j.Priority)
                            .ThenByDescending(j => j.RepairJobId),

                    "status" => descending
                        ? query.OrderByDescending(j => j.Status)
                            .ThenByDescending(j => j.RepairJobId)
                        : query.OrderBy(j => j.Status)
                            .ThenByDescending(j => j.RepairJobId),

                    "receivedAt" => descending
                        ? query.OrderByDescending(j => j.ReceivedAt)
                            .ThenByDescending(j => j.RepairJobId)
                        : query.OrderBy(j => j.ReceivedAt)
                            .ThenByDescending(j => j.RepairJobId),

                    _ => query
                        .OrderByDescending(j => j.ReceivedAt)
                        .ThenByDescending(j => j.RepairJobId)
                };
            }
            catch (JsonException)
            {
                return query
                    .OrderByDescending(j => j.ReceivedAt)
                    .ThenByDescending(j => j.RepairJobId);
            }
        }

        // =========================================================
        // REPAIR JOB DETAILS
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            if (!TryGetCurrentUser(out int companyId, out int technicianId))
                return Forbid();

            if (!await IsActiveTechnicianAsync(companyId, technicianId))
                return Forbid();

            var job = await _db.RepairJobs
                .AsNoTracking()
                .Where(j =>
                    j.RepairJobId == id &&
                    j.CompanyId == companyId &&
                    j.AssignedTechnicianId == technicianId)
                .Select(j => new TechnicianRepairJobViewModel
                {
                    RepairJobId = j.RepairJobId,
                    JobNumber = j.JobNumber,

                    CustomerName = j.Customer != null
                        ? j.Customer.FullName
                        : "",

                    CustomerPhone = j.Customer != null
                        ? j.Customer.Phone
                        : "",

                    DeviceName = j.Device != null
                        ? j.Device.Brand + " " + j.Device.Model
                        : "",

                    DeviceType = j.Device != null
                        ? j.Device.DeviceType
                        : "",

                    ProblemReported = j.ProblemReported,
                    Diagnosis = j.Diagnosis,
                    Status = j.Status,
                    Priority = j.Priority,
                    EstimatedCost = j.EstimatedCost,
                    FinalCost = j.FinalCost,
                    ReceivedAt = j.ReceivedAt,
                    ExpectedDeliveryAt = j.ExpectedDeliveryAt
                })
                .FirstOrDefaultAsync();

            if (job == null)
                return NotFound();

            ViewBag.JobParts = await _db.RepairJobParts
                .AsNoTracking()
                .Where(p => p.RepairJobId == job.RepairJobId && p.CompanyId == companyId)
                .Include(p => p.InventoryItem)
                    .ThenInclude(i => i!.Unit)
                .OrderByDescending(p => p.AddedAt)
                .ToListAsync();

            ViewBag.AvailableParts = await _db.InventoryItems
                .AsNoTracking()
                .Where(i => i.CompanyId == companyId && i.IsActive && i.QuantityOnHand > 0)
                .OrderBy(i => i.ItemName)
                .Select(i => new SelectListItem
                {
                    Value = i.InventoryItemId.ToString(),
                    Text = $"{i.ItemName} ({i.SKU}) · Stock: {i.QuantityOnHand:N2}"
                })
                .ToListAsync();

            return View(job);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddPart(
            int repairJobId,
            int inventoryItemId,
            decimal quantityUsed,
            string? notes)
        {
            if (!TryGetCurrentUser(out int companyId, out int technicianId))
                return Forbid();

            var result = await _inventory.AddRepairJobPartAsync(
                companyId,
                technicianId,
                isTechnicianOnly: true,
                repairJobId,
                inventoryItemId,
                quantityUsed,
                notes);

            TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Succeeded
                ? "Spare part added to job and stock updated."
                : result.ErrorMessage;

            return RedirectToAction(nameof(Details), new { id = repairJobId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemovePart(int repairJobPartId, int repairJobId)
        {
            if (!TryGetCurrentUser(out int companyId, out int technicianId))
                return Forbid();

            var result = await _inventory.RemoveRepairJobPartAsync(
                companyId,
                technicianId,
                isTechnicianOnly: true,
                repairJobPartId);

            TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Succeeded
                ? "Part returned to stock."
                : result.ErrorMessage;

            return RedirectToAction(nameof(Details), new { id = repairJobId });
        }

        // =========================================================
        // UPDATE REPAIR JOB - GET
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> Update(int id)
        {
            if (!TryGetCurrentUser(out int companyId, out int technicianId))
                return Forbid();

            if (!await IsActiveTechnicianAsync(companyId, technicianId))
                return Forbid();

            var job = await _db.RepairJobs
                .FirstOrDefaultAsync(j =>
                    j.RepairJobId == id &&
                    j.CompanyId == companyId &&
                    j.AssignedTechnicianId == technicianId);

            if (job == null)
                return NotFound();

            if (IsTerminalStatus(job.Status))
                return BadRequest("This repair job can no longer be updated.");

            var model = new TechnicianUpdateViewModel
            {
                RepairJobId = job.RepairJobId,
                JobNumber = job.JobNumber,
                Diagnosis = job.Diagnosis ?? "",
                Status = job.Status == "Pending"
                    ? "InProgress"
                    : job.Status
            };

            return View(model);
        }

        // =========================================================
        // UPDATE REPAIR JOB - POST
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Update(
            TechnicianUpdateViewModel model)
        {
            if (!TryGetCurrentUser(out int companyId, out int technicianId))
                return Forbid();

            if (!await IsActiveTechnicianAsync(companyId, technicianId))
                return Forbid();

            var job = await _db.RepairJobs
                .FirstOrDefaultAsync(j =>
                    j.RepairJobId == model.RepairJobId &&
                    j.CompanyId == companyId &&
                    j.AssignedTechnicianId == technicianId);

            if (job == null)
                return NotFound();

            if (IsTerminalStatus(job.Status))
                return BadRequest("This repair job can no longer be updated.");

            var allowedStatuses = new[]
            {
                "InProgress",
                "WaitingForParts",
                "Completed"
            };

            if (!allowedStatuses.Contains(model.Status))
            {
                ModelState.AddModelError(
                    nameof(model.Status),
                    "Please select a valid repair status.");
            }

            if (!ModelState.IsValid)
            {
                model.JobNumber = job.JobNumber;
                return View(model);
            }

            // Only these two repair fields can be changed by a technician.
            job.Diagnosis = model.Diagnosis.Trim();
            job.Status = model.Status;

            if (model.Status == "Completed")
            {
                job.CompletedAt = DateTimeOffset.UtcNow;
            }

            await _db.SaveChangesAsync();

            TempData["SuccessMessage"] =
                "Repair diagnosis and status updated successfully.";

            return RedirectToAction(
                nameof(Details),
                new { id = job.RepairJobId });
        }

        // =========================================================
        // VERIFY CURRENT USER
        // =========================================================

        private bool TryGetCurrentUser(
            out int companyId,
            out int technicianId)
        {
            companyId = 0;
            technicianId = 0;

            var companyIdClaim = User.FindFirstValue("CompanyId");

            var userIdClaim = User.FindFirstValue(
                ClaimTypes.NameIdentifier);

            return int.TryParse(companyIdClaim, out companyId) &&
                   int.TryParse(userIdClaim, out technicianId);
        }

        // =========================================================
        // VERIFY ACTIVE TECHNICIAN
        // =========================================================

        private async Task<bool> IsActiveTechnicianAsync(
            int companyId,
            int technicianId)
        {
            return await _db.Users.AnyAsync(u =>
                u.UserId == technicianId &&
                u.CompanyId == companyId &&
                u.IsActive &&
                u.Role != null &&
                u.Role.RoleName == "Technician");
        }

        // =========================================================
        // TERMINAL STATUS CHECK
        // =========================================================

        private bool IsTerminalStatus(string status)
        {
            return status == "Completed" ||
                   status == "Delivered" ||
                   status == "Cancelled";
        }
    }
}
