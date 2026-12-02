
using System;
using System.ComponentModel.DataAnnotations;

namespace NEXFIX.ViewModels
{
    public class ExpenseCreateViewModel
    {
        [Required]
        [StringLength(100)]
        public string Category { get; set; } = string.Empty;

        [Required]
        [StringLength(200)]
        public string Description { get; set; } = string.Empty;

        [Required]
        [Range(typeof(decimal), "0.01", "999999999999",
            ErrorMessage = "Amount must be greater than zero.")]
        public decimal Amount { get; set; }

        [Required]
        public string PaymentMethod { get; set; } = "Cash";

        [Required]
        public DateTime ExpenseDate { get; set; } = DateTime.Today;

        [StringLength(500)]
        public string? Notes { get; set; }
    }
}
