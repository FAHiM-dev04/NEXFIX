using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using NEXFIX.Data;
using NEXFIX.Models;
using System.Security.Claims;
using System.Text.Json;

namespace NEXFIX.Controllers
{
    [Authorize(Roles = "Admin,Manager,Receptionist")]
    public class DeviceController : Controller
    {
        private readonly ApplicationDbContext _db;

        public DeviceController(ApplicationDbContext db)
        {
            _db = db;
        }

        // Get the active company of the logged-in user.
        private async Task<int?> GetActiveCompanyIdAsync()
        {
            var companyIdClaim = User.FindFirst("CompanyId")?.Value;

            if (!int.TryParse(companyIdClaim, out int companyId))
            {
                return null;
            }

            bool companyIsActive = await _db.Companies
                .AsNoTracking()
                .AnyAsync(c => c.CompanyId == companyId && c.IsActive);

            return companyIsActive ? companyId : null;
        }

        // GET: Device
        public async Task<IActionResult> Index(
            string? search,
            int page = 1,
            int? size = null,
            string? sorters = null)
        {
            var companyId = await GetActiveCompanyIdAsync();

            if (companyId == null)
            {
                return Forbid();
            }

            IQueryable<Device> devices = _db.Devices
                .AsNoTracking()
                .Where(d => d.Customer != null &&
                            d.Customer.CompanyId == companyId.Value);

            // Global search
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

            // Count filtered records before pagination.
            int totalRecords = await devices.CountAsync();

            // Server-side sorting
            devices = ApplyTabulatorSorting(devices, sorters);

            // Normal page request: render the view.
            if (size == null)
            {
                return View();
            }

            // Server-side pagination
            int pageSize = Math.Clamp(size.Value, 10, 100);

            int lastPage = Math.Max(
                1,
                (int)Math.Ceiling(totalRecords / (double)pageSize)
            );

            page = Math.Clamp(page, 1, lastPage);

            var data = await devices
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(d => new
                {
                    deviceId = d.DeviceId,
                    customerName = d.Customer != null
                        ? d.Customer.FullName
                        : "Unknown",
                    deviceType = d.DeviceType,
                    brand = d.Brand,
                    model = d.Model,
                    serialNumber = d.SerialNumber,
                    createdAt = d.CreatedAt
                })
                .ToListAsync();

            return Json(new
            {
                last_page = lastPage,
                data,
                totalRecords
            });
        }

        // Apply Tabulator remote sorting.
        private IQueryable<Device> ApplyTabulatorSorting(
            IQueryable<Device> query,
            string? sorters)
        {
            string field = "createdAt";
            string direction = "desc";

            if (!string.IsNullOrWhiteSpace(sorters))
            {
                try
                {
                    using JsonDocument document = JsonDocument.Parse(sorters);

                    JsonElement root = document.RootElement;

                    if (root.ValueKind == JsonValueKind.Array &&
                        root.GetArrayLength() > 0)
                    {
                        JsonElement firstSorter = root[0];

                        if (firstSorter.TryGetProperty("field", out JsonElement fieldElement))
                        {
                            field = fieldElement.GetString() ?? "createdAt";
                        }

                        if (firstSorter.TryGetProperty("dir", out JsonElement dirElement))
                        {
                            direction = dirElement.GetString() ?? "desc";
                        }
                    }
                }
                catch (JsonException)
                {
                    // Use default sorting if the sorter JSON is invalid.
                }
            }

            bool descending = direction.Equals(
                "desc",
                StringComparison.OrdinalIgnoreCase
            );

            IOrderedQueryable<Device> orderedQuery;

            switch (field)
            {
                case "deviceId":
                    orderedQuery = descending
                        ? query.OrderByDescending(d => d.DeviceId)
                        : query.OrderBy(d => d.DeviceId);
                    break;

                case "customerName":
                    orderedQuery = descending
                        ? query.OrderByDescending(d => d.Customer!.FullName)
                        : query.OrderBy(d => d.Customer!.FullName);
                    break;

                case "deviceType":
                    orderedQuery = descending
                        ? query.OrderByDescending(d => d.DeviceType)
                        : query.OrderBy(d => d.DeviceType);
                    break;

                case "brand":
                    orderedQuery = descending
                        ? query.OrderByDescending(d => d.Brand)
                        : query.OrderBy(d => d.Brand);
                    break;

                case "model":
                    orderedQuery = descending
                        ? query.OrderByDescending(d => d.Model)
                        : query.OrderBy(d => d.Model);
                    break;

                case "serialNumber":
                    orderedQuery = descending
                        ? query.OrderByDescending(d => d.SerialNumber)
                        : query.OrderBy(d => d.SerialNumber);
                    break;

                case "createdAt":
                default:
                    orderedQuery = descending
                        ? query.OrderByDescending(d => d.CreatedAt)
                        : query.OrderBy(d => d.CreatedAt);
                    break;
            }

            // Stable secondary sorting prevents records moving unpredictably
            // between pages when the primary sort values are identical.
            return orderedQuery.ThenByDescending(d => d.DeviceId);
        }

        // GET: Device/Create
        public async Task<IActionResult> Create()
        {
            var companyId = await GetActiveCompanyIdAsync();

            if (companyId == null)
            {
                return Forbid();
            }

            await LoadCustomersAsync(companyId.Value);

            return View();
        }

