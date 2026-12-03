using System.ComponentModel.DataAnnotations;

namespace NEXFIX.Models
{
    public class InventoryItem
    {
        public int InventoryItemId { get; set; }

        public int CompanyId { get; set; }

        public int InventoryCategoryId { get; set; }

        public int InventoryUnitId { get; set; }

        [Required]
        [MaxLength(60)]
        public string SKU { get; set; } = string.Empty;

        [Required]
        [MaxLength(150)]
        public string ItemName { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? Brand { get; set; }

        [MaxLength(200)]
        public string? ModelCompatibility { get; set; }

        public decimal CostPrice { get; set; }

        public decimal SellingPrice { get; set; }

        public decimal QuantityOnHand { get; set; }

        public decimal ReorderLevel { get; set; }

        [MaxLength(100)]
        public string? Location { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

        public Company? Company { get; set; }

        public InventoryCategory? Category { get; set; }

        public InventoryUnit? Unit { get; set; }

        public ICollection<PurchaseItem> PurchaseItems { get; set; } = new List<PurchaseItem>();

        public ICollection<StockTransaction> StockTransactions { get; set; } = new List<StockTransaction>();

        public ICollection<StockAdjustment> StockAdjustments { get; set; } = new List<StockAdjustment>();

        public ICollection<RepairJobPart> RepairJobParts { get; set; } = new List<RepairJobPart>();

        public ICollection<SupplierReturnItem> SupplierReturnItems { get; set; } = new List<SupplierReturnItem>();
    }
}
