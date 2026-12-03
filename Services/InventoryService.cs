using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NEXFIX.Data;
using NEXFIX.Models;
using NEXFIX.ViewModels;

namespace NEXFIX.Services
{
    /// <summary>
    /// Coordinates multi-tenant stock mutations and ledger entries atomically.
    /// </summary>
    public class InventoryService : IInventoryService
    {
        private readonly ApplicationDbContext _db;

        public InventoryService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<(int? CompanyId, int? UserId)> GetAuthorizedContextAsync(
            ClaimsPrincipal user,
            params string[] allowedRoles)
        {
            var companyClaim = user.FindFirstValue("CompanyId");
            var userClaim = user.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!int.TryParse(companyClaim, out int companyId) ||
                !int.TryParse(userClaim, out int userId))
            {
                return (null, null);
            }

            var dbUser = await _db.Users
                .AsNoTracking()
                .Include(u => u.Role)
                .FirstOrDefaultAsync(u =>
                    u.UserId == userId &&
                    u.CompanyId == companyId &&
                    u.IsActive);

            if (dbUser?.Role == null)
                return (null, null);

            if (allowedRoles.Length > 0 && !allowedRoles.Contains(dbUser.Role.RoleName))
                return (null, null);

            bool activeCompany = await _db.Companies.AnyAsync(c =>
                c.CompanyId == companyId && c.IsActive);

            return activeCompany ? (companyId, userId) : (null, null);
        }

        public async Task EnsureDefaultSetupAsync(int companyId)
        {
            bool hasCategories = await _db.InventoryCategories
                .AnyAsync(c => c.CompanyId == companyId);

            bool hasUnits = await _db.InventoryUnits
                .AnyAsync(u => u.CompanyId == companyId);

            if (!hasCategories)
            {
                _db.InventoryCategories.AddRange(
                    new InventoryCategory { CompanyId = companyId, Name = "Screens & Displays", Description = "LCD, OLED, and touch digitizer assemblies" },
                    new InventoryCategory { CompanyId = companyId, Name = "Batteries", Description = "Replacement internal & external battery packs" },
                    new InventoryCategory { CompanyId = companyId, Name = "Charging & Ports", Description = "USB-C, DC jacks, flex cables, adapters" },
                    new InventoryCategory { CompanyId = companyId, Name = "ICs & Motherboards", Description = "Chips, SMD components, board spares" },
                    new InventoryCategory { CompanyId = companyId, Name = "Tools & Consumables", Description = "Thermal paste, adhesives, solder wire" }
                );
            }

            if (!hasUnits)
            {
                _db.InventoryUnits.AddRange(
                    new InventoryUnit { CompanyId = companyId, Name = "Piece", Abbreviation = "pcs" },
                    new InventoryUnit { CompanyId = companyId, Name = "Set", Abbreviation = "set" },
                    new InventoryUnit { CompanyId = companyId, Name = "Box", Abbreviation = "box" },
                    new InventoryUnit { CompanyId = companyId, Name = "Pack", Abbreviation = "pk" }
                );
            }

            if (!hasCategories || !hasUnits)
            {
                await _db.SaveChangesAsync();
            }
        }