        // POST: Device/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Device device)
        {
            var companyId = await GetActiveCompanyIdAsync();

            if (companyId == null)
            {
                return Forbid();
            }

            ModelState.Remove(nameof(Device.Customer));
            ModelState.Remove(nameof(Device.DeviceId));
            ModelState.Remove(nameof(Device.CreatedAt));

            var customer = await _db.Customers
                .FirstOrDefaultAsync(c =>
                    c.CustomerId == device.CustomerId &&
                    c.CompanyId == companyId.Value &&
                    c.IsActive);

            if (customer == null)
            {
                ModelState.AddModelError(
                    nameof(device.CustomerId),
                    "Please select a valid active customer."
                );
            }

            if (!ModelState.IsValid)
            {
                await LoadCustomersAsync(companyId.Value, device.CustomerId);
                return View(device);
            }

            var newDevice = new Device
            {
                CustomerId = device.CustomerId,
                DeviceType = device.DeviceType,
                Brand = device.Brand,
                Model = device.Model,
                SerialNumber = device.SerialNumber,
                CreatedAt = DateTime.UtcNow
            };

            _db.Devices.Add(newDevice);
            await _db.SaveChangesAsync();

            TempData["Success"] = "Device registered successfully.";

            return RedirectToAction(nameof(Index));
        }

        // GET: Device/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var companyId = await GetActiveCompanyIdAsync();

            if (companyId == null)
            {
                return Forbid();
            }

            var device = await _db.Devices
                .AsNoTracking()
                .Include(d => d.Customer)
                .FirstOrDefaultAsync(d =>
                    d.DeviceId == id &&
                    d.Customer != null &&
                    d.Customer.CompanyId == companyId.Value);

            if (device == null)
            {
                return NotFound();
            }

            return View(device);
        }

        // GET: Device/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var companyId = await GetActiveCompanyIdAsync();

            if (companyId == null)
            {
                return Forbid();
            }

            var device = await _db.Devices
                .Include(d => d.Customer)
                .FirstOrDefaultAsync(d =>
                    d.DeviceId == id &&
                    d.Customer != null &&
                    d.Customer.CompanyId == companyId.Value);

            if (device == null)
            {
                return NotFound();
            }

            await LoadCustomersAsync(companyId.Value, device.CustomerId);

            return View(device);
        }

        // POST: Device/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Device device)
        {
            if (id != device.DeviceId)
            {
                return NotFound();
            }

            var companyId = await GetActiveCompanyIdAsync();

            if (companyId == null)
            {
                return Forbid();
            }

            var existingDevice = await _db.Devices
                .Include(d => d.Customer)
                .FirstOrDefaultAsync(d =>
                    d.DeviceId == id &&
                    d.Customer != null &&
                    d.Customer.CompanyId == companyId.Value);

            if (existingDevice == null)
            {
                return NotFound();
            }

            ModelState.Remove(nameof(Device.Customer));
            ModelState.Remove(nameof(Device.CreatedAt));

            var customer = await _db.Customers
                .FirstOrDefaultAsync(c =>
                    c.CustomerId == device.CustomerId &&
                    c.CompanyId == companyId.Value &&
                    c.IsActive);

            if (customer == null)
            {
                ModelState.AddModelError(
                    nameof(device.CustomerId),
                    "Please select a valid active customer."
                );
            }

            if (!ModelState.IsValid)
            {
                await LoadCustomersAsync(companyId.Value, device.CustomerId);
                return View(device);
            }

            existingDevice.CustomerId = device.CustomerId;
            existingDevice.DeviceType = device.DeviceType;
            existingDevice.Brand = device.Brand;
            existingDevice.Model = device.Model;
            existingDevice.SerialNumber = device.SerialNumber;

            await _db.SaveChangesAsync();

            TempData["Success"] = "Device updated successfully.";

            return RedirectToAction(nameof(Index));
        }

        // POST: Device/Delete/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var companyId = await GetActiveCompanyIdAsync();

            if (companyId == null)
            {
                return Forbid();
            }

            var device = await _db.Devices
                .Include(d => d.Customer)
                .FirstOrDefaultAsync(d =>
                    d.DeviceId == id &&
                    d.Customer != null &&
                    d.Customer.CompanyId == companyId.Value);

            if (device == null)
            {
                return NotFound();
            }

            try
            {
                _db.Devices.Remove(device);
                await _db.SaveChangesAsync();

                TempData["Success"] = "Device deleted successfully.";
            }
            catch (DbUpdateException)
            {
                TempData["Error"] =
                    "This device cannot be deleted because it is being used by another record.";
            }

            return RedirectToAction(nameof(Index));
        }

        // Load only active customers belonging to the current company.
        private async Task LoadCustomersAsync(
            int companyId,
            int? selectedCustomerId = null)
        {
            var customers = await _db.Customers
                .AsNoTracking()
                .Where(c =>
                    c.CompanyId == companyId &&
                    c.IsActive)
                .OrderBy(c => c.FullName)
                .ToListAsync();

            ViewBag.CustomerId = new SelectList(
                customers,
                "CustomerId",
                "FullName",
                selectedCustomerId
            );
        }
    }
}