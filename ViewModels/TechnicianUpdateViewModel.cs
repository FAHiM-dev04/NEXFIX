
using System.ComponentModel.DataAnnotations;

namespace NEXFIX.ViewModels
{
    public class TechnicianUpdateViewModel
    {
        public int RepairJobId { get; set; }

        public string JobNumber { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter the repair diagnosis.")]
        [StringLength(2000, ErrorMessage = "Diagnosis cannot exceed 2000 characters.")]
        public string Diagnosis { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please select a repair status.")]
        public string Status { get; set; } = "InProgress";
    }
}
