
using System.ComponentModel.DataAnnotations;

namespace NEXFIX.Models
{
    public class RepairJob
    {
        public int RepairJobId { get; set; }

        // Company that owns this repair job
        public int CompanyId { get; set; }

        // Customer and device information
        public int CustomerId { get; set; }

        public int DeviceId { get; set; }

        // Unique repair job number within a company
        [Required]
        [MaxLength(30)]
        public string JobNumber { get; set; } = string.Empty;

        // Reported problem
        [Required]
        [MaxLength(2000)]
        public string ProblemReported { get; set; } = string.Empty;

        // Technician's diagnosis
        [MaxLength(2000)]
        public string? Diagnosis { get; set; }

        // Repair status
        [Required]
        [MaxLength(30)]
        public string Status { get; set; } = "Pending";

        // Job priority
        [Required]
        [MaxLength(20)]
        public string Priority { get; set; } = "Normal";

        // Repair costs
        public decimal EstimatedCost { get; set; } = 0;

        public decimal? FinalCost { get; set; }

        // Technician assignment
        public int? AssignedTechnicianId { get; set; }

        // User who registered the repair job
        public int CreatedByUserId { get; set; }

        // Important dates
        public DateTimeOffset ReceivedAt { get; set; } = DateTimeOffset.UtcNow;

        public DateTimeOffset? ExpectedDeliveryAt { get; set; }

        public DateTimeOffset? CompletedAt { get; set; }

        public DateTimeOffset? DeliveredAt { get; set; }

        // Navigation properties
        public Company? Company { get; set; }

        public Customer? Customer { get; set; }

        public Device? Device { get; set; }

        public User? AssignedTechnician { get; set; }

        public User? CreatedByUser { get; set; }

        public ICollection<RepairJobPart> RepairJobParts { get; set; } = new List<RepairJobPart>();
    }
}
