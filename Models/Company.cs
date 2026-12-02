
using System.ComponentModel.DataAnnotations;

namespace NEXFIX.Models
{
    public class Company
    {
        public int CompanyId { get; set; }

        [Required]
        [MaxLength(150)]
        public string CompanyName { get; set; } = string.Empty;

        [MaxLength(20)]
        public string? Phone { get; set; }

        [MaxLength(150)]
        public string? Email { get; set; }

        public string? Address { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTimeOffset CreatedAt { get; set; }
            = DateTimeOffset.UtcNow;

        // Navigation properties
        public ICollection<User> Users { get; set; }
            = new List<User>();

        public ICollection<Customer> Customers { get; set; }
            = new List<Customer>();
    }
}
