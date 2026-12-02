
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace NEXFIX.ViewModels
{
    public class RepairJobCreateViewModel
    {
        [Required(ErrorMessage = "Please select a customer.")]
        public int? CustomerId { get; set; }

        [Required(ErrorMessage = "Please select a device.")]
        public int? DeviceId { get; set; }

        [Required(ErrorMessage = "Please describe the reported problem.")]
        [StringLength(2000)]
        public string ProblemReported { get; set; } = string.Empty;

        [Required]
        public string Priority { get; set; } = "Normal";

        [Range(0, 999999999.99)]
        public decimal EstimatedCost { get; set; } = 0;

        public DateTimeOffset? ExpectedDeliveryAt { get; set; }

        public List<SelectListItem> Customers { get; set; } = new();

        public List<SelectListItem> Devices { get; set; } = new();
    }
}
