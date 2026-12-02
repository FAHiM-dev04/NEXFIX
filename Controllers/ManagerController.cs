
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NEXFIX.Data;
using NEXFIX.ViewModels;
using System.Security.Claims;
using System.Text.Json;

namespace NEXFIX.Controllers;

[Authorize(Roles = "Manager")]
public class ManagerController : Controller
{
    private readonly ApplicationDbContext _db;

    public ManagerController(ApplicationDbContext db)
    {
        _db = db;
    }

    // =========================================================
    // MANAGER DASHBOARD
    // =========================================================

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var companyId = await GetCurrentCompanyIdAsync();

        if (companyId == null)
            return Forbid();

        ViewBag.CompanyName = await _db.Companies
            .Where(c => c.CompanyId == companyId.Value)
            .Select(c => c.CompanyName)
            .FirstAsync();

        ViewBag.TotalEmployees = await _db.Users
            .CountAsync(u =>
                u.CompanyId == companyId.Value &&
                u.Role != null &&
                u.Role.RoleName != "Admin" &&
                u.Role.RoleName != "SuperAdmin");

        ViewBag.ActiveEmployees = await _db.Users
            .CountAsync(u =>
                u.CompanyId == companyId.Value &&
                u.IsActive &&
                u.Role != null &&
                u.Role.RoleName != "Admin" &&
                u.Role.RoleName != "SuperAdmin");

