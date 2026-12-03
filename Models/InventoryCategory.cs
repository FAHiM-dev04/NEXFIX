using System.ComponentModel.DataAnnotations;

namespace NEXFIX.Models
{
    public class InventoryCategory
    {
        public int InventoryCategoryId { get; set; }

        public int CompanyId { get; set; }

        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(300)]
        public string? Description { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

        public Company? Company { get; set; }

        public ICollection<InventoryItem> Items { get; set; } = new List<InventoryItem>();
    }
}
