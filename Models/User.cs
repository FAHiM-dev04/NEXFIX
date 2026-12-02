
using System.ComponentModel.DataAnnotations;

namespace NEXFIX.Models
{
    public class User
    {
        public int UserId { get; set; }

        // Company relationship
        public int? CompanyId { get; set; }

        public Company? Company { get; set; }

        // Role relationship
        public int RoleId { get; set; }

        public UserRole? Role { get; set; }

        [Required]
        [MaxLength(150)]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [MaxLength(150)]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        [MaxLength(150)]
        public string NormalizedEmail { get; set; } = string.Empty;

        // Never store plain-text passwords
        [Required]
        public string PasswordHash { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;

        public int FailedLoginAttempts { get; set; } = 0;

        public DateTimeOffset? LockoutEnd { get; set; }

        public DateTimeOffset CreatedAt { get; set; }
            = DateTimeOffset.UtcNow;

        public DateTimeOffset? LastLoginAt { get; set; }
    }
}