        public async Task<InventoryOperationResult> CreateItemAsync(
            int companyId,
            int userId,
            InventoryItemFormViewModel model)
        {
            var sku = model.SKU.Trim().ToUpperInvariant();

            bool duplicateSku = await _db.InventoryItems.AnyAsync(i =>
                i.CompanyId == companyId && i.SKU == sku);

            if (duplicateSku)
                return InventoryOperationResult.Fail($"SKU '{sku}' already exists in your inventory.");

            bool validCategory = await _db.InventoryCategories.AnyAsync(c =>
                c.InventoryCategoryId == model.InventoryCategoryId &&
                c.CompanyId == companyId &&
                c.IsActive);

            bool validUnit = await _db.InventoryUnits.AnyAsync(u =>
                u.InventoryUnitId == model.InventoryUnitId &&
                u.CompanyId == companyId &&
                u.IsActive);

            if (!validCategory || !validUnit)
                return InventoryOperationResult.Fail("Please select a valid active category and unit.");

            await using var tx = await _db.Database.BeginTransactionAsync();

            var item = new InventoryItem
            {
                CompanyId = companyId,
                InventoryCategoryId = model.InventoryCategoryId,
                InventoryUnitId = model.InventoryUnitId,
                SKU = sku,
                ItemName = model.ItemName.Trim(),
                Brand = TrimOrNull(model.Brand),
                ModelCompatibility = TrimOrNull(model.ModelCompatibility),
                CostPrice = model.CostPrice,
                SellingPrice = model.SellingPrice,
                QuantityOnHand = model.InitialStock,
                ReorderLevel = model.ReorderLevel,
                Location = TrimOrNull(model.Location),
                IsActive = model.IsActive,
                CreatedAt = DateTimeOffset.UtcNow
            };

            _db.InventoryItems.Add(item);
            await _db.SaveChangesAsync();

            if (model.InitialStock > 0)
            {
                _db.StockTransactions.Add(new StockTransaction
                {
                    CompanyId = companyId,
                    InventoryItemId = item.InventoryItemId,
                    TransactionType = "Adjustment",
                    QuantityChange = model.InitialStock,
                    BalanceAfter = model.InitialStock,
                    UnitCost = model.CostPrice,
                    ReferenceType = "OpeningStock",
                    ReferenceId = item.InventoryItemId,
                    ReferenceNumber = item.SKU,
                    Notes = "Initial opening stock recorded on item creation.",
                    PerformedByUserId = userId,
                    TransactionDate = DateTimeOffset.UtcNow
                });

                await _db.SaveChangesAsync();
            }

            await tx.CommitAsync();
            return InventoryOperationResult.Ok();
        }

        public async Task<InventoryOperationResult> RecordAdjustmentAsync(
            int companyId,
            int userId,
            StockAdjustmentFormViewModel model)
        {
            if (model.Quantity <= 0)
                return InventoryOperationResult.Fail("Adjustment quantity must be greater than zero.");

            var isDecrease = string.Equals(model.AdjustmentType, "Decrease", StringComparison.OrdinalIgnoreCase);

            await using var tx = await _db.Database.BeginTransactionAsync();

            var item = await _db.InventoryItems.FirstOrDefaultAsync(i =>
                i.InventoryItemId == model.InventoryItemId &&
                i.CompanyId == companyId);

            if (item == null)
                return InventoryOperationResult.Fail("Inventory item was not found.");

            if (isDecrease && item.QuantityOnHand < model.Quantity)
            {
                return InventoryOperationResult.Fail(
                    $"Insufficient stock on hand ({item.QuantityOnHand:N2}) to decrease by {model.Quantity:N2}.");
            }

            decimal delta = isDecrease ? -model.Quantity : model.Quantity;
            item.QuantityOnHand += delta;

            var adjustment = new StockAdjustment
            {
                CompanyId = companyId,
                InventoryItemId = item.InventoryItemId,
                AdjustmentType = isDecrease ? "Decrease" : "Increase",
                Quantity = model.Quantity,
                Reason = model.Reason.Trim(),
                Notes = TrimOrNull(model.Notes),
                AdjustedByUserId = userId,
                AdjustedAt = DateTimeOffset.UtcNow
            };

            _db.StockAdjustments.Add(adjustment);
            await _db.SaveChangesAsync();

            _db.StockTransactions.Add(new StockTransaction
            {
                CompanyId = companyId,
                InventoryItemId = item.InventoryItemId,
                TransactionType = "Adjustment",
                QuantityChange = delta,
                BalanceAfter = item.QuantityOnHand,
                UnitCost = item.CostPrice,
                ReferenceType = "StockAdjustment",
                ReferenceId = adjustment.StockAdjustmentId,
                ReferenceNumber = $"ADJ-{adjustment.StockAdjustmentId:D5}",
                Notes = model.Reason.Trim(),
                PerformedByUserId = userId,
                TransactionDate = adjustment.AdjustedAt
            });

            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            return InventoryOperationResult.Ok();
        }

