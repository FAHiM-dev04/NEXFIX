using System.ComponentModel.DataAnnotations;

namespace NEXFIX.Models
{
    public class Purchase
    {
        public int PurchaseId { get; set; }

        public int CompanyId { get; set; }

        public int SupplierId { get; set; }

        [Required]
        [MaxLength(30)]
        public string PurchaseNumber { get; set; } = string.Empty;

        [MaxLength(80)]
        public string? InvoiceNumber { get; set; }

        public DateTimeOffset PurchaseDate { get; set; } = DateTimeOffset.UtcNow;

        public decimal TotalAmount { get; set; }

        [Required]
        [MaxLength(30)]
        public string PaymentStatus { get; set; } = "Paid";

        [MaxLength(500)]
        public string? Notes { get; set; }

        public int RecordedByUserId { get; set; }

        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

        public Company? Company { get; set; }

        public Supplier? Supplier { get; set; }

        public User? RecordedByUser { get; set; }

        public ICollection<PurchaseItem> Items { get; set; } = new List<PurchaseItem>();
    }
}
