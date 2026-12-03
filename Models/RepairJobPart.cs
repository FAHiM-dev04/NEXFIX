using System.ComponentModel.DataAnnotations;

namespace NEXFIX.Models
{
    public class RepairJobPart
    {
        public int RepairJobPartId { get; set; }

        public int CompanyId { get; set; }

        public int RepairJobId { get; set; }

        public int InventoryItemId { get; set; }

        public decimal QuantityUsed { get; set; }

        public decimal UnitCost { get; set; }

        public decimal UnitSellingPrice { get; set; }

        public decimal LineTotal { get; set; }

        public int AddedByUserId { get; set; }

        public DateTimeOffset AddedAt { get; set; } = DateTimeOffset.UtcNow;

        [MaxLength(300)]
        public string? Notes { get; set; }

        public Company? Company { get; set; }

        public RepairJob? RepairJob { get; set; }

        public InventoryItem? InventoryItem { get; set; }

        public User? AddedByUser { get; set; }
    }
}
