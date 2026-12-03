using System.ComponentModel.DataAnnotations;

namespace NEXFIX.Models
{
    public class StockTransaction
    {
        public int StockTransactionId { get; set; }

        public int CompanyId { get; set; }

        public int InventoryItemId { get; set; }

        [Required]
        [MaxLength(30)]
        public string TransactionType { get; set; } = string.Empty;

        public decimal QuantityChange { get; set; }

        public decimal BalanceAfter { get; set; }

        public decimal UnitCost { get; set; }

        [MaxLength(40)]
        public string? ReferenceType { get; set; }

        public int? ReferenceId { get; set; }

        [MaxLength(60)]
        public string? ReferenceNumber { get; set; }

        [MaxLength(500)]
        public string? Notes { get; set; }

        public int PerformedByUserId { get; set; }

        public DateTimeOffset TransactionDate { get; set; } = DateTimeOffset.UtcNow;

        public Company? Company { get; set; }

        public InventoryItem? InventoryItem { get; set; }

        public User? PerformedByUser { get; set; }
    }
}