        public async Task<InventoryOperationResult<int>> CreatePurchaseAsync(
            int companyId,
            int userId,
            PurchaseCreateViewModel model)
        {
            var validLines = model.Items
                .Where(l => l.InventoryItemId > 0 && l.Quantity > 0)
                .ToList();

            if (validLines.Count == 0)
                return InventoryOperationResult<int>.Fail("Add at least one item line with quantity greater than zero.");

            bool validSupplier = await _db.Suppliers.AnyAsync(s =>
                s.SupplierId == model.SupplierId &&
                s.CompanyId == companyId &&
                s.IsActive);

            if (!validSupplier)
                return InventoryOperationResult<int>.Fail("Please select a valid active supplier.");

            var itemIds = validLines.Select(l => l.InventoryItemId).Distinct().ToList();
            var dbItems = await _db.InventoryItems
                .Where(i => i.CompanyId == companyId && itemIds.Contains(i.InventoryItemId))
                .ToDictionaryAsync(i => i.InventoryItemId);

            if (dbItems.Count != itemIds.Count)
                return InventoryOperationResult<int>.Fail("One or more selected inventory items are invalid.");

            await using var tx = await _db.Database.BeginTransactionAsync();

            string purchaseNumber = await GenerateNumberAsync(
                "PO",
                prefix => _db.Purchases.Where(p => p.CompanyId == companyId && p.PurchaseNumber.StartsWith(prefix)).CountAsync());

            var purchaseDateUtc = model.PurchaseDate.Kind == DateTimeKind.Unspecified
                ? new DateTimeOffset(DateTime.SpecifyKind(model.PurchaseDate, DateTimeKind.Local)).ToUniversalTime()
                : model.PurchaseDate.ToUniversalTime();

            var purchase = new Purchase
            {
                CompanyId = companyId,
                SupplierId = model.SupplierId,
                PurchaseNumber = purchaseNumber,
                InvoiceNumber = TrimOrNull(model.InvoiceNumber),
                PurchaseDate = purchaseDateUtc,
                PaymentStatus = model.PaymentStatus,
                Notes = TrimOrNull(model.Notes),
                RecordedByUserId = userId,
                CreatedAt = DateTimeOffset.UtcNow
            };

            decimal totalAmount = 0m;
            foreach (var line in validLines)
            {
                decimal lineTotal = Math.Round(line.Quantity * line.UnitCost, 2);
                totalAmount += lineTotal;

                purchase.Items.Add(new PurchaseItem
                {
                    InventoryItemId = line.InventoryItemId,
                    Quantity = line.Quantity,
                    UnitCost = line.UnitCost,
                    LineTotal = lineTotal
                });
            }

            purchase.TotalAmount = totalAmount;
            _db.Purchases.Add(purchase);
            await _db.SaveChangesAsync();

            foreach (var line in validLines)
            {
                var item = dbItems[line.InventoryItemId];
                item.QuantityOnHand += line.Quantity;
                if (line.UnitCost > 0)
                    item.CostPrice = line.UnitCost;

                _db.StockTransactions.Add(new StockTransaction
                {
                    CompanyId = companyId,
                    InventoryItemId = item.InventoryItemId,
                    TransactionType = "Purchase",
                    QuantityChange = line.Quantity,
                    BalanceAfter = item.QuantityOnHand,
                    UnitCost = line.UnitCost,
                    ReferenceType = "Purchase",
                    ReferenceId = purchase.PurchaseId,
                    ReferenceNumber = purchase.PurchaseNumber,
                    Notes = string.IsNullOrWhiteSpace(purchase.InvoiceNumber)
                        ? $"Purchased via {purchase.PurchaseNumber}"
                        : $"PO {purchase.PurchaseNumber} · Inv {purchase.InvoiceNumber}",
                    PerformedByUserId = userId,
                    TransactionDate = purchaseDateUtc
                });
            }

            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            return InventoryOperationResult<int>.Ok(purchase.PurchaseId);
        }

