using System.ComponentModel.DataAnnotations;

namespace NEXFIX.Models
{
    public class InventoryUnit
    {
        public int InventoryUnitId { get; set; }

        public int CompanyId { get; set; }

        [Required]
        [MaxLength(50)]
        public string Name { get; set; } = string.Empty;

        [Required]
        [MaxLength(15)]
        public string Abbreviation { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;

        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

        public Company? Company { get; set; }

        public ICollection<InventoryItem> Items { get; set; } = new List<InventoryItem>();
    }
}
