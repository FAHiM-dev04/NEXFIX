using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NEXFIX.Data;
using NEXFIX.Models;
using NEXFIX.Services;
using NEXFIX.ViewModels;

namespace NEXFIX.Controllers
{
    [Authorize(Roles = "Admin,Manager")]
    public class SupplierController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly IInventoryService _inventory;

        public SupplierController(
            ApplicationDbContext db,
            IInventoryService inventory)
        {
            _db = db;
            _inventory = inventory;
        }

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

            var query = _db.Suppliers
                .AsNoTracking()
                .Where(s => s.CompanyId == companyId.Value);

            if (!string.IsNullOrWhiteSpace(search))
            {
                string pattern = $"%{search.Trim()}%";
                query = query.Where(s =>
                    EF.Functions.ILike(s.SupplierName, pattern) ||
                    EF.Functions.ILike(s.Phone, pattern) ||
                    (s.ContactPerson != null && EF.Functions.ILike(s.ContactPerson, pattern)) ||
                    (s.Email != null && EF.Functions.ILike(s.Email, pattern)));
            }

            int totalRecords = await query.CountAsync();
            int lastPage = Math.Max(1, (int)Math.Ceiling(totalRecords / (double)size));
            page = Math.Clamp(page, 1, lastPage);

            var rows = await query
                .OrderBy(s => s.SupplierName)
                .Skip((page - 1) * size)
                .Take(size)
                .Select(s => new
                {
                    supplierId = s.SupplierId,
                    supplierName = s.SupplierName,
                    contactPerson = s.ContactPerson,
                    phone = s.Phone,
                    email = s.Email,
                    isActive = s.IsActive,
                    purchaseCount = s.Purchases.Count,
                    totalPurchased = s.Purchases.Sum(p => (decimal?)p.TotalAmount) ?? 0m
                })
                .ToListAsync();

            return Json(new { last_page = lastPage, totalRecords, data = rows });
        }

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var (companyId, _) = await _inventory.GetAuthorizedContextAsync(User, "Admin", "Manager");
            if (companyId == null) return Forbid();
            return View(new SupplierFormViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(SupplierFormViewModel model)
        {
            var (companyId, _) = await _inventory.GetAuthorizedContextAsync(User, "Admin", "Manager");
            if (companyId == null) return Forbid();

            if (!ModelState.IsValid)
                return View(model);

            var supplier = new Supplier
            {
                CompanyId = companyId.Value,
                SupplierName = model.SupplierName.Trim(),
                ContactPerson = string.IsNullOrWhiteSpace(model.ContactPerson) ? null : model.ContactPerson.Trim(),
                Phone = model.Phone.Trim(),
                Email = string.IsNullOrWhiteSpace(model.Email) ? null : model.Email.Trim(),
                Address = string.IsNullOrWhiteSpace(model.Address) ? null : model.Address.Trim(),
                Notes = string.IsNullOrWhiteSpace(model.Notes) ? null : model.Notes.Trim(),
                IsActive = model.IsActive,
                CreatedAt = DateTimeOffset.UtcNow
            };

            _db.Suppliers.Add(supplier);
            await _db.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Supplier '{supplier.SupplierName}' added successfully.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var (companyId, _) = await _inventory.GetAuthorizedContextAsync(User, "Admin", "Manager");
            if (companyId == null) return Forbid();

            var supplier = await _db.Suppliers.AsNoTracking()
                .FirstOrDefaultAsync(s => s.SupplierId == id && s.CompanyId == companyId.Value);

            if (supplier == null) return NotFound();

            return View(new SupplierFormViewModel
            {
                SupplierId = supplier.SupplierId,
                SupplierName = supplier.SupplierName,
                ContactPerson = supplier.ContactPerson,
                Phone = supplier.Phone,
                Email = supplier.Email,
                Address = supplier.Address,
                Notes = supplier.Notes,
                IsActive = supplier.IsActive
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, SupplierFormViewModel model)
        {
            if (id != model.SupplierId) return BadRequest();

            var (companyId, _) = await _inventory.GetAuthorizedContextAsync(User, "Admin", "Manager");
            if (companyId == null) return Forbid();

            var supplier = await _db.Suppliers
                .FirstOrDefaultAsync(s => s.SupplierId == id && s.CompanyId == companyId.Value);

            if (supplier == null) return NotFound();
            if (!ModelState.IsValid) return View(model);

            supplier.SupplierName = model.SupplierName.Trim();
            supplier.ContactPerson = string.IsNullOrWhiteSpace(model.ContactPerson) ? null : model.ContactPerson.Trim();
            supplier.Phone = model.Phone.Trim();
            supplier.Email = string.IsNullOrWhiteSpace(model.Email) ? null : model.Email.Trim();
            supplier.Address = string.IsNullOrWhiteSpace(model.Address) ? null : model.Address.Trim();
            supplier.Notes = string.IsNullOrWhiteSpace(model.Notes) ? null : model.Notes.Trim();
            supplier.IsActive = model.IsActive;

            await _db.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Supplier '{supplier.SupplierName}' updated successfully.";
            return RedirectToAction(nameof(Details), new { id = supplier.SupplierId });
        }

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var (companyId, _) = await _inventory.GetAuthorizedContextAsync(User, "Admin", "Manager");
            if (companyId == null) return Forbid();

            var supplier = await _db.Suppliers
                .AsNoTracking()
                .Include(s => s.Purchases.OrderByDescending(p => p.PurchaseDate).Take(15))
                .Include(s => s.SupplierReturns.OrderByDescending(r => r.ReturnDate).Take(15))
                .FirstOrDefaultAsync(s => s.SupplierId == id && s.CompanyId == companyId.Value);

            if (supplier == null) return NotFound();
            return View(supplier);
        }
    }
}