        public async Task<InventoryOperationResult<int>> CreateSupplierReturnAsync(
            int companyId,
            int userId,
            SupplierReturnCreateViewModel model)
        {
            var validLines = model.Items
                .Where(l => l.InventoryItemId > 0 && l.Quantity > 0)
                .ToList();

            if (validLines.Count == 0)
                return InventoryOperationResult<int>.Fail("Add at least one item line to return.");

            bool validSupplier = await _db.Suppliers.AnyAsync(s =>
                s.SupplierId == model.SupplierId && s.CompanyId == companyId);

            if (!validSupplier)
                return InventoryOperationResult<int>.Fail("Please select a valid supplier.");

            if (model.PurchaseId.HasValue)
            {
                bool validPo = await _db.Purchases.AnyAsync(p =>
                    p.PurchaseId == model.PurchaseId.Value &&
                    p.CompanyId == companyId &&
                    p.SupplierId == model.SupplierId);

                if (!validPo)
                    return InventoryOperationResult<int>.Fail("Selected purchase order does not match this supplier.");
            }

            var itemIds = validLines.Select(l => l.InventoryItemId).Distinct().ToList();
            var dbItems = await _db.InventoryItems
                .Where(i => i.CompanyId == companyId && itemIds.Contains(i.InventoryItemId))
                .ToDictionaryAsync(i => i.InventoryItemId);

            if (dbItems.Count != itemIds.Count)
                return InventoryOperationResult<int>.Fail("One or more selected inventory items are invalid.");

            // Check aggregated quantities per item against available stock.
            foreach (var grp in validLines.GroupBy(l => l.InventoryItemId))
            {
                var item = dbItems[grp.Key];
                var requested = grp.Sum(x => x.Quantity);
                if (item.QuantityOnHand < requested)
                {
                    return InventoryOperationResult<int>.Fail(
                        $"Insufficient stock on hand for '{item.ItemName}' ({item.QuantityOnHand:N2} available, {requested:N2} requested).");
                }
            }

            await using var tx = await _db.Database.BeginTransactionAsync();

            string returnNumber = await GenerateNumberAsync(
                "RET",
                prefix => _db.SupplierReturns.Where(r => r.CompanyId == companyId && r.ReturnNumber.StartsWith(prefix)).CountAsync());

            var returnDateUtc = model.ReturnDate.Kind == DateTimeKind.Unspecified
                ? new DateTimeOffset(DateTime.SpecifyKind(model.ReturnDate, DateTimeKind.Local)).ToUniversalTime()
                : model.ReturnDate.ToUniversalTime();

            var supplierReturn = new SupplierReturn
            {
                CompanyId = companyId,
                SupplierId = model.SupplierId,
                PurchaseId = model.PurchaseId,
                ReturnNumber = returnNumber,
                ReturnDate = returnDateUtc,
                Reason = model.Reason.Trim(),
                Notes = TrimOrNull(model.Notes),
                CreatedByUserId = userId,
                CreatedAt = DateTimeOffset.UtcNow
            };

            decimal totalAmount = 0m;
            foreach (var line in validLines)
            {
                decimal lineTotal = Math.Round(line.Quantity * line.UnitCost, 2);
                totalAmount += lineTotal;

                supplierReturn.Items.Add(new SupplierReturnItem
                {
                    InventoryItemId = line.InventoryItemId,
                    Quantity = line.Quantity,
                    UnitCost = line.UnitCost,
                    LineTotal = lineTotal,
                    Reason = TrimOrNull(line.Reason)
                });
            }

            supplierReturn.TotalAmount = totalAmount;
            _db.SupplierReturns.Add(supplierReturn);
            await _db.SaveChangesAsync();

            foreach (var line in validLines)
            {
                var item = dbItems[line.InventoryItemId];
                item.QuantityOnHand -= line.Quantity;

                _db.StockTransactions.Add(new StockTransaction
                {
                    CompanyId = companyId,
                    InventoryItemId = item.InventoryItemId,
                    TransactionType = "SupplierReturn",
                    QuantityChange = -line.Quantity,
                    BalanceAfter = item.QuantityOnHand,
                    UnitCost = line.UnitCost,
                    ReferenceType = "SupplierReturn",
                    ReferenceId = supplierReturn.SupplierReturnId,
                    ReferenceNumber = supplierReturn.ReturnNumber,
                    Notes = line.Reason ?? supplierReturn.Reason,
                    PerformedByUserId = userId,
                    TransactionDate = returnDateUtc
                });
            }

            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            return InventoryOperationResult<int>.Ok(supplierReturn.SupplierReturnId);
        }

