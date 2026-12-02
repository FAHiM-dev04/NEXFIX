
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace NEXFIX.ViewModels
{
    public class AssignTechnicianViewModel
    {
        public int RepairJobId { get; set; }

        [Required(ErrorMessage = "Please select a technician.")]
        public int? TechnicianId { get; set; }

        public string JobNumber { get; set; } = string.Empty;

        public string CustomerName { get; set; } = string.Empty;

        public string DeviceName { get; set; } = string.Empty;

        public string ProblemReported { get; set; } = string.Empty;

        public List<SelectListItem> Technicians { get; set; } = new();
    }
}
