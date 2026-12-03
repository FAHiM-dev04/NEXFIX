using Microsoft.AspNetCore.Mvc.Rendering;
using NEXFIX.Models;

namespace NEXFIX.ViewModels
{
    public class JobPartsPanelViewModel
    {
        public int RepairJobId { get; set; }
        public string ControllerName { get; set; } = "RepairJob";
        public bool CanModifyParts { get; set; }
        public IEnumerable<RepairJobPart> Parts { get; set; } = Enumerable.Empty<RepairJobPart>();
        public List<SelectListItem> AvailableParts { get; set; } = new();
    }
}
