
using System.ComponentModel.DataAnnotations;

namespace NEXFIX.ViewModels;

public class CompanyCreateViewModel
{
    // ========================================
    // COMPANY INFORMATION
    // ========================================

    [Required(ErrorMessage = "Company name is required.")]
    [StringLength(150)]
    public string CompanyName { get; set; } = string.Empty;

    [Phone(ErrorMessage = "Enter a valid phone number.")]
    public string? Phone { get; set; }

    [EmailAddress(ErrorMessage = "Enter a valid company email.")]
    public string? Email { get; set; }

    [StringLength(300)]
    public string? Address { get; set; }

    // ========================================
    // FIRST ADMIN INFORMATION
    // ========================================

    [Required(ErrorMessage = "Admin name is required.")]
    [StringLength(100)]
    public string AdminFullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Admin email is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid admin email.")]
    public string AdminEmail { get; set; } = string.Empty;

    [Required(ErrorMessage = "Admin password is required.")]
    [MinLength(12, ErrorMessage = "Password must contain at least 12 characters.")]
    [DataType(DataType.Password)]
    public string AdminPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please confirm the password.")]
    [Compare(
        nameof(AdminPassword),
        ErrorMessage = "Passwords do not match.")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = string.Empty;
}
