using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using NEXFIX.Data;
using NEXFIX.Services;
using NEXFIX.ViewModels;

namespace NEXFIX.Controllers
{
    [Authorize(Roles = "Admin,Manager")]
    public class PurchaseController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly IInventoryService _inventory;

        public PurchaseController(
            ApplicationDbContext db,
            IInventoryService inventory)
        {
            _db = db;
            _inventory = inventory;
        }

        // GET: Purchase
        [HttpGet]
        public async Task<IActionResult> Index(
            bool data = false,
            string? search = null,
            int page = 1,
            int size = 20)
        {
            var (companyId, _) = await _inventory.GetAuthorizedContextAsync(User, "Admin", "Manager");
            if (companyId == null) return Forbid();

            if (!data && !Request.Query.ContainsKey("size"))
                return View();

            page = Math.Max(1, page);
            int[] allowedSizes = { 10, 20, 50, 100 };
            if (!allowedSizes.Contains(size)) size = 20;

            var baseQuery = _db.Purchases
                .AsNoTracking()
                .Where(p => p.CompanyId == companyId.Value);

            int totalPurchases = await baseQuery.CountAsync();
            decimal totalSpend = await baseQuery.SumAsync(p => (decimal?)p.TotalAmount) ?? 0m;
            int totalReturns = await _db.SupplierReturns.AsNoTracking().CountAsync(r => r.CompanyId == companyId.Value);

            var query = baseQuery
                .Include(p => p.Supplier)
                .Include(p => p.RecordedByUser)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                string pattern = $"%{search.Trim()}%";
                query = query.Where(p =>
                    EF.Functions.ILike(p.PurchaseNumber, pattern) ||
                    (p.InvoiceNumber != null && EF.Functions.ILike(p.InvoiceNumber, pattern)) ||
                    EF.Functions.ILike(p.PaymentStatus, pattern) ||
                    (p.Supplier != null && EF.Functions.ILike(p.Supplier.SupplierName, pattern)));
            }

            int totalRecords = await query.CountAsync();
            int lastPage = Math.Max(1, (int)Math.Ceiling(totalRecords / (double)size));
            page = Math.Clamp(page, 1, lastPage);

            var rows = await query
                .OrderByDescending(p => p.PurchaseDate)
                .ThenByDescending(p => p.PurchaseId)
                .Skip((page - 1) * size)
                .Take(size)
                .Select(p => new
                {
                    purchaseId = p.PurchaseId,
                    purchaseNumber = p.PurchaseNumber,
                    invoiceNumber = p.InvoiceNumber,
                    supplierName = p.Supplier != null ? p.Supplier.SupplierName : "Unknown",
                    itemCount = p.Items.Count,
                    totalAmount = p.TotalAmount,
                    paymentStatus = p.PaymentStatus,
                    recordedBy = p.RecordedByUser != null ? p.RecordedByUser.FullName : "System",
                    purchaseDate = p.PurchaseDate
                })
                .ToListAsync();

