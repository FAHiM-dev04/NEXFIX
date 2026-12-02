
using System.ComponentModel.DataAnnotations;

namespace NEXFIX.Models
{
    public class Customer
    {
        public int CustomerId { get; set; }

        // Company that owns this customer
        public int CompanyId { get; set; }

        [Required]
        [MaxLength(150)]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [MaxLength(20)]
        public string Phone { get; set; } = string.Empty;

        [MaxLength(150)]
        public string? Email { get; set; }

        [MaxLength(500)]
        public string? Address { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTimeOffset CreatedAt { get; set; }
            = DateTimeOffset.UtcNow;

        // Navigation properties
        public Company? Company { get; set; }

        public ICollection<Device> Devices { get; set; }
            = new List<Device>();
    }
}
