
using System.ComponentModel.DataAnnotations;

namespace NEXFIX.Models
{
    public class Payment
    {
        public int PaymentId { get; set; }

        public int CompanyId { get; set; }

        public int RepairJobId { get; set; }

        [Required]
        [Range(0.01, 9999999999.99)]
        public decimal Amount { get; set; }

        [Required]
        [MaxLength(30)]
        public string PaymentMethod { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? TransactionReference { get; set; }

        public int ReceivedByUserId { get; set; }

        public DateTimeOffset PaidAt { get; set; } = DateTimeOffset.UtcNow;

        [MaxLength(500)]
        public string? Notes { get; set; }

        public Company? Company { get; set; }

        public RepairJob? RepairJob { get; set; }

        public User? ReceivedByUser { get; set; }
    }
}
