
using System.ComponentModel.DataAnnotations;

namespace NEXFIX.Models
{
    public class UserRole
    {
        public int RoleId { get; set; }

        [Required]
        [MaxLength(50)]
        public string RoleName { get; set; } = string.Empty;

        [MaxLength(200)]
        public string? Description { get; set; }

        // Navigation property
        public ICollection<User> Users { get; set; }
            = new List<User>();
    }
}
