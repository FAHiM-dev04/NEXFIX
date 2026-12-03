using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using NEXFIX.Data;
using NEXFIX.Models;
using NEXFIX.Services;
using NEXFIX.ViewModels;

namespace NEXFIX.Controllers
{
    [Authorize(Roles = "Admin,Manager")]
    public class InventoryController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly IInventoryService _inventory;

        public InventoryController(
            ApplicationDbContext db,
            IInventoryService inventory)
        {
            _db = db;
            _inventory = inventory;
        }

        // GET: Inventory
        [HttpGet]
        public async Task<IActionResult> Index(
            bool data = false,
            string? search = null,
            string? stockFilter = null,
            int? categoryId = null,
            int page = 1,
            int size = 20,
            string? sorters = null)
        {
            var (companyId, _) = await _inventory.GetAuthorizedContextAsync(User, "Admin", "Manager");
            if (companyId == null) return Forbid();

            await _inventory.EnsureDefaultSetupAsync(companyId.Value);

            if (!data && !Request.Query.ContainsKey("size"))
            {
                ViewBag.Categories = await _db.InventoryCategories
                    .AsNoTracking()
                    .Where(c => c.CompanyId == companyId.Value && c.IsActive)
                    .OrderBy(c => c.Name)
                    .Select(c => new SelectListItem { Value = c.InventoryCategoryId.ToString(), Text = c.Name })
                    .ToListAsync();

                return View();
            }

            page = Math.Max(1, page);
            int[] allowedSizes = { 10, 20, 50, 100 };
            if (!allowedSizes.Contains(size)) size = 20;

            var baseQuery = _db.InventoryItems
                .AsNoTracking()
                .Where(i => i.CompanyId == companyId.Value);

            int totalItems = await baseQuery.CountAsync();
            int lowStockCount = await baseQuery.CountAsync(i => i.IsActive && i.QuantityOnHand > 0 && i.QuantityOnHand <= i.ReorderLevel);
            int outOfStockCount = await baseQuery.CountAsync(i => i.IsActive && i.QuantityOnHand <= 0);
            decimal stockValuation = await baseQuery
                .Where(i => i.IsActive && i.QuantityOnHand > 0)
                .SumAsync(i => (decimal?)(i.QuantityOnHand * i.CostPrice)) ?? 0m;

            var query = baseQuery
                .Include(i => i.Category)
                .Include(i => i.Unit)
                .AsQueryable();

            if (categoryId.HasValue && categoryId.Value > 0)
            {
                query = query.Where(i => i.InventoryCategoryId == categoryId.Value);
            }

            if (string.Equals(stockFilter, "low", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(i => i.IsActive && i.QuantityOnHand > 0 && i.QuantityOnHand <= i.ReorderLevel);
            }
            else if (string.Equals(stockFilter, "out", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(i => i.IsActive && i.QuantityOnHand <= 0);
            }
            else if (string.Equals(stockFilter, "in", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(i => i.IsActive && i.QuantityOnHand > i.ReorderLevel);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                string pattern = $"%{search.Trim()}%";
                query = query.Where(i =>
                    EF.Functions.ILike(i.SKU, pattern) ||
                    EF.Functions.ILike(i.ItemName, pattern) ||
                    (i.Brand != null && EF.Functions.ILike(i.Brand, pattern)) ||
                    (i.ModelCompatibility != null && EF.Functions.ILike(i.ModelCompatibility, pattern)) ||
                    (i.Category != null && EF.Functions.ILike(i.Category.Name, pattern)));
            }

            int totalRecords = await query.CountAsync();
            int lastPage = Math.Max(1, (int)Math.Ceiling(totalRecords / (double)size));
            page = Math.Clamp(page, 1, lastPage);

            query = ApplyItemSorting(query, sorters);

            var items = await query
                .Skip((page - 1) * size)
                .Take(size)
                .Select(i => new
                {
                    inventoryItemId = i.InventoryItemId,
                    sku = i.SKU,
                    itemName = i.ItemName,
                    categoryName = i.Category != null ? i.Category.Name : "General",
                    unitAbbr = i.Unit != null ? i.Unit.Abbreviation : "pcs",
                    brand = i.Brand,
                    costPrice = i.CostPrice,
                    sellingPrice = i.SellingPrice,
                    quantityOnHand = i.QuantityOnHand,
                    reorderLevel = i.ReorderLevel,
                    location = i.Location,
                    isActive = i.IsActive
                })
                .ToListAsync();

            return Json(new
            {
                last_page = lastPage,
                totalRecords,
                summary = new
                {
                    totalItems,
                    lowStockCount,
                    outOfStockCount,
                    stockValuation
                },
                data = items
            });
        }

        // GET: Inventory/CreateItem
        [HttpGet]
        public async Task<IActionResult> CreateItem()
        {
            var (companyId, _) = await _inventory.GetAuthorizedContextAsync(User, "Admin", "Manager");
            if (companyId == null) return Forbid();

            await _inventory.EnsureDefaultSetupAsync(companyId.Value);

            var model = new InventoryItemFormViewModel();
            await LoadItemDropdownsAsync(companyId.Value, model);
            return View(model);
        }

        // POST: Inventory/CreateItem
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateItem(InventoryItemFormViewModel model)
        {
            var (companyId, userId) = await _inventory.GetAuthorizedContextAsync(User, "Admin", "Manager");
            if (companyId == null || userId == null) return Forbid();

            if (!ModelState.IsValid)
            {
                await LoadItemDropdownsAsync(companyId.Value, model);
                return View(model);
            }

            var result = await _inventory.CreateItemAsync(companyId.Value, userId.Value, model);
            if (!result.Succeeded)
            {
                ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to create inventory item.");
                await LoadItemDropdownsAsync(companyId.Value, model);
                return View(model);
            }

            TempData["SuccessMessage"] = $"Inventory item '{model.ItemName.Trim()}' created successfully.";
            return RedirectToAction(nameof(Index));
        }

        // GET: Inventory/EditItem/5
        [HttpGet]
        public async Task<IActionResult> EditItem(int id)
        {
            var (companyId, _) = await _inventory.GetAuthorizedContextAsync(User, "Admin", "Manager");
            if (companyId == null) return Forbid();

            var item = await _db.InventoryItems.AsNoTracking()
                .FirstOrDefaultAsync(i => i.InventoryItemId == id && i.CompanyId == companyId.Value);

            if (item == null) return NotFound();

            var model = new InventoryItemFormViewModel
            {
                InventoryItemId = item.InventoryItemId,
                SKU = item.SKU,
                ItemName = item.ItemName,
                InventoryCategoryId = item.InventoryCategoryId,
                InventoryUnitId = item.InventoryUnitId,
                Brand = item.Brand,
                ModelCompatibility = item.ModelCompatibility,
                CostPrice = item.CostPrice,
                SellingPrice = item.SellingPrice,
                InitialStock = item.QuantityOnHand,
                ReorderLevel = item.ReorderLevel,
                Location = item.Location,
                IsActive = item.IsActive
            };

            await LoadItemDropdownsAsync(companyId.Value, model);
            return View(model);
        }

        // POST: Inventory/EditItem/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditItem(int id, InventoryItemFormViewModel model)
        {
            if (id != model.InventoryItemId) return BadRequest();

            var (companyId, _) = await _inventory.GetAuthorizedContextAsync(User, "Admin", "Manager");
            if (companyId == null) return Forbid();

            var item = await _db.InventoryItems
                .FirstOrDefaultAsync(i => i.InventoryItemId == id && i.CompanyId == companyId.Value);

            if (item == null) return NotFound();

            var normalizedSku = model.SKU.Trim().ToUpperInvariant();
            bool duplicateSku = await _db.InventoryItems.AnyAsync(i =>
                i.CompanyId == companyId.Value &&
                i.SKU == normalizedSku &&
                i.InventoryItemId != id);

            if (duplicateSku)
                ModelState.AddModelError(nameof(model.SKU), $"SKU '{normalizedSku}' is already assigned to another item.");

            if (!ModelState.IsValid)
            {
                await LoadItemDropdownsAsync(companyId.Value, model);
                return View(model);
            }

            item.SKU = normalizedSku;
            item.ItemName = model.ItemName.Trim();
            item.InventoryCategoryId = model.InventoryCategoryId;
            item.InventoryUnitId = model.InventoryUnitId;
            item.Brand = string.IsNullOrWhiteSpace(model.Brand) ? null : model.Brand.Trim();
            item.ModelCompatibility = string.IsNullOrWhiteSpace(model.ModelCompatibility) ? null : model.ModelCompatibility.Trim();
            item.CostPrice = model.CostPrice;
            item.SellingPrice = model.SellingPrice;
            item.ReorderLevel = model.ReorderLevel;
            item.Location = string.IsNullOrWhiteSpace(model.Location) ? null : model.Location.Trim();
            item.IsActive = model.IsActive;

            await _db.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Item '{item.ItemName}' updated successfully.";
            return RedirectToAction(nameof(ItemDetails), new { id = item.InventoryItemId });
        }

        // GET: Inventory/ItemDetails/5
        [HttpGet]
        public async Task<IActionResult> ItemDetails(int id)
        {
            var (companyId, _) = await _inventory.GetAuthorizedContextAsync(User, "Admin", "Manager");
            if (companyId == null) return Forbid();

            var item = await _db.InventoryItems
                .AsNoTracking()
                .Include(i => i.Category)
                .Include(i => i.Unit)
                .FirstOrDefaultAsync(i => i.InventoryItemId == id && i.CompanyId == companyId.Value);

            if (item == null) return NotFound();

            ViewBag.RecentTransactions = await _db.StockTransactions
                .AsNoTracking()
                .Where(t => t.CompanyId == companyId.Value && t.InventoryItemId == id)
                .Include(t => t.PerformedByUser)
                .OrderByDescending(t => t.TransactionDate)
                .ThenByDescending(t => t.StockTransactionId)
                .Take(25)
                .ToListAsync();

            return View(item);
        }

        // GET: Inventory/Setup
        [HttpGet]
        public async Task<IActionResult> Setup()
        {
            var (companyId, _) = await _inventory.GetAuthorizedContextAsync(User, "Admin", "Manager");
            if (companyId == null) return Forbid();

            await _inventory.EnsureDefaultSetupAsync(companyId.Value);

            var model = new InventorySetupViewModel
            {
                Categories = await _db.InventoryCategories
                    .AsNoTracking()
                    .Include(c => c.Items)
                    .Where(c => c.CompanyId == companyId.Value)
                    .OrderBy(c => c.Name)
                    .ToListAsync(),
                Units = await _db.InventoryUnits
                    .AsNoTracking()
                    .Include(u => u.Items)
                    .Where(u => u.CompanyId == companyId.Value)
                    .OrderBy(u => u.Name)
                    .ToListAsync()
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateCategory(string name, string? description)
        {
            var (companyId, _) = await _inventory.GetAuthorizedContextAsync(User, "Admin", "Manager");
            if (companyId == null) return Forbid();

            if (string.IsNullOrWhiteSpace(name))
            {
                TempData["ErrorMessage"] = "Category name is required.";
                return RedirectToAction(nameof(Setup));
            }

            var trimmed = name.Trim();
            bool exists = await _db.InventoryCategories.AnyAsync(c =>
                c.CompanyId == companyId.Value && c.Name.ToLower() == trimmed.ToLower());

            if (exists)
            {
                TempData["ErrorMessage"] = $"Category '{trimmed}' already exists.";
                return RedirectToAction(nameof(Setup));
            }

            _db.InventoryCategories.Add(new InventoryCategory
            {
                CompanyId = companyId.Value,
                Name = trimmed,
                Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim()
            });

            await _db.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Category '{trimmed}' added.";
            return RedirectToAction(nameof(Setup));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleCategory(int id)
        {
            var (companyId, _) = await _inventory.GetAuthorizedContextAsync(User, "Admin", "Manager");
            if (companyId == null) return Forbid();

            var category = await _db.InventoryCategories.FirstOrDefaultAsync(c =>
                c.InventoryCategoryId == id && c.CompanyId == companyId.Value);

            if (category == null) return NotFound();

            category.IsActive = !category.IsActive;
            await _db.SaveChangesAsync();
            return RedirectToAction(nameof(Setup));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateUnit(string name, string abbreviation)
        {
            var (companyId, _) = await _inventory.GetAuthorizedContextAsync(User, "Admin", "Manager");
            if (companyId == null) return Forbid();

            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(abbreviation))
            {
                TempData["ErrorMessage"] = "Unit name and abbreviation are required.";
                return RedirectToAction(nameof(Setup));
            }

            var trimmedName = name.Trim();
            bool exists = await _db.InventoryUnits.AnyAsync(u =>
                u.CompanyId == companyId.Value && u.Name.ToLower() == trimmedName.ToLower());

            if (exists)
            {
                TempData["ErrorMessage"] = $"Unit '{trimmedName}' already exists.";
                return RedirectToAction(nameof(Setup));
            }

            _db.InventoryUnits.Add(new InventoryUnit
            {
                CompanyId = companyId.Value,
                Name = trimmedName,
                Abbreviation = abbreviation.Trim()
            });

            await _db.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Unit '{trimmedName}' added.";
            return RedirectToAction(nameof(Setup));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleUnit(int id)
        {
            var (companyId, _) = await _inventory.GetAuthorizedContextAsync(User, "Admin", "Manager");
            if (companyId == null) return Forbid();

            var unit = await _db.InventoryUnits.FirstOrDefaultAsync(u =>
                u.InventoryUnitId == id && u.CompanyId == companyId.Value);

            if (unit == null) return NotFound();

            unit.IsActive = !unit.IsActive;
            await _db.SaveChangesAsync();
            return RedirectToAction(nameof(Setup));
        }

        // GET: Inventory/Adjustments
        [HttpGet]
        public async Task<IActionResult> Adjustments(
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

            var query = _db.StockAdjustments
                .AsNoTracking()
                .Where(a => a.CompanyId == companyId.Value)
                .Include(a => a.InventoryItem)
                .Include(a => a.AdjustedByUser)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                string pattern = $"%{search.Trim()}%";
                query = query.Where(a =>
                    EF.Functions.ILike(a.Reason, pattern) ||
                    EF.Functions.ILike(a.AdjustmentType, pattern) ||
                    (a.InventoryItem != null &&
                        (EF.Functions.ILike(a.InventoryItem.ItemName, pattern) ||
                         EF.Functions.ILike(a.InventoryItem.SKU, pattern))));
            }

            int totalRecords = await query.CountAsync();
            int lastPage = Math.Max(1, (int)Math.Ceiling(totalRecords / (double)size));
            page = Math.Clamp(page, 1, lastPage);

            var rows = await query
                .OrderByDescending(a => a.AdjustedAt)
                .ThenByDescending(a => a.StockAdjustmentId)
                .Skip((page - 1) * size)
                .Take(size)
                .Select(a => new
                {
                    stockAdjustmentId = a.StockAdjustmentId,
                    inventoryItemId = a.InventoryItemId,
                    sku = a.InventoryItem != null ? a.InventoryItem.SKU : "",
                    itemName = a.InventoryItem != null ? a.InventoryItem.ItemName : "",
                    adjustmentType = a.AdjustmentType,
                    quantity = a.Quantity,
                    reason = a.Reason,
                    adjustedBy = a.AdjustedByUser != null ? a.AdjustedByUser.FullName : "System",
                    adjustedAt = a.AdjustedAt
                })
                .ToListAsync();

            return Json(new { last_page = lastPage, totalRecords, data = rows });
        }

        // GET: Inventory/CreateAdjustment
        [HttpGet]
        public async Task<IActionResult> CreateAdjustment(int? itemId = null)
        {
            var (companyId, _) = await _inventory.GetAuthorizedContextAsync(User, "Admin", "Manager");
            if (companyId == null) return Forbid();

            var model = new StockAdjustmentFormViewModel
            {
                InventoryItemId = itemId ?? 0,
                Items = await GetActiveItemSelectListAsync(companyId.Value)
            };

            return View(model);
        }

        // POST: Inventory/CreateAdjustment
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateAdjustment(StockAdjustmentFormViewModel model)
        {
            var (companyId, userId) = await _inventory.GetAuthorizedContextAsync(User, "Admin", "Manager");
            if (companyId == null || userId == null) return Forbid();

            if (!ModelState.IsValid)
            {
                model.Items = await GetActiveItemSelectListAsync(companyId.Value);
                return View(model);
            }

            var result = await _inventory.RecordAdjustmentAsync(companyId.Value, userId.Value, model);
            if (!result.Succeeded)
            {
                ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Adjustment failed.");
                model.Items = await GetActiveItemSelectListAsync(companyId.Value);
                return View(model);
            }

            TempData["SuccessMessage"] = "Stock adjustment saved and ledger updated.";
            return RedirectToAction(nameof(Adjustments));
        }

        // GET: Inventory/Transactions
        [HttpGet]
        public async Task<IActionResult> Transactions(
            bool data = false,
            string? search = null,
            string? typeFilter = null,
            int page = 1,
            int size = 25)
        {
            var (companyId, _) = await _inventory.GetAuthorizedContextAsync(User, "Admin", "Manager");
            if (companyId == null) return Forbid();

            if (!data && !Request.Query.ContainsKey("size"))
                return View();

            page = Math.Max(1, page);
            int[] allowedSizes = { 10, 25, 50, 100 };
            if (!allowedSizes.Contains(size)) size = 25;

            var query = _db.StockTransactions
                .AsNoTracking()
                .Where(t => t.CompanyId == companyId.Value)
                .Include(t => t.InventoryItem)
                .Include(t => t.PerformedByUser)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(typeFilter))
            {
                query = query.Where(t => t.TransactionType == typeFilter);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                string pattern = $"%{search.Trim()}%";
                query = query.Where(t =>
                    EF.Functions.ILike(t.TransactionType, pattern) ||
                    (t.ReferenceNumber != null && EF.Functions.ILike(t.ReferenceNumber, pattern)) ||
                    (t.Notes != null && EF.Functions.ILike(t.Notes, pattern)) ||
                    (t.InventoryItem != null &&
                        (EF.Functions.ILike(t.InventoryItem.ItemName, pattern) ||
                         EF.Functions.ILike(t.InventoryItem.SKU, pattern))));
            }

            int totalRecords = await query.CountAsync();
            int lastPage = Math.Max(1, (int)Math.Ceiling(totalRecords / (double)size));
            page = Math.Clamp(page, 1, lastPage);

            var rows = await query
                .OrderByDescending(t => t.TransactionDate)
                .ThenByDescending(t => t.StockTransactionId)
                .Skip((page - 1) * size)
                .Take(size)
                .Select(t => new
                {
                    stockTransactionId = t.StockTransactionId,
                    inventoryItemId = t.InventoryItemId,
                    sku = t.InventoryItem != null ? t.InventoryItem.SKU : "",
                    itemName = t.InventoryItem != null ? t.InventoryItem.ItemName : "",
                    transactionType = t.TransactionType,
                    quantityChange = t.QuantityChange,
                    balanceAfter = t.BalanceAfter,
                    unitCost = t.UnitCost,
                    referenceNumber = t.ReferenceNumber,
                    notes = t.Notes,
                    performedBy = t.PerformedByUser != null ? t.PerformedByUser.FullName : "System",
                    transactionDate = t.TransactionDate
                })
                .ToListAsync();

            return Json(new { last_page = lastPage, totalRecords, data = rows });
        }

        private async Task LoadItemDropdownsAsync(int companyId, InventoryItemFormViewModel model)
        {
            model.Categories = await _db.InventoryCategories
                .AsNoTracking()
                .Where(c => c.CompanyId == companyId && c.IsActive)
                .OrderBy(c => c.Name)
                .Select(c => new SelectListItem { Value = c.InventoryCategoryId.ToString(), Text = c.Name })
                .ToListAsync();

            model.Units = await _db.InventoryUnits
                .AsNoTracking()
                .Where(u => u.CompanyId == companyId && u.IsActive)
                .OrderBy(u => u.Name)
                .Select(u => new SelectListItem { Value = u.InventoryUnitId.ToString(), Text = $"{u.Name} ({u.Abbreviation})" })
                .ToListAsync();
        }

        private Task<List<SelectListItem>> GetActiveItemSelectListAsync(int companyId) =>
            _db.InventoryItems
                .AsNoTracking()
                .Where(i => i.CompanyId == companyId && i.IsActive)
                .OrderBy(i => i.ItemName)
                .Select(i => new SelectListItem
                {
                    Value = i.InventoryItemId.ToString(),
                    Text = $"{i.ItemName} ({i.SKU}) · Stock: {i.QuantityOnHand:N2}"
                })
                .ToListAsync();

        private static IQueryable<InventoryItem> ApplyItemSorting(IQueryable<InventoryItem> query, string? sorters)
        {
            string? field = null;
            string? dir = null;

            if (!string.IsNullOrWhiteSpace(sorters))
            {
                try
                {
                    using var doc = JsonDocument.Parse(sorters);
                    if (doc.RootElement.ValueKind == JsonValueKind.Array && doc.RootElement.GetArrayLength() > 0)
                    {
                        var first = doc.RootElement[0];
                        if (first.TryGetProperty("field", out var f)) field = f.GetString();
                        if (first.TryGetProperty("dir", out var d)) dir = d.GetString();
                    }
                }
                catch (JsonException) { }
            }

            bool desc = string.Equals(dir, "desc", StringComparison.OrdinalIgnoreCase);

            return field switch
            {
                "sku" => desc ? query.OrderByDescending(i => i.SKU) : query.OrderBy(i => i.SKU),
                "itemName" => desc ? query.OrderByDescending(i => i.ItemName) : query.OrderBy(i => i.ItemName),
                "quantityOnHand" => desc ? query.OrderByDescending(i => i.QuantityOnHand) : query.OrderBy(i => i.QuantityOnHand),
                "costPrice" => desc ? query.OrderByDescending(i => i.CostPrice) : query.OrderBy(i => i.CostPrice),
                "sellingPrice" => desc ? query.OrderByDescending(i => i.SellingPrice) : query.OrderBy(i => i.SellingPrice),
                _ => query.OrderBy(i => i.ItemName)
            };
        }
    }
}