        public async Task<InventoryOperationResult> AddRepairJobPartAsync(
            int companyId,
            int userId,
            bool isTechnicianOnly,
            int repairJobId,
            int inventoryItemId,
            decimal quantityUsed,
            string? notes)
        {
            if (quantityUsed <= 0)
                return InventoryOperationResult.Fail("Part quantity must be greater than zero.");

            await using var tx = await _db.Database.BeginTransactionAsync();

            var job = await _db.RepairJobs.FirstOrDefaultAsync(r =>
                r.RepairJobId == repairJobId && r.CompanyId == companyId);

            if (job == null)
                return InventoryOperationResult.Fail("Repair job not found.");

            if (isTechnicianOnly && job.AssignedTechnicianId != userId)
                return InventoryOperationResult.Fail("You can only allocate parts to your assigned repair jobs.");

            if (job.Status == "Delivered" || job.Status == "Cancelled")
                return InventoryOperationResult.Fail($"Cannot add parts to a {job.Status} repair job.");

            var item = await _db.InventoryItems.FirstOrDefaultAsync(i =>
                i.InventoryItemId == inventoryItemId && i.CompanyId == companyId && i.IsActive);

            if (item == null)
                return InventoryOperationResult.Fail("Selected spare part was not found or is inactive.");

            if (item.QuantityOnHand < quantityUsed)
            {
                return InventoryOperationResult.Fail(
                    $"Insufficient stock for '{item.ItemName}'. Available: {item.QuantityOnHand:N2}.");
            }

            item.QuantityOnHand -= quantityUsed;
            decimal lineTotal = Math.Round(quantityUsed * item.SellingPrice, 2);

            var part = new RepairJobPart
            {
                CompanyId = companyId,
                RepairJobId = job.RepairJobId,
                InventoryItemId = item.InventoryItemId,
                QuantityUsed = quantityUsed,
                UnitCost = item.CostPrice,
                UnitSellingPrice = item.SellingPrice,
                LineTotal = lineTotal,
                AddedByUserId = userId,
                AddedAt = DateTimeOffset.UtcNow,
                Notes = TrimOrNull(notes)
            };

            _db.RepairJobParts.Add(part);
            await _db.SaveChangesAsync();

            _db.StockTransactions.Add(new StockTransaction
            {
                CompanyId = companyId,
                InventoryItemId = item.InventoryItemId,
                TransactionType = "RepairUsage",
                QuantityChange = -quantityUsed,
                BalanceAfter = item.QuantityOnHand,
                UnitCost = item.CostPrice,
                ReferenceType = "RepairJob",
                ReferenceId = job.RepairJobId,
                ReferenceNumber = job.JobNumber,
                Notes = $"Issued to job {job.JobNumber}",
                PerformedByUserId = userId,
                TransactionDate = part.AddedAt
            });

            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            return InventoryOperationResult.Ok();
        }

        public async Task<InventoryOperationResult> RemoveRepairJobPartAsync(
            int companyId,
            int userId,
            bool isTechnicianOnly,
            int repairJobPartId)
        {
            await using var tx = await _db.Database.BeginTransactionAsync();

            var part = await _db.RepairJobParts
                .Include(p => p.RepairJob)
                .Include(p => p.InventoryItem)
                .FirstOrDefaultAsync(p =>
                    p.RepairJobPartId == repairJobPartId && p.CompanyId == companyId);

            if (part?.RepairJob == null || part.InventoryItem == null)
                return InventoryOperationResult.Fail("Part allocation not found.");

            if (isTechnicianOnly && part.RepairJob.AssignedTechnicianId != userId)
                return InventoryOperationResult.Fail("You can only remove parts from your assigned repair jobs.");

            if (part.RepairJob.Status == "Delivered" || part.RepairJob.Status == "Cancelled")
                return InventoryOperationResult.Fail($"Cannot modify parts on a {part.RepairJob.Status} repair job.");

            part.InventoryItem.QuantityOnHand += part.QuantityUsed;

            _db.StockTransactions.Add(new StockTransaction
            {
                CompanyId = companyId,
                InventoryItemId = part.InventoryItemId,
                TransactionType = "RepairReversal",
                QuantityChange = part.QuantityUsed,
                BalanceAfter = part.InventoryItem.QuantityOnHand,
                UnitCost = part.UnitCost,
                ReferenceType = "RepairJob",
                ReferenceId = part.RepairJobId,
                ReferenceNumber = part.RepairJob.JobNumber,
                Notes = $"Returned unused part from job {part.RepairJob.JobNumber}",
                PerformedByUserId = userId,
                TransactionDate = DateTimeOffset.UtcNow
            });

            _db.RepairJobParts.Remove(part);
            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            return InventoryOperationResult.Ok();
        }

        private async Task<string> GenerateNumberAsync(
            string tag,
            Func<string, Task<int>> countByPrefix)
        {
            var datePart = DateTimeOffset.UtcNow.ToString("yyyyMMdd");
            var prefix = $"{tag}-{datePart}-";
            var existing = await countByPrefix(prefix);
            return $"{prefix}{existing + 1:D4}";
        }

        private static string? TrimOrNull(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
