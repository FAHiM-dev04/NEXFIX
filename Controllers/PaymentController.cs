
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
    [Authorize(Roles = "Admin,Manager,Receptionist")]
    public class PaymentController : Controller
    {
        private readonly ApplicationDbContext _db;

        private static readonly string[] AllowedPaymentMethods =
        {
            "Cash",
            "bKash",
            "Nagad",
            "Bank Transfer",
            "Card"
        };

        public PaymentController(ApplicationDbContext db)
        {
            _db = db;
        }

        // GET: Payment/Create/5
        [HttpGet]
        public async Task<IActionResult> Create(int id)
        {
            var companyId = await GetCurrentCompanyIdAsync();

            if (companyId == null)
                return Forbid();

            var job = await _db.RepairJobs
                .Include(r => r.Customer)
                .FirstOrDefaultAsync(r =>
                    r.RepairJobId == id &&
                    r.CompanyId == companyId.Value &&
                    r.Status == "Delivered");

            if (job == null)
                return NotFound();

            if (job.FinalCost == null)
            {
                TempData["ErrorMessage"] =
                    "The final repair cost has not been recorded.";

                return RedirectToAction("Details", "RepairJob", new { id });
            }

            var totalPaid = await _db.Payments
                .Where(p =>
                    p.RepairJobId == id &&
                    p.CompanyId == companyId.Value)
                .SumAsync(p => (decimal?)p.Amount) ?? 0m;

            var remainingBalance = job.FinalCost.Value - totalPaid;

            if (remainingBalance <= 0)
            {
                TempData["ErrorMessage"] =
                    "This repair job has already been fully paid.";

                return RedirectToAction("Details", "RepairJob", new { id });
            }

            var model = new PaymentCreateViewModel
            {
                RepairJobId = job.RepairJobId,
                JobNumber = job.JobNumber,
                CustomerName = job.Customer?.FullName ?? "Unknown",
                FinalCost = job.FinalCost.Value,
                TotalPaid = totalPaid,
                RemainingBalance = remainingBalance,
                Amount = remainingBalance,
                PaymentMethod = "Cash",
                PaymentMethods = GetPaymentMethods()
            };

            return View(model);
        }

        // POST: Payment/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(PaymentCreateViewModel model)
        {
            var companyId = await GetCurrentCompanyIdAsync();

            if (companyId == null)
                return Forbid();

            var userIdClaim =
                User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!int.TryParse(userIdClaim, out int userId))
                return Forbid();

            var job = await _db.RepairJobs
                .Include(r => r.Customer)
                .FirstOrDefaultAsync(r =>
                    r.RepairJobId == model.RepairJobId &&
                    r.CompanyId == companyId.Value &&
                    r.Status == "Delivered");

            if (job == null)
                return NotFound();

            if (job.FinalCost == null)
            {
                return BadRequest(
                    "The final repair cost has not been recorded.");
            }

            var totalPaid = await _db.Payments
                .Where(p =>
                    p.RepairJobId == job.RepairJobId &&
                    p.CompanyId == companyId.Value)
                .SumAsync(p => (decimal?)p.Amount) ?? 0m;

            var remainingBalance = job.FinalCost.Value - totalPaid;

            if (model.Amount <= 0 || model.Amount > remainingBalance)
            {
                ModelState.AddModelError(
                    nameof(model.Amount),
                    "Payment must be greater than zero and cannot exceed the remaining balance.");
            }

            if (!AllowedPaymentMethods.Contains(model.PaymentMethod))
            {
                ModelState.AddModelError(
                    nameof(model.PaymentMethod),
                    "Please select a valid payment method.");
            }

            if (model.PaymentMethod != "Cash" &&
                string.IsNullOrWhiteSpace(model.TransactionReference))
            {
                ModelState.AddModelError(
                    nameof(model.TransactionReference),
                    "Please enter the transaction reference for this payment method.");
            }

            if (!ModelState.IsValid)
            {
                model.JobNumber = job.JobNumber;
                model.CustomerName = job.Customer?.FullName ?? "Unknown";
                model.FinalCost = job.FinalCost.Value;
                model.TotalPaid = totalPaid;
                model.RemainingBalance = remainingBalance;
                model.PaymentMethods = GetPaymentMethods();

                return View(model);
            }

            var payment = new Payment
            {
                CompanyId = companyId.Value,
                RepairJobId = job.RepairJobId,
                Amount = model.Amount,
                PaymentMethod = model.PaymentMethod,
                TransactionReference =
                    string.IsNullOrWhiteSpace(model.TransactionReference)
                        ? null
                        : model.TransactionReference.Trim(),
                ReceivedByUserId = userId,
                PaidAt = DateTimeOffset.UtcNow,
                Notes = string.IsNullOrWhiteSpace(model.Notes)
                    ? null
                    : model.Notes.Trim()
            };

            _db.Payments.Add(payment);

            await _db.SaveChangesAsync();

            TempData["SuccessMessage"] =
                "Payment recorded successfully.";

            return RedirectToAction("History", new { id = job.RepairJobId });
        }

        // GET: Payment/History
        // GET: Payment/History/5
        [HttpGet]
        public async Task<IActionResult> History(
            int? id = null,
            bool data = false,
            string? search = null,
            int page = 1,
            int? size = null,
            string? sorters = null)
        {
            var companyId = await GetCurrentCompanyIdAsync();

            if (companyId == null)
                return Forbid();

            // COMPANY-WIDE TABULATOR DATA REQUEST
            if (!id.HasValue && data)
            {
                return await GetCompanyPaymentDataAsync(
                    companyId.Value,
                    search,
                    page,
                    size,
                    sorters);
            }

            // INDIVIDUAL REPAIR JOB PAYMENT HISTORY
            if (id.HasValue)
            {
                var job = await _db.RepairJobs
                    .FirstOrDefaultAsync(r =>
                        r.RepairJobId == id.Value &&
                        r.CompanyId == companyId.Value);

                if (job == null)
                    return NotFound();

                var jobPayments = await _db.Payments
                    .Where(p =>
                        p.RepairJobId == id.Value &&
                        p.CompanyId == companyId.Value)
                    .Include(p => p.ReceivedByUser)
                    .Include(p => p.RepairJob)
                    .OrderByDescending(p => p.PaidAt)
                    .ThenByDescending(p => p.PaymentId)
                    .ToListAsync();

                ViewBag.IsCompanyHistory = false;
                ViewBag.RepairJobId = job.RepairJobId;
                ViewBag.JobNumber = job.JobNumber;
                ViewBag.FinalCost = job.FinalCost ?? 0m;
                ViewBag.TotalPaid = jobPayments.Sum(p => p.Amount);
                ViewBag.TotalTransactions = jobPayments.Count;

                return View(jobPayments);
            }

            // COMPANY-WIDE PAYMENT HISTORY PAGE
            var companyPayments = _db.Payments
                .Where(p => p.CompanyId == companyId.Value);

            var totalTransactions = await companyPayments.CountAsync();

            var totalCollected = await companyPayments
                .SumAsync(p => (decimal?)p.Amount) ?? 0m;

            ViewBag.IsCompanyHistory = true;
            ViewBag.RepairJobId = null;
            ViewBag.JobNumber = null;
            ViewBag.FinalCost = 0m;
            ViewBag.TotalPaid = totalCollected;
            ViewBag.TotalTransactions = totalTransactions;

            // The company-wide table loads its records through Tabulator.
            return View(new List<Payment>());
        }

        private async Task<IActionResult> GetCompanyPaymentDataAsync(
            int companyId,
            string? search,
            int page,
            int? size,
            string? sorters)
        {
            var query = _db.Payments
                .AsNoTracking()
                .Where(p => p.CompanyId == companyId)
                .Include(p => p.RepairJob)
                .Include(p => p.ReceivedByUser)
                .AsQueryable();

            // GLOBAL SEARCH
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

            // COUNT AFTER FILTERING, BEFORE PAGINATION
            var totalRecords = await query.CountAsync();

            // SERVER-SIDE SORTING
            query = ApplyPaymentSorting(query, sorters);

            // SERVER-SIDE PAGINATION
            var pageSize = Math.Clamp(size ?? 20, 10, 100);

            var lastPage = Math.Max(
                1,
                (int)Math.Ceiling(totalRecords / (double)pageSize));

            page = Math.Clamp(page, 1, lastPage);

            var payments = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(p => new
                {
                    paymentId = p.PaymentId,
                    repairJobId = p.RepairJobId,
                    jobNumber = p.RepairJob != null
                        ? p.RepairJob.JobNumber
                        : "N/A",
                    amount = p.Amount,
                    paymentMethod = p.PaymentMethod,
                    transactionReference = p.TransactionReference,
                    receivedBy = p.ReceivedByUser != null
                        ? p.ReceivedByUser.FullName
                        : "Unknown",
                    paidAt = p.PaidAt,
                    notes = p.Notes
                })
                .ToListAsync();

            return Json(new
            {
                last_page = lastPage,
                data = payments,
                totalRecords
            });
        }

        private IQueryable<Payment> ApplyPaymentSorting(
            IQueryable<Payment> query,
            string? sorters)
        {
            string? field = null;
            string? direction = null;

            if (!string.IsNullOrWhiteSpace(sorters))
            {
                try
                {
                    using var document = JsonDocument.Parse(sorters);

                    if (document.RootElement.ValueKind == JsonValueKind.Array &&
                        document.RootElement.GetArrayLength() > 0)
                    {
                        var firstSorter = document.RootElement[0];

                        if (firstSorter.TryGetProperty("field", out var fieldElement))
                            field = fieldElement.GetString();

                        if (firstSorter.TryGetProperty("dir", out var directionElement))
                            direction = directionElement.GetString();
                    }
                }
                catch (JsonException)
                {
                    // Invalid sorter input falls back to the default ordering.
                }
            }

            bool descending = string.Equals(
                direction,
                "desc",
                StringComparison.OrdinalIgnoreCase);

            IOrderedQueryable<Payment> orderedQuery;

            switch (field)
            {
                case "paymentId":
                    orderedQuery = descending
                        ? query.OrderByDescending(p => p.PaymentId)
                        : query.OrderBy(p => p.PaymentId);
                    break;

                case "jobNumber":
                    orderedQuery = descending
                        ? query.OrderByDescending(p =>
                            p.RepairJob != null ? p.RepairJob.JobNumber : "")
                        : query.OrderBy(p =>
                            p.RepairJob != null ? p.RepairJob.JobNumber : "");
                    break;

                case "amount":
                    orderedQuery = descending
                        ? query.OrderByDescending(p => p.Amount)
                        : query.OrderBy(p => p.Amount);
                    break;

                case "paymentMethod":
                    orderedQuery = descending
                        ? query.OrderByDescending(p => p.PaymentMethod)
                        : query.OrderBy(p => p.PaymentMethod);
                    break;

                case "transactionReference":
                    orderedQuery = descending
                        ? query.OrderByDescending(p => p.TransactionReference)
                        : query.OrderBy(p => p.TransactionReference);
                    break;

                case "receivedBy":
                    orderedQuery = descending
                        ? query.OrderByDescending(p =>
                            p.ReceivedByUser != null
                                ? p.ReceivedByUser.FullName
                                : "")
                        : query.OrderBy(p =>
                            p.ReceivedByUser != null
                                ? p.ReceivedByUser.FullName
                                : "");
                    break;

                case "paidAt":
                    orderedQuery = descending
                        ? query.OrderByDescending(p => p.PaidAt)
                        : query.OrderBy(p => p.PaidAt);
                    break;

                default:
                    orderedQuery = query.OrderByDescending(p => p.PaidAt);
                    break;
            }

            return orderedQuery.ThenByDescending(p => p.PaymentId);
        }

        // GET: Payment/Receipt/5
        [HttpGet]
        public async Task<IActionResult> Receipt(int id)
        {
            var companyId = await GetCurrentCompanyIdAsync();

            if (companyId == null)
                return Forbid();

            var payment = await _db.Payments
                .Where(p =>
                    p.PaymentId == id &&
                    p.CompanyId == companyId.Value)
                .Include(p => p.Company)
                .Include(p => p.ReceivedByUser)
                .Include(p => p.RepairJob)
                    .ThenInclude(r => r!.Customer)
                .Include(p => p.RepairJob)
                    .ThenInclude(r => r!.Device)
                .FirstOrDefaultAsync();

            if (payment == null)
                return NotFound();

            return View(payment);
        }

        private List<Microsoft.AspNetCore.Mvc.Rendering.SelectListItem>
            GetPaymentMethods()
        {
            return AllowedPaymentMethods
                .Select(method =>
                    new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem
                    {
                        Text = method,
                        Value = method
                    })
                .ToList();
        }

        private async Task<int?> GetCurrentCompanyIdAsync()
        {
            var companyIdClaim =
                User.FindFirstValue("CompanyId");

            var userIdClaim =
                User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!int.TryParse(companyIdClaim, out int companyId) ||
                !int.TryParse(userIdClaim, out int userId))
            {
                return null;
            }

            bool validUser = await _db.Users.AnyAsync(u =>
                u.UserId == userId &&
                u.CompanyId == companyId &&
                u.IsActive &&
                u.Role != null &&
                (u.Role.RoleName == "Admin" ||
                 u.Role.RoleName == "Manager" ||
                 u.Role.RoleName == "Receptionist"));

            if (!validUser)
                return null;

            bool activeCompany = await _db.Companies.AnyAsync(c =>
                c.CompanyId == companyId &&
                c.IsActive);

            return activeCompany ? companyId : null;
        }
    }
}
