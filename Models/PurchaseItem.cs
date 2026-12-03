namespace NEXFIX.Models
{
    public class PurchaseItem
    {
        public int PurchaseItemId { get; set; }

        public int PurchaseId { get; set; }

        public int InventoryItemId { get; set; }

        public decimal Quantity { get; set; }

        public decimal UnitCost { get; set; }

        public decimal LineTotal { get; set; }

        public Purchase? Purchase { get; set; }

        public InventoryItem? InventoryItem { get; set; }
    }
}
