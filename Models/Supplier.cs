using System.ComponentModel.DataAnnotations;

namespace NEXFIX.Models
{
    public class Supplier
    {
        public int SupplierId { get; set; }

        public int CompanyId { get; set; }

        [Required]
        [MaxLength(150)]
        public string SupplierName { get; set; } = string.Empty;

        [MaxLength(150)]
        public string? ContactPerson { get; set; }

        [Required]
        [MaxLength(25)]
        public string Phone { get; set; } = string.Empty;

        [MaxLength(150)]
        public string? Email { get; set; }

        [MaxLength(500)]
        public string? Address { get; set; }

        [MaxLength(500)]
        public string? Notes { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

        public Company? Company { get; set; }

        public ICollection<Purchase> Purchases { get; set; } = new List<Purchase>();

        public ICollection<SupplierReturn> SupplierReturns { get; set; } = new List<SupplierReturn>();
    }
}
