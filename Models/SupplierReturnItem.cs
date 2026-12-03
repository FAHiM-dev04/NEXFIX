using System.ComponentModel.DataAnnotations;

namespace NEXFIX.Models
{
    public class SupplierReturnItem
    {
        public int SupplierReturnItemId { get; set; }

        public int SupplierReturnId { get; set; }

        public int InventoryItemId { get; set; }

        public decimal Quantity { get; set; }

        public decimal UnitCost { get; set; }

        public decimal LineTotal { get; set; }

        [MaxLength(200)]
        public string? Reason { get; set; }

        public SupplierReturn? SupplierReturn { get; set; }

        public InventoryItem? InventoryItem { get; set; }
    }
}
