
namespace NEXFIX.ViewModels
{
    public class TechnicianRepairJobViewModel
    {
        public int RepairJobId { get; set; }

        public string JobNumber { get; set; } = string.Empty;

        public string CustomerName { get; set; } = string.Empty;

        public string CustomerPhone { get; set; } = string.Empty;

        public string DeviceName { get; set; } = string.Empty;

        public string DeviceType { get; set; } = string.Empty;

        public string ProblemReported { get; set; } = string.Empty;

        public string? Diagnosis { get; set; }

        public string Status { get; set; } = string.Empty;

        public string Priority { get; set; } = string.Empty;

        public decimal EstimatedCost { get; set; }

        public decimal? FinalCost { get; set; }

        public decimal TotalPaid { get; set; }

        public decimal EffectiveCost => FinalCost ?? EstimatedCost;

        public decimal RemainingBalance => Math.Max(0m, EffectiveCost - TotalPaid);

        public bool IsFullyPaid =>
            TotalPaid >= EffectiveCost &&
            (FinalCost.HasValue || EstimatedCost <= 0m);

        public DateTimeOffset ReceivedAt { get; set; }

        public DateTimeOffset? ExpectedDeliveryAt { get; set; }
    }
}