            return Json(new
            {
                last_page = lastPage,
                totalRecords,
                summary = new { totalPurchases, totalSpend, totalReturns },
                data = rows
            });
        }

        // GET: Purchase/Create
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var (companyId, _) = await _inventory.GetAuthorizedContextAsync(User, "Admin", "Manager");
            if (companyId == null) return Forbid();

            var model = new PurchaseCreateViewModel();
            await LoadPurchaseDropdownsAsync(companyId.Value, model);
            return View(model);
        }

        // POST: Purchase/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(PurchaseCreateViewModel model)
        {
            var (companyId, userId) = await _inventory.GetAuthorizedContextAsync(User, "Admin", "Manager");
            if (companyId == null || userId == null) return Forbid();

            if (!ModelState.IsValid)
            {
                await LoadPurchaseDropdownsAsync(companyId.Value, model);
                return View(model);
            }

            var result = await _inventory.CreatePurchaseAsync(companyId.Value, userId.Value, model);
            if (!result.Succeeded)
            {
                ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Failed to create purchase.");
                await LoadPurchaseDropdownsAsync(companyId.Value, model);
                return View(model);
            }

            TempData["SuccessMessage"] = "Purchase order recorded and inventory stock updated.";
            return RedirectToAction(nameof(Details), new { id = result.Value });
        }

        // GET: Purchase/Details/5
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var (companyId, _) = await _inventory.GetAuthorizedContextAsync(User, "Admin", "Manager");
            if (companyId == null) return Forbid();

            var purchase = await _db.Purchases
                .AsNoTracking()
                .Include(p => p.Supplier)
                .Include(p => p.RecordedByUser)
                .Include(p => p.Items)
                    .ThenInclude(i => i.InventoryItem)
                        .ThenInclude(ii => ii!.Unit)
                .FirstOrDefaultAsync(p => p.PurchaseId == id && p.CompanyId == companyId.Value);

            if (purchase == null) return NotFound();
            return View(purchase);
        }

        // GET: Purchase/Returns
        [HttpGet]
        public async Task<IActionResult> Returns(
            bool data = false,
            string? search = null,
            int page = 1,
            int size = 20)
        {
            var (companyId, _) = await _inventory.GetAuthorizedContextAsync(User, "Admin", "Manager");
            if (companyId == null) return Forbid();

            if (!data && !Request.Query.ContainsKey("size"))
                return View();

            page = Math.Max(1, page);
            int[] allowedSizes = { 10, 20, 50, 100 };
            if (!allowedSizes.Contains(size)) size = 20;

            var query = _db.SupplierReturns
                .AsNoTracking()
                .Where(r => r.CompanyId == companyId.Value)
                .Include(r => r.Supplier)
                .Include(r => r.Purchase)
                .Include(r => r.CreatedByUser)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                string pattern = $"%{search.Trim()}%";
                query = query.Where(r =>
                    EF.Functions.ILike(r.ReturnNumber, pattern) ||
                    EF.Functions.ILike(r.Reason, pattern) ||
                    (r.Supplier != null && EF.Functions.ILike(r.Supplier.SupplierName, pattern)));
            }

            int totalRecords = await query.CountAsync();
            int lastPage = Math.Max(1, (int)Math.Ceiling(totalRecords / (double)size));
            page = Math.Clamp(page, 1, lastPage);

            var rows = await query
                .OrderByDescending(r => r.ReturnDate)
                .ThenByDescending(r => r.SupplierReturnId)
                .Skip((page - 1) * size)
                .Take(size)
                .Select(r => new
                {
                    supplierReturnId = r.SupplierReturnId,
                    returnNumber = r.ReturnNumber,
                    supplierName = r.Supplier != null ? r.Supplier.SupplierName : "Unknown",
                    purchaseNumber = r.Purchase != null ? r.Purchase.PurchaseNumber : "Direct",
                    itemCount = r.Items.Count,
                    totalAmount = r.TotalAmount,
                    reason = r.Reason,
                    returnDate = r.ReturnDate
                })
                .ToListAsync();

            return Json(new { last_page = lastPage, totalRecords, data = rows });
        }

        // GET: Purchase/CreateReturn
        [HttpGet]
        public async Task<IActionResult> CreateReturn(int? purchaseId = null)
        {
            var (companyId, _) = await _inventory.GetAuthorizedContextAsync(User, "Admin", "Manager");
            if (companyId == null) return Forbid();

            var model = new SupplierReturnCreateViewModel { PurchaseId = purchaseId };
            if (purchaseId.HasValue)
            {
                var po = await _db.Purchases.AsNoTracking()
                    .FirstOrDefaultAsync(p => p.PurchaseId == purchaseId.Value && p.CompanyId == companyId.Value);
                if (po != null) model.SupplierId = po.SupplierId;
            }

            await LoadReturnDropdownsAsync(companyId.Value, model);
            return View(model);
        }

        // POST: Purchase/CreateReturn
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateReturn(SupplierReturnCreateViewModel model)
        {
            var (companyId, userId) = await _inventory.GetAuthorizedContextAsync(User, "Admin", "Manager");
            if (companyId == null || userId == null) return Forbid();

            if (!ModelState.IsValid)
            {
                await LoadReturnDropdownsAsync(companyId.Value, model);
                return View(model);
            }

            var result = await _inventory.CreateSupplierReturnAsync(companyId.Value, userId.Value, model);
            if (!result.Succeeded)
            {
                ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Failed to create supplier return.");
                await LoadReturnDropdownsAsync(companyId.Value, model);
                return View(model);
            }

            TempData["SuccessMessage"] = "Supplier return recorded and inventory deducted.";
            return RedirectToAction(nameof(ReturnDetails), new { id = result.Value });
        }

        // GET: Purchase/ReturnDetails/5
        [HttpGet]
        public async Task<IActionResult> ReturnDetails(int id)
        {
            var (companyId, _) = await _inventory.GetAuthorizedContextAsync(User, "Admin", "Manager");
            if (companyId == null) return Forbid();

            var ret = await _db.SupplierReturns
                .AsNoTracking()
                .Include(r => r.Supplier)
                .Include(r => r.Purchase)
                .Include(r => r.CreatedByUser)
                .Include(r => r.Items)
                    .ThenInclude(i => i.InventoryItem)
                        .ThenInclude(ii => ii!.Unit)
                .FirstOrDefaultAsync(r => r.SupplierReturnId == id && r.CompanyId == companyId.Value);

            if (ret == null) return NotFound();
            return View(ret);
        }

        private async Task LoadPurchaseDropdownsAsync(int companyId, PurchaseCreateViewModel model)
        {
            model.Suppliers = await _db.Suppliers
                .AsNoTracking()
                .Where(s => s.CompanyId == companyId && s.IsActive)
                .OrderBy(s => s.SupplierName)
                .Select(s => new SelectListItem { Value = s.SupplierId.ToString(), Text = s.SupplierName })
                .ToListAsync();

            model.InventoryItems = await GetActiveItemsSelectListAsync(companyId);

            ViewBag.ItemCostMap = await _db.InventoryItems
                .AsNoTracking()
                .Where(i => i.CompanyId == companyId && i.IsActive)
                .ToDictionaryAsync(i => i.InventoryItemId, i => i.CostPrice);
        }

        private async Task LoadReturnDropdownsAsync(int companyId, SupplierReturnCreateViewModel model)
        {
            model.Suppliers = await _db.Suppliers
                .AsNoTracking()
                .Where(s => s.CompanyId == companyId)
                .OrderBy(s => s.SupplierName)
                .Select(s => new SelectListItem { Value = s.SupplierId.ToString(), Text = s.SupplierName })
                .ToListAsync();

            model.Purchases = await _db.Purchases
                .AsNoTracking()
                .Where(p => p.CompanyId == companyId)
                .Include(p => p.Supplier)
                .OrderByDescending(p => p.PurchaseDate)
                .Take(50)
                .Select(p => new SelectListItem
                {
                    Value = p.PurchaseId.ToString(),
                    Text = $"{p.PurchaseNumber} — {(p.Supplier != null ? p.Supplier.SupplierName : "Supplier")}"
                })
                .ToListAsync();

            model.InventoryItems = await GetActiveItemsSelectListAsync(companyId);

            ViewBag.ItemCostMap = await _db.InventoryItems
                .AsNoTracking()
                .Where(i => i.CompanyId == companyId && i.IsActive)
                .ToDictionaryAsync(i => i.InventoryItemId, i => i.CostPrice);
        }

        private Task<List<SelectListItem>> GetActiveItemsSelectListAsync(int companyId) =>
            _db.InventoryItems
                .AsNoTracking()
                .Where(i => i.CompanyId == companyId && i.IsActive)
                .OrderBy(i => i.ItemName)
                .Select(i => new SelectListItem
                {
                    Value = i.InventoryItemId.ToString(),
                    Text = $"{i.ItemName} ({i.SKU}) · On Hand: {i.QuantityOnHand:N2}"
                })
                .ToListAsync();
    }
}
