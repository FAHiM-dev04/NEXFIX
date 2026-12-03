using System.ComponentModel.DataAnnotations;

namespace NEXFIX.Models
{
    public class StockAdjustment
    {
        public int StockAdjustmentId { get; set; }

        public int CompanyId { get; set; }

        public int InventoryItemId { get; set; }

        [Required]
        [MaxLength(20)]
        public string AdjustmentType { get; set; } = "Increase";

        public decimal Quantity { get; set; }

        [Required]
        [MaxLength(150)]
        public string Reason { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? Notes { get; set; }

        public int AdjustedByUserId { get; set; }

        public DateTimeOffset AdjustedAt { get; set; } = DateTimeOffset.UtcNow;

        public Company? Company { get; set; }

        public InventoryItem? InventoryItem { get; set; }

        public User? AdjustedByUser { get; set; }
    }
}
