
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace NEXFIX.ViewModels
{
    public class PaymentCreateViewModel
    {
        public int RepairJobId { get; set; }

        public string JobNumber { get; set; } = string.Empty;

        public string CustomerName { get; set; } = string.Empty;

        public decimal FinalCost { get; set; }

        public decimal TotalPaid { get; set; }

        public decimal RemainingBalance { get; set; }

        [Required(ErrorMessage = "Please enter the payment amount.")]
        [Range(0.01, 9999999999.99,
            ErrorMessage = "Payment amount must be greater than zero.")]
        public decimal Amount { get; set; }

        [Required(ErrorMessage = "Please select a payment method.")]
        [MaxLength(30)]
        public string PaymentMethod { get; set; } = "Cash";

        [MaxLength(100)]
        public string? TransactionReference { get; set; }

        [MaxLength(500)]
        public string? Notes { get; set; }

        public List<SelectListItem> PaymentMethods { get; set; } = new();

        public bool IsSslCommerzConfigured { get; set; }

        public bool IsSslCommerzSandbox { get; set; }
    }
}
