
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using NEXFIX.Data;
using NEXFIX.Models;
using NEXFIX.Services;
using NEXFIX.ViewModels;
using System.Linq.Expressions;
using System.Security.Claims;
using System.Text.Json;

namespace NEXFIX.Controllers
{
    [Authorize(Roles = "Admin,Manager,Receptionist")]
    public class RepairJobController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly IInventoryService _inventory;

        public RepairJobController(
            ApplicationDbContext db,
            IInventoryService inventory)
        {
            _db = db;
            _inventory = inventory;
        }

        // =========================================================
        // REPAIR JOB LIST - SERVER-SIDE PAGINATION, SORTING, SEARCH
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> Index(
            string? search,
            int page = 1,
            int size = 20,
            string? sorters = null,
            string? filter = null)
        {
            int? companyId = await GetCurrentCompanyIdAsync();

            if (companyId == null)
                return Forbid();

            page = Math.Max(page, 1);
            size = Math.Clamp(size, 10, 100);

            var query = _db.RepairJobs
                .AsNoTracking()
                .Where(r => r.CompanyId == companyId.Value);

            // GLOBAL SEARCH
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

            // COLUMN FILTERS
            query = ApplyTabulatorFilters(query, filter);

            // COUNT AFTER FILTERING
            int totalRecords = await query.CountAsync();

            int totalPages = Math.Max(
                1,
                (int)Math.Ceiling(totalRecords / (double)size));

            page = Math.Clamp(page, 1, totalPages);

            // APPLY SERVER-SIDE SORTING
            query = ApplyTabulatorSorting(query, sorters);

            // FETCH ONLY REQUESTED PAGE
            var repairJobs = await query
                .Include(r => r.Customer)
                .Include(r => r.Device)
                .Include(r => r.AssignedTechnician)
                .Skip((page - 1) * size)
                .Take(size)
                .ToListAsync();

            // TABULATOR AJAX REQUEST
            bool isTabulatorRequest =
                Request.Query.ContainsKey("size");

            if (isTabulatorRequest)
            {
                var data = repairJobs.Select(r => new
                {
                    repairJobId = r.RepairJobId,
                    jobNumber = r.JobNumber,

                    customerName = r.Customer != null
                        ? r.Customer.FullName
                        : "N/A",

                    deviceName = r.Device != null
                        ? $"{r.Device.Brand} {r.Device.Model}"
                        : "N/A",

                    assignedTechnicianName =
                        r.AssignedTechnician != null
                            ? r.AssignedTechnician.FullName
                            : "Not Assigned",

                    status = r.Status,
                    priority = r.Priority,
                    receivedAt = r.ReceivedAt
                }).ToList();

                return Json(new
                {
                    last_page = totalPages,
                    data,
                    totalRecords
                });
            }

            ViewBag.Search = search;
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = totalPages;
            ViewBag.TotalRecords = totalRecords;
            ViewBag.PageSize = size;

            return View(repairJobs);
        }

        // =========================================================
        // TABULATOR SERVER-SIDE FILTERING
        // =========================================================

