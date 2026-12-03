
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
        string? paymentFilter = null,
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

        // OPTIONAL PAYMENT GATE FILTER
        if (string.Equals(paymentFilter, "ready", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(j =>
                (j.FinalCost.HasValue || j.EstimatedCost <= 0m) &&
                (_db.Payments
                    .Where(p => p.CompanyId == companyId.Value && p.RepairJobId == j.RepairJobId)
                    .Sum(p => (decimal?)p.Amount) ?? 0m) >= (j.FinalCost ?? j.EstimatedCost));
        }
        else if (string.Equals(paymentFilter, "unpaid", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(j =>
                !(j.FinalCost.HasValue || j.EstimatedCost <= 0m) ||
                (_db.Payments
                    .Where(p => p.CompanyId == companyId.Value && p.RepairJobId == j.RepairJobId)
                    .Sum(p => (decimal?)p.Amount) ?? 0m) < (j.FinalCost ?? j.EstimatedCost));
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
            var jobIds = jobs.Select(j => j.RepairJobId).ToList();

            var pagePaidLookup = await _db.Payments
                .AsNoTracking()
                .Where(p => p.CompanyId == companyId.Value && jobIds.Contains(p.RepairJobId))
                .GroupBy(p => p.RepairJobId)
                .Select(g => new { RepairJobId = g.Key, Paid = g.Sum(p => p.Amount) })
                .ToDictionaryAsync(x => x.RepairJobId, x => x.Paid);

            var allCompletedStats = await _db.RepairJobs
                .AsNoTracking()
                .Where(j => j.CompanyId == companyId.Value && j.Status == "Completed")
                .Select(j => new
                {
                    j.RepairJobId,
                    Cost = j.FinalCost ?? j.EstimatedCost,
                    HasFinalCost = j.FinalCost.HasValue
                })
                .ToListAsync();

            var allPaidLookup = await _db.Payments
                .AsNoTracking()
                .Where(p =>
                    p.CompanyId == companyId.Value &&
                    p.RepairJob != null &&
                    p.RepairJob.Status == "Completed")
                .GroupBy(p => p.RepairJobId)
                .Select(g => new { RepairJobId = g.Key, Paid = g.Sum(p => p.Amount) })
                .ToDictionaryAsync(x => x.RepairJobId, x => x.Paid);

            int readyForDeliveryCount = allCompletedStats.Count(x =>
            {
                decimal paid = allPaidLookup.GetValueOrDefault(x.RepairJobId, 0m);
                return (x.HasFinalCost || x.Cost <= 0m) && paid >= x.Cost;
            });

            int awaitingPaymentCount = allCompletedStats.Count - readyForDeliveryCount;

            var data = jobs.Select(j =>
            {
                decimal effectiveCost = j.FinalCost ?? j.EstimatedCost;
                decimal totalPaid = pagePaidLookup.GetValueOrDefault(j.RepairJobId, 0m);
                decimal remainingBalance = Math.Max(0m, effectiveCost - totalPaid);
                bool isFullyPaid =
                    totalPaid >= effectiveCost &&
                    (j.FinalCost.HasValue || effectiveCost <= 0m);

                return new
                {
                    repairJobId = j.RepairJobId,
                    jobNumber = j.JobNumber,
                    customerName = j.CustomerName,
                    customerPhone = j.CustomerPhone,
                    deviceName = j.DeviceName,
                    deviceType = j.DeviceType,
                    priority = j.Priority,
                    estimatedCost = j.EstimatedCost,
                    finalCost = j.FinalCost,
                    effectiveCost,
                    totalPaid,
                    remainingBalance,
                    isFullyPaid,
                    status = j.Status,
                    receivedAt = j.ReceivedAt
                };
            }).ToList();

            return Json(new
            {
                last_page = totalPages,
                data,
                totalRecords,
                readyForDeliveryCount,
                awaitingPaymentCount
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

        job.TotalPaid = await _db.Payments
            .AsNoTracking()
            .Where(p => p.RepairJobId == job.RepairJobId && p.CompanyId == companyId.Value)
            .SumAsync(p => (decimal?)p.Amount) ?? 0m;

        return View(job);
    }

    // =========================================================
    // SAVE FINAL COST AND MARK JOB AS DELIVERED (PAID IN FULL ONLY)
    // =========================================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CompleteDelivery(
        int repairJobId,
        decimal finalCost,
        string? submitAction = null)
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

        var totalPaid = await _db.Payments
            .Where(p => p.RepairJobId == job.RepairJobId && p.CompanyId == companyId.Value)
            .SumAsync(p => (decimal?)p.Amount) ?? 0m;

        if (finalCost < totalPaid)
        {
            TempData["ErrorMessage"] =
                $"Final cost cannot be less than the amount already paid (৳{totalPaid:N2}).";

            return RedirectToAction(
                nameof(CompleteDelivery),
                new { id = repairJobId });
        }

        job.FinalCost = finalCost;
        decimal remainingBalance = finalCost - totalPaid;

        if (string.Equals(submitAction, "saveCostOnly", StringComparison.OrdinalIgnoreCase))
        {
            await _db.SaveChangesAsync();

            TempData["SuccessMessage"] = remainingBalance > 0
                ? $"Final cost (৳{finalCost:N2}) saved for {job.JobNumber}. Collect ৳{remainingBalance:N2} before handover."
                : $"Final cost (৳{finalCost:N2}) confirmed. {job.JobNumber} is paid in full and ready for delivery.";

            return RedirectToAction(nameof(CompleteDelivery), new { id = job.RepairJobId });
        }

        if (string.Equals(submitAction, "collectPayment", StringComparison.OrdinalIgnoreCase))
        {
            await _db.SaveChangesAsync();

            if (remainingBalance > 0)
            {
                TempData["SuccessMessage"] =
                    $"Final cost (৳{finalCost:N2}) saved. Please complete the remaining ৳{remainingBalance:N2} payment before delivery.";

                return RedirectToAction("Create", "Payment", new { id = job.RepairJobId });
            }

            TempData["SuccessMessage"] =
                $"Repair job {job.JobNumber} is already paid in full and ready for delivery.";

            return RedirectToAction(nameof(CompleteDelivery), new { id = job.RepairJobId });
        }

        if (remainingBalance > 0)
        {
            await _db.SaveChangesAsync();

            TempData["ErrorMessage"] =
                $"Cannot deliver {job.JobNumber} yet. Full payment of ৳{remainingBalance:N2} must be completed first.";

            return RedirectToAction("Create", "Payment", new { id = job.RepairJobId });
        }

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
