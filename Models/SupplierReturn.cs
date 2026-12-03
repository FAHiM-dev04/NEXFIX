using System.ComponentModel.DataAnnotations;

namespace NEXFIX.Models
{
    public class SupplierReturn
    {
        public int SupplierReturnId { get; set; }

        public int CompanyId { get; set; }

        public int SupplierId { get; set; }

        public int? PurchaseId { get; set; }

        [Required]
        [MaxLength(30)]
        public string ReturnNumber { get; set; } = string.Empty;

        public DateTimeOffset ReturnDate { get; set; } = DateTimeOffset.UtcNow;

        public decimal TotalAmount { get; set; }

        [Required]
        [MaxLength(300)]
        public string Reason { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? Notes { get; set; }

        public int CreatedByUserId { get; set; }

        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

        public Company? Company { get; set; }

        public Supplier? Supplier { get; set; }

        public Purchase? Purchase { get; set; }

        public User? CreatedByUser { get; set; }

        public ICollection<SupplierReturnItem> Items { get; set; } = new List<SupplierReturnItem>();
    }
}