        private static IQueryable<RepairJob> ApplyTabulatorFilters(
            IQueryable<RepairJob> query,
            string? filterJson)
        {
            if (string.IsNullOrWhiteSpace(filterJson))
                return query;

            try
            {
                using JsonDocument document =
                    JsonDocument.Parse(filterJson);

                if (document.RootElement.ValueKind !=
                    JsonValueKind.Array)
                    return query;

                foreach (JsonElement item in
                         document.RootElement.EnumerateArray())
                {
                    if (!item.TryGetProperty("field", out var fieldElement) ||
                        !item.TryGetProperty("value", out var valueElement))
                        continue;

                    string? field = fieldElement.GetString();
                    string value = valueElement.ToString();

                    if (string.IsNullOrWhiteSpace(value))
                        continue;

                    string operation = "like";

                    if (item.TryGetProperty("type", out var typeElement))
                        operation = typeElement.GetString() ?? "like";

                    switch (field)
                    {
                        case "jobNumber":
                            query = ApplyStringFilter(
                                query, r => r.JobNumber, operation, value);
                            break;

                        case "customerName":
                            query = ApplyStringFilter(
                                query, r => r.Customer!.FullName, operation, value);
                            break;

                        case "deviceName":
                            if (operation.Equals("like",
                                    StringComparison.OrdinalIgnoreCase) ||
                                operation.Equals("contains",
                                    StringComparison.OrdinalIgnoreCase))
                            {
                                query = query.Where(r =>
                                    r.Device != null &&
                                    (r.Device.Brand.Contains(value) ||
                                     r.Device.Model.Contains(value)));
                            }
                            else
                            {
                                query = ApplyStringFilter(
                                    query, r => r.Device!.Brand, operation, value);
                            }
                            break;

                        case "status":
                            query = ApplyStringFilter(
                                query, r => r.Status, operation, value);
                            break;

                        case "priority":
                            query = ApplyStringFilter(
                                query, r => r.Priority, operation, value);
                            break;

                        case "assignedTechnicianName":
                            query = ApplyStringFilter(
                                query,
                                r => r.AssignedTechnician!.FullName,
                                operation,
                                value);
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

        // =========================================================
        // STRING FILTER HELPER
        // =========================================================

        private static IQueryable<RepairJob> ApplyStringFilter(
            IQueryable<RepairJob> query,
            Expression<Func<RepairJob, string?>> selector,
            string operation,
            string value)
        {
            var parameter = selector.Parameters[0];
            var property = selector.Body;

            Expression body;

            switch (operation.ToLowerInvariant())
            {
                case "=":
                case "equals":
                    body = Expression.Equal(
                        property,
                        Expression.Constant(value));
                    break;

                case "!=":
                case "not equal":
                    body = Expression.NotEqual(
                        property,
                        Expression.Constant(value));
                    break;

                case "starts":
                case "startswith":
                    body = Expression.Call(
                        property,
                        nameof(string.StartsWith),
                        Type.EmptyTypes,
                        Expression.Constant(value));
                    break;

                case "ends":
                case "endswith":
                    body = Expression.Call(
                        property,
                        nameof(string.EndsWith),
                        Type.EmptyTypes,
                        Expression.Constant(value));
                    break;

                default:
                    body = Expression.Call(
                        property,
                        nameof(string.Contains),
                        Type.EmptyTypes,
                        Expression.Constant(value));
                    break;
            }

            var predicate =
                Expression.Lambda<Func<RepairJob, bool>>(
                    body,
                    parameter);

            return query.Where(predicate);
        }

        // =========================================================
        // TABULATOR SERVER-SIDE SORTING
        // =========================================================

        private static IQueryable<RepairJob> ApplyTabulatorSorting(
            IQueryable<RepairJob> query,
            string? sortersJson)
        {
            // Default ordering: newest repair jobs first.
            if (string.IsNullOrWhiteSpace(sortersJson))
            {
                return query
                    .OrderByDescending(r => r.ReceivedAt)
                    .ThenByDescending(r => r.RepairJobId);
            }

            try
            {
                using JsonDocument document =
                    JsonDocument.Parse(sortersJson);

                if (document.RootElement.ValueKind !=
                    JsonValueKind.Array)
                {
                    return query
                        .OrderByDescending(r => r.ReceivedAt)
                        .ThenByDescending(r => r.RepairJobId);
                }

                var sorters = document.RootElement
                    .EnumerateArray()
                    .ToList();

                if (sorters.Count == 0)
                {
                    return query
                        .OrderByDescending(r => r.ReceivedAt)
                        .ThenByDescending(r => r.RepairJobId);
                }

                var firstSorter = sorters[0];

                if (!firstSorter.TryGetProperty(
                    "field", out var fieldElement))
                {
                    return query
                        .OrderByDescending(r => r.ReceivedAt)
                        .ThenByDescending(r => r.RepairJobId);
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

                // Primary sorting follows the selected column.
                // Secondary sorting always keeps newest jobs first.
                // RepairJobId ensures deterministic pagination.

                return field switch
                {
                    "jobNumber" => descending
                        ? query.OrderByDescending(r => r.JobNumber)
                            .ThenByDescending(r => r.ReceivedAt)
                            .ThenByDescending(r => r.RepairJobId)
                        : query.OrderBy(r => r.JobNumber)
                            .ThenByDescending(r => r.ReceivedAt)
                            .ThenByDescending(r => r.RepairJobId),

                    "customerName" => descending
                        ? query.OrderByDescending(
                                r => r.Customer == null
                                    ? ""
                                    : r.Customer.FullName)
                            .ThenByDescending(r => r.ReceivedAt)
                            .ThenByDescending(r => r.RepairJobId)
                        : query.OrderBy(
                                r => r.Customer == null
                                    ? ""
                                    : r.Customer.FullName)
                            .ThenByDescending(r => r.ReceivedAt)
                            .ThenByDescending(r => r.RepairJobId),

                    "deviceName" => descending
                        ? query.OrderByDescending(
                                r => r.Device == null
                                    ? ""
                                    : r.Device.Brand + " " + r.Device.Model)
                            .ThenByDescending(r => r.ReceivedAt)
                            .ThenByDescending(r => r.RepairJobId)
                        : query.OrderBy(
                                r => r.Device == null
                                    ? ""
                                    : r.Device.Brand + " " + r.Device.Model)
                            .ThenByDescending(r => r.ReceivedAt)
                            .ThenByDescending(r => r.RepairJobId),

                    "assignedTechnicianName" => descending
                        ? query.OrderByDescending(
                                r => r.AssignedTechnician == null
                                    ? ""
                                    : r.AssignedTechnician.FullName)
                            .ThenByDescending(r => r.ReceivedAt)
                            .ThenByDescending(r => r.RepairJobId)
                        : query.OrderBy(
                                r => r.AssignedTechnician == null
                                    ? ""
                                    : r.AssignedTechnician.FullName)
                            .ThenByDescending(r => r.ReceivedAt)
                            .ThenByDescending(r => r.RepairJobId),

                    "status" => descending
                        ? query.OrderByDescending(r => r.Status)
                            .ThenByDescending(r => r.ReceivedAt)
                            .ThenByDescending(r => r.RepairJobId)
                        : query.OrderBy(r => r.Status)
                            .ThenByDescending(r => r.ReceivedAt)
                            .ThenByDescending(r => r.RepairJobId),

                    "priority" => descending
                        ? query.OrderByDescending(r => r.Priority)
                            .ThenByDescending(r => r.ReceivedAt)
                            .ThenByDescending(r => r.RepairJobId)
                        : query.OrderBy(r => r.Priority)
                            .ThenByDescending(r => r.ReceivedAt)
                            .ThenByDescending(r => r.RepairJobId),

                    "receivedAt" => descending
                        ? query.OrderByDescending(r => r.ReceivedAt)
                            .ThenByDescending(r => r.RepairJobId)
                        : query.OrderBy(r => r.ReceivedAt)
                            .ThenByDescending(r => r.RepairJobId),

                    _ => query
                        .OrderByDescending(r => r.ReceivedAt)
                        .ThenByDescending(r => r.RepairJobId)
                };
            }
            catch (JsonException)
            {
                return query
                    .OrderByDescending(r => r.ReceivedAt)
                    .ThenByDescending(r => r.RepairJobId);
            }
        }

        // =========================================================
        // CREATE REPAIR JOB - GET
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            int? companyId = await GetCurrentCompanyIdAsync();

            if (companyId == null)
                return Forbid();

            var model = new RepairJobCreateViewModel();

            await LoadFormDataAsync(model, companyId.Value);

            return View(model);
        }

        // =========================================================
        // CREATE REPAIR JOB - POST
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            RepairJobCreateViewModel model)
        {
            int? companyId = await GetCurrentCompanyIdAsync();

            if (companyId == null)
                return Forbid();

            if (!int.TryParse(
                User.FindFirstValue(ClaimTypes.NameIdentifier),
                out int userId))
            {
                return Forbid();
            }

            string[] allowedPriorities =
            {
                "Normal",
                "High",
                "Urgent"
            };

            if (!allowedPriorities.Contains(model.Priority))
            {
                ModelState.AddModelError(
                    nameof(model.Priority),
                    "Please select a valid priority.");
            }

            var customer = model.CustomerId.HasValue
                ? await _db.Customers.FirstOrDefaultAsync(c =>
                    c.CustomerId == model.CustomerId.Value &&
                    c.CompanyId == companyId.Value &&
                    c.IsActive)
                : null;

            if (customer == null)
            {
                ModelState.AddModelError(
                    nameof(model.CustomerId),
                    "Please select a valid customer.");
            }

            var device = model.DeviceId.HasValue &&
                         model.CustomerId.HasValue
                ? await _db.Devices.FirstOrDefaultAsync(d =>
                    d.DeviceId == model.DeviceId.Value &&
                    d.CustomerId == model.CustomerId.Value &&
                    d.Customer != null &&
                    d.Customer.CompanyId == companyId.Value)
                : null;

            if (device == null)
            {
                ModelState.AddModelError(
                    nameof(model.DeviceId),
                    "Please select a valid device belonging to this customer.");
            }

            if (!ModelState.IsValid)
            {
                await LoadFormDataAsync(model, companyId.Value);
                return View(model);
            }

            string jobNumber =
                $"RJ-{DateTime.UtcNow:yyyyMMdd}-" +
                Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

            var repairJob = new RepairJob
            {
                CompanyId = companyId.Value,
                CustomerId = customer!.CustomerId,
                DeviceId = device!.DeviceId,
                JobNumber = jobNumber,
                ProblemReported = model.ProblemReported.Trim(),
                Status = "Pending",
                Priority = model.Priority,
                EstimatedCost = model.EstimatedCost,
                CreatedByUserId = userId,
                ReceivedAt = DateTimeOffset.UtcNow,
                ExpectedDeliveryAt =
                    model.ExpectedDeliveryAt?.ToUniversalTime()
            };

            _db.RepairJobs.Add(repairJob);

            await _db.SaveChangesAsync();

            TempData["SuccessMessage"] =
                $"Repair job {jobNumber} registered successfully.";

            return RedirectToAction(nameof(Index));
        }

        // =========================================================
        // REPAIR JOB DETAILS
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            int? companyId = await GetCurrentCompanyIdAsync();

            if (companyId == null)
                return Forbid();

            var repairJob = await _db.RepairJobs
                .AsNoTracking()
                .Include(r => r.Customer)
                .Include(r => r.Device)
                .Include(r => r.AssignedTechnician)
                .Include(r => r.CreatedByUser)
                .Include(r => r.RepairJobParts)
                    .ThenInclude(rp => rp.InventoryItem)
                        .ThenInclude(ii => ii!.Unit)
                .Include(r => r.RepairJobParts)
                    .ThenInclude(rp => rp.AddedByUser)
                .FirstOrDefaultAsync(r =>
                    r.RepairJobId == id &&
                    r.CompanyId == companyId.Value);

            if (repairJob == null)
                return NotFound();

            ViewBag.TotalPaid = await _db.Payments
                .AsNoTracking()
                .Where(p => p.RepairJobId == repairJob.RepairJobId && p.CompanyId == companyId.Value)
                .SumAsync(p => (decimal?)p.Amount) ?? 0m;

            ViewBag.AvailableParts = await _db.InventoryItems
                .AsNoTracking()
                .Where(i => i.CompanyId == companyId.Value && i.IsActive && i.QuantityOnHand > 0)
                .OrderBy(i => i.ItemName)
                .Select(i => new SelectListItem
                {
                    Value = i.InventoryItemId.ToString(),
                    Text = $"{i.ItemName} ({i.SKU}) · ৳{i.SellingPrice:N2} · Stock: {i.QuantityOnHand:N2}"
                })
                .ToListAsync();

            return View(repairJob);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddPart(
            int repairJobId,
            int inventoryItemId,
            decimal quantityUsed,
            string? notes)
        {
            var (companyId, userId) = await _inventory.GetAuthorizedContextAsync(
                User, "Admin", "Manager", "Receptionist");

            if (companyId == null || userId == null)
                return Forbid();

            var result = await _inventory.AddRepairJobPartAsync(
                companyId.Value,
                userId.Value,
                isTechnicianOnly: false,
                repairJobId,
                inventoryItemId,
                quantityUsed,
                notes);

            TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Succeeded
                ? "Spare part issued to repair job and deducted from inventory."
                : result.ErrorMessage;

            return RedirectToAction(nameof(Details), new { id = repairJobId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemovePart(int repairJobPartId, int repairJobId)
        {
            var (companyId, userId) = await _inventory.GetAuthorizedContextAsync(
                User, "Admin", "Manager", "Receptionist");

            if (companyId == null || userId == null)
                return Forbid();

            var result = await _inventory.RemoveRepairJobPartAsync(
                companyId.Value,
                userId.Value,
                isTechnicianOnly: false,
                repairJobPartId);

            TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Succeeded
                ? "Part returned to inventory and transaction reversed."
                : result.ErrorMessage;

            return RedirectToAction(nameof(Details), new { id = repairJobId });
        }

        // =========================================================
        // REPAIR JOB QUICK VIEW (SLIDE-OVER INSPECTOR)
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> QuickView(int id)
        {
            int? companyId = await GetCurrentCompanyIdAsync();

            if (companyId == null)
                return Forbid();

            var job = await _db.RepairJobs
                .AsNoTracking()
                .Where(r => r.RepairJobId == id && r.CompanyId == companyId.Value)
                .Select(r => new
                {
                    repairJobId = r.RepairJobId,
                    jobNumber = r.JobNumber,
                    status = r.Status,
                    priority = r.Priority,
                    problemReported = r.ProblemReported,
                    diagnosis = r.Diagnosis,
                    estimatedCost = r.EstimatedCost,
                    finalCost = r.FinalCost,
                    receivedAt = r.ReceivedAt,
                    expectedDeliveryAt = r.ExpectedDeliveryAt,
                    completedAt = r.CompletedAt,
                    deliveredAt = r.DeliveredAt,
                    customerName = r.Customer != null ? r.Customer.FullName : "N/A",
                    customerPhone = r.Customer != null ? r.Customer.Phone : null,
                    deviceName = r.Device != null ? r.Device.Brand + " " + r.Device.Model : "N/A",
                    deviceType = r.Device != null ? r.Device.DeviceType : null,
                    assignedTechnicianName = r.AssignedTechnician != null ? r.AssignedTechnician.FullName : "Not Assigned",
                    createdByName = r.CreatedByUser != null ? r.CreatedByUser.FullName : "System"
                })
                .FirstOrDefaultAsync();

            if (job == null)
                return NotFound();

            return Json(job);
        }

        // =========================================================
        // ASSIGN TECHNICIAN - GET
        // =========================================================

        [HttpGet]
        [Authorize(Roles = "Admin,Manager")]
        public async Task<IActionResult> AssignTechnician(int id)
        {
            int? companyId = await GetCurrentCompanyIdAsync();

            if (companyId == null)
                return Forbid();

            var job = await _db.RepairJobs
                .AsNoTracking()
                .Include(r => r.Customer)
                .Include(r => r.Device)
                .FirstOrDefaultAsync(r =>
                    r.RepairJobId == id &&
                    r.CompanyId == companyId.Value);

            if (job == null)
                return NotFound();

            if (job.Status == "Completed" ||
                job.Status == "Delivered" ||
                job.Status == "Cancelled")
            {
                TempData["ErrorMessage"] =
                    "This repair job cannot be assigned in its current status.";

                return RedirectToAction(nameof(Index));
            }

            var model = new AssignTechnicianViewModel
            {
                RepairJobId = job.RepairJobId,
                JobNumber = job.JobNumber,
                CustomerName = job.Customer?.FullName ?? "N/A",

                DeviceName = job.Device != null
                    ? $"{job.Device.Brand} {job.Device.Model}"
                    : "N/A",

                ProblemReported = job.ProblemReported
            };

            await LoadTechniciansAsync(model, companyId.Value);

            return View(model);
        }

        // =========================================================
        // ASSIGN TECHNICIAN - POST
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,Manager")]
        public async Task<IActionResult> AssignTechnician(
            AssignTechnicianViewModel model)
        {
            int? companyId = await GetCurrentCompanyIdAsync();

            if (companyId == null)
                return Forbid();

            var job = await _db.RepairJobs
                .FirstOrDefaultAsync(r =>
                    r.RepairJobId == model.RepairJobId &&
                    r.CompanyId == companyId.Value);

            if (job == null)
                return NotFound();

            if (job.Status == "Completed" ||
                job.Status == "Delivered" ||
                job.Status == "Cancelled")
            {
                TempData["ErrorMessage"] =
                    "This repair job cannot be assigned in its current status.";

                return RedirectToAction(nameof(Index));
            }

            var technician = model.TechnicianId.HasValue
                ? await _db.Users
                    .Include(u => u.Role)
                    .FirstOrDefaultAsync(u =>
                        u.UserId == model.TechnicianId.Value &&
                        u.CompanyId == companyId.Value &&
                        u.IsActive &&
                        u.Role != null &&
                        u.Role.RoleName == "Technician")
                : null;

            if (technician == null)
            {
                ModelState.AddModelError(
                    nameof(model.TechnicianId),
                    "Please select a valid active technician.");
            }

            if (!ModelState.IsValid)
            {
                var customer = await _db.Customers
                    .AsNoTracking()
                    .FirstOrDefaultAsync(c =>
                        c.CustomerId == job.CustomerId &&
                        c.CompanyId == companyId.Value);

                var device = await _db.Devices
                    .AsNoTracking()
                    .FirstOrDefaultAsync(d =>
                        d.DeviceId == job.DeviceId);

                model.JobNumber = job.JobNumber;
                model.CustomerName = customer?.FullName ?? "N/A";

                model.DeviceName = device != null
                    ? $"{device.Brand} {device.Model}"
                    : "N/A";

                model.ProblemReported = job.ProblemReported;

                await LoadTechniciansAsync(model, companyId.Value);

                return View(model);
            }

            job.AssignedTechnicianId = technician!.UserId;

            await _db.SaveChangesAsync();

            TempData["SuccessMessage"] =
                $"Technician {technician.FullName} assigned to job {job.JobNumber}.";

            return RedirectToAction(
                nameof(Details),
                new { id = job.RepairJobId });
        }

        // =========================================================
        // LOAD CUSTOMERS AND DEVICES
        // =========================================================

        private async Task LoadFormDataAsync(
            RepairJobCreateViewModel model,
            int companyId)
        {
            model.Customers = await _db.Customers
                .AsNoTracking()
                .Where(c =>
                    c.CompanyId == companyId &&
                    c.IsActive)
                .OrderBy(c => c.FullName)
                .Select(c => new SelectListItem
                {
                    Value = c.CustomerId.ToString(),
                    Text = c.FullName + " - " + c.Phone
                })
                .ToListAsync();

            model.Devices = await _db.Devices
                .AsNoTracking()
                .Where(d =>
                    d.Customer != null &&
                    d.Customer.CompanyId == companyId)
                .OrderBy(d => d.Brand)
                .ThenBy(d => d.Model)
                .Select(d => new SelectListItem
                {
                    Value = d.DeviceId.ToString(),
                    Text = d.Brand + " " + d.Model +
                           " - " + d.Customer!.FullName
                })
                .ToListAsync();
        }

        // =========================================================
        // LOAD ACTIVE COMPANY TECHNICIANS
        // =========================================================

        private async Task LoadTechniciansAsync(
            AssignTechnicianViewModel model,
            int companyId)
        {
            model.Technicians = await _db.Users
                .AsNoTracking()
                .Where(u =>
                    u.CompanyId == companyId &&
                    u.IsActive &&
                    u.Role != null &&
                    u.Role.RoleName == "Technician")
                .OrderBy(u => u.FullName)
                .Select(u => new SelectListItem
                {
                    Value = u.UserId.ToString(),
                    Text = u.FullName + " - " + u.Email
                })
                .ToListAsync();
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
                    u.IsActive);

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