        return View();
    }

    // =========================================================
    // DELIVERY QUEUE - SERVER-SIDE PAGINATION, SEARCH, SORTING
    // =========================================================

    [HttpGet]
    public async Task<IActionResult> DeliveryQueue(
        string? search,
        int page = 1,
        int size = 20,
        string? sorters = null)
    {
        var companyId = await GetCurrentCompanyIdAsync();

        if (companyId == null)
            return Forbid();

        page = Math.Max(page, 1);

        int[] allowedPageSizes = { 10, 20, 50, 100 };

        if (!allowedPageSizes.Contains(size))
            size = 20;

        // Only completed jobs belonging to this manager's company.
        var query = _db.RepairJobs
            .AsNoTracking()
            .Where(j =>
                j.CompanyId == companyId.Value &&
                j.Status == "Completed");

        // GLOBAL SEARCH
        if (!string.IsNullOrWhiteSpace(search))
        {
            search = search.Trim();

            string pattern = $"%{search}%";

            query = query.Where(j =>
                EF.Functions.ILike(j.JobNumber, pattern) ||

                (j.Customer != null &&
                    (EF.Functions.ILike(j.Customer.FullName, pattern) ||
                     EF.Functions.ILike(j.Customer.Phone, pattern))) ||

                (j.Device != null &&
                    (EF.Functions.ILike(j.Device.Brand, pattern) ||
                     EF.Functions.ILike(j.Device.Model, pattern) ||
                     EF.Functions.ILike(j.Device.DeviceType, pattern))) ||

                EF.Functions.ILike(j.Priority, pattern) ||

                EF.Functions.ILike(j.Status, pattern));
        }

        // COUNT ALL MATCHING RECORDS BEFORE PAGINATION
        int totalRecords = await query.CountAsync();

        int totalPages = Math.Max(
            1,
            (int)Math.Ceiling(totalRecords / (double)size));

        page = Math.Clamp(page, 1, totalPages);

        // SERVER-SIDE SORTING
        query = ApplyDeliveryQueueSorting(query, sorters);

        // FETCH ONLY THE REQUESTED PAGE
        var jobs = await query
            .Skip((page - 1) * size)
            .Take(size)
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
            .ToListAsync();

        // TABULATOR AJAX REQUEST
        bool isTabulatorRequest =
            Request.Query.ContainsKey("size");

        if (isTabulatorRequest)
        {
            var data = jobs.Select(j => new
            {
                repairJobId = j.RepairJobId,
                jobNumber = j.JobNumber,
                customerName = j.CustomerName,
                customerPhone = j.CustomerPhone,
                deviceName = j.DeviceName,
                deviceType = j.DeviceType,
                priority = j.Priority,
                estimatedCost = j.EstimatedCost,
                status = j.Status,
                receivedAt = j.ReceivedAt
            }).ToList();

            return Json(new
            {
                last_page = totalPages,
                data,
                totalRecords
            });
        }

        // INITIAL PAGE LOAD
        ViewBag.Search = search;
        ViewBag.CurrentPage = page;
        ViewBag.TotalPages = totalPages;
        ViewBag.TotalRecords = totalRecords;
        ViewBag.PageSize = size;

        return View(jobs);
    }

    // =========================================================
    // DELIVERY QUEUE SERVER-SIDE SORTING
    // =========================================================

    private static IQueryable<NEXFIX.Models.RepairJob>
        ApplyDeliveryQueueSorting(
            IQueryable<NEXFIX.Models.RepairJob> query,
            string? sortersJson)
    {
        // Default: newest completed jobs first.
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
                return DefaultDeliveryQueueSorting(query);

            var sorters = document.RootElement
                .EnumerateArray()
                .ToList();

            if (sorters.Count == 0)
                return DefaultDeliveryQueueSorting(query);

            var firstSorter = sorters[0];

            if (!firstSorter.TryGetProperty("field", out var fieldElement))
                return DefaultDeliveryQueueSorting(query);

            string? field = fieldElement.GetString();

            string direction = "asc";

            if (firstSorter.TryGetProperty("dir", out var dirElement))
                direction = dirElement.GetString() ?? "asc";

            bool descending = direction.Equals(
                "desc",
                StringComparison.OrdinalIgnoreCase);

            return field switch
            {
                "jobNumber" => descending
                    ? query.OrderByDescending(j => j.JobNumber)
                        .ThenByDescending(j => j.ReceivedAt)
                        .ThenByDescending(j => j.RepairJobId)
                    : query.OrderBy(j => j.JobNumber)
                        .ThenByDescending(j => j.ReceivedAt)
                        .ThenByDescending(j => j.RepairJobId),

                "customerName" => descending
                    ? query.OrderByDescending(j =>
                            j.Customer == null ? "" : j.Customer.FullName)
                        .ThenByDescending(j => j.ReceivedAt)
                        .ThenByDescending(j => j.RepairJobId)
                    : query.OrderBy(j =>
                            j.Customer == null ? "" : j.Customer.FullName)
                        .ThenByDescending(j => j.ReceivedAt)
                        .ThenByDescending(j => j.RepairJobId),

                "customerPhone" => descending
                    ? query.OrderByDescending(j =>
                            j.Customer == null ? "" : j.Customer.Phone)
                        .ThenByDescending(j => j.ReceivedAt)
                        .ThenByDescending(j => j.RepairJobId)
                    : query.OrderBy(j =>
                            j.Customer == null ? "" : j.Customer.Phone)
                        .ThenByDescending(j => j.ReceivedAt)
                        .ThenByDescending(j => j.RepairJobId),

                "deviceName" => descending
                    ? query.OrderByDescending(j =>
                            j.Device == null
                                ? ""
                                : j.Device.Brand + " " + j.Device.Model)
                        .ThenByDescending(j => j.ReceivedAt)
                        .ThenByDescending(j => j.RepairJobId)
                    : query.OrderBy(j =>
                            j.Device == null
                                ? ""
                                : j.Device.Brand + " " + j.Device.Model)
                        .ThenByDescending(j => j.ReceivedAt)
                        .ThenByDescending(j => j.RepairJobId),

                "deviceType" => descending
                    ? query.OrderByDescending(j =>
                            j.Device == null ? "" : j.Device.DeviceType)
                        .ThenByDescending(j => j.ReceivedAt)
                        .ThenByDescending(j => j.RepairJobId)
                    : query.OrderBy(j =>
                            j.Device == null ? "" : j.Device.DeviceType)
                        .ThenByDescending(j => j.ReceivedAt)
                        .ThenByDescending(j => j.RepairJobId),

                "priority" => descending
                    ? query.OrderByDescending(j => j.Priority)
                        .ThenByDescending(j => j.ReceivedAt)
                        .ThenByDescending(j => j.RepairJobId)
                    : query.OrderBy(j => j.Priority)
                        .ThenByDescending(j => j.ReceivedAt)
                        .ThenByDescending(j => j.RepairJobId),

                "estimatedCost" => descending
                    ? query.OrderByDescending(j => j.EstimatedCost)
                        .ThenByDescending(j => j.ReceivedAt)
                        .ThenByDescending(j => j.RepairJobId)
                    : query.OrderBy(j => j.EstimatedCost)
                        .ThenByDescending(j => j.ReceivedAt)
                        .ThenByDescending(j => j.RepairJobId),

                "receivedAt" => descending
                    ? query.OrderByDescending(j => j.ReceivedAt)
                        .ThenByDescending(j => j.RepairJobId)
                    : query.OrderBy(j => j.ReceivedAt)
                        .ThenByDescending(j => j.RepairJobId),

                _ => DefaultDeliveryQueueSorting(query)
            };
        }
        catch (JsonException)
        {
            return DefaultDeliveryQueueSorting(query);
        }
    }

    private static IQueryable<NEXFIX.Models.RepairJob>
        DefaultDeliveryQueueSorting(
            IQueryable<NEXFIX.Models.RepairJob> query)
    {
        return query
            .OrderByDescending(j => j.ReceivedAt)
            .ThenByDescending(j => j.RepairJobId);
    }

    // =========================================================
    // OPEN FINAL COST AND DELIVERY PAGE
    // =========================================================

    [HttpGet]
    public async Task<IActionResult> CompleteDelivery(int id)
    {
        var companyId = await GetCurrentCompanyIdAsync();

        if (companyId == null)
            return Forbid();

        var job = await _db.RepairJobs
            .Where(j =>
                j.RepairJobId == id &&
                j.CompanyId == companyId.Value &&
                j.Status == "Completed")
            .Select(j => new TechnicianRepairJobViewModel
            {
                RepairJobId = j.RepairJobId,
                JobNumber = j.JobNumber,

                CustomerName = j.Customer != null
                    ? j.Customer.FullName : "",

                CustomerPhone = j.Customer != null
                    ? j.Customer.Phone : "",

                DeviceName = j.Device != null
                    ? j.Device.Brand + " " + j.Device.Model : "",

                DeviceType = j.Device != null
                    ? j.Device.DeviceType : "",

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

        return View(job);
    }

    // =========================================================
    // SAVE FINAL COST AND MARK JOB AS DELIVERED
    // =========================================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CompleteDelivery(
        int repairJobId,
        decimal finalCost)
    {
        var companyId = await GetCurrentCompanyIdAsync();

        if (companyId == null)
            return Forbid();

        if (finalCost < 0 || finalCost > 9999999999.99m)
        {
            TempData["ErrorMessage"] =
                "Please enter a valid final cost.";

            return RedirectToAction(
                nameof(CompleteDelivery),
                new { id = repairJobId });
        }

        var job = await _db.RepairJobs
            .FirstOrDefaultAsync(j =>
                j.RepairJobId == repairJobId &&
                j.CompanyId == companyId.Value &&
                j.Status == "Completed");

        if (job == null)
            return NotFound();

        job.FinalCost = finalCost;
        job.Status = "Delivered";
        job.DeliveredAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync();

        TempData["SuccessMessage"] =
            $"Repair job {job.JobNumber} has been marked as delivered.";

        return RedirectToAction(nameof(DeliveryQueue));
    }

    // =========================================================
    // VALIDATE CURRENT MANAGER AND COMPANY
    // =========================================================

    private async Task<int?> GetCurrentCompanyIdAsync()
    {
        var companyIdClaim = User.FindFirstValue("CompanyId");

        var userIdClaim = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        if (!int.TryParse(companyIdClaim, out int companyId) ||
            !int.TryParse(userIdClaim, out int managerId))
        {
            return null;
        }

        bool isValidManager = await _db.Users.AnyAsync(u =>
            u.UserId == managerId &&
            u.CompanyId == companyId &&
            u.IsActive &&
            u.Role != null &&
            u.Role.RoleName == "Manager");

        if (!isValidManager)
            return null;

        bool isActiveCompany = await _db.Companies.AnyAsync(c =>
            c.CompanyId == companyId &&
            c.IsActive);

        if (!isActiveCompany)
            return null;

        return companyId;
    }
}
