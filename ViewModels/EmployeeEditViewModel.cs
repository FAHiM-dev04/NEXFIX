
using System.ComponentModel.DataAnnotations;

namespace NEXFIX.ViewModels;

public class EmployeeEditViewModel
{
    public int UserId { get; set; }

    [Required(ErrorMessage = "Full name is required.")]
    [StringLength(100)]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please select an employee role.")]
    public int RoleId { get; set; }
}
