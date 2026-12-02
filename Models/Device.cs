
using System.ComponentModel.DataAnnotations;

namespace NEXFIX.Models
{
    public class Device
    {
        public int DeviceId { get; set; }

        // Customer who owns this device
        public int CustomerId { get; set; }

        [Required]
        [MaxLength(50)]
        public string DeviceType { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)]
        public string Brand { get; set; } = string.Empty;

        [Required]
        [MaxLength(150)]
        public string Model { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? SerialNumber { get; set; }

        [MaxLength(1000)]
        public string? ProblemDescription { get; set; }

        public DateTimeOffset CreatedAt { get; set; }
            = DateTimeOffset.UtcNow;

        // Navigation property
        public Customer? Customer { get; set; }
    }
}
