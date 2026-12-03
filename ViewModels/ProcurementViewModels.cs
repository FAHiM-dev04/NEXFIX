using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace NEXFIX.ViewModels
{
    public class SupplierFormViewModel
    {
        public int SupplierId { get; set; }

        [Required(ErrorMessage = "Supplier name is required.")]
        [MaxLength(150)]
        public string SupplierName { get; set; } = string.Empty;

        [MaxLength(150)]
        public string? ContactPerson { get; set; }

        [Required(ErrorMessage = "Phone number is required.")]
        [MaxLength(25)]
        public string Phone { get; set; } = string.Empty;

        [EmailAddress]
        [MaxLength(150)]
        public string? Email { get; set; }

        [MaxLength(500)]
        public string? Address { get; set; }

        [MaxLength(500)]
        public string? Notes { get; set; }

        public bool IsActive { get; set; } = true;
    }

    public class PurchaseLineInput
    {
        public int InventoryItemId { get; set; }

        [Range(0.01, 999999999.99)]
        public decimal Quantity { get; set; } = 1;

        [Range(0, 999999999.99)]
        public decimal UnitCost { get; set; }
    }

    public class PurchaseCreateViewModel
    {
        [Required(ErrorMessage = "Select a supplier.")]
        public int SupplierId { get; set; }

        [MaxLength(80)]
        public string? InvoiceNumber { get; set; }

        public DateTime PurchaseDate { get; set; } = DateTime.Today;

        [Required]
        public string PaymentStatus { get; set; } = "Paid";

        [MaxLength(500)]
        public string? Notes { get; set; }

        public List<PurchaseLineInput> Items { get; set; } = new() { new PurchaseLineInput() };

        public List<SelectListItem> Suppliers { get; set; } = new();

        public List<SelectListItem> InventoryItems { get; set; } = new();
    }

    public class SupplierReturnLineInput
    {
        public int InventoryItemId { get; set; }

        [Range(0.01, 999999999.99)]
        public decimal Quantity { get; set; } = 1;

        [Range(0, 999999999.99)]
        public decimal UnitCost { get; set; }

        [MaxLength(200)]
        public string? Reason { get; set; }
    }

    public class SupplierReturnCreateViewModel
    {
        [Required(ErrorMessage = "Select a supplier.")]
        public int SupplierId { get; set; }

        public int? PurchaseId { get; set; }

        public DateTime ReturnDate { get; set; } = DateTime.Today;

        [Required(ErrorMessage = "Return reason is required.")]
        [MaxLength(300)]
        public string Reason { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? Notes { get; set; }

        public List<SupplierReturnLineInput> Items { get; set; } = new() { new SupplierReturnLineInput() };

        public List<SelectListItem> Suppliers { get; set; } = new();

        public List<SelectListItem> Purchases { get; set; } = new();

        public List<SelectListItem> InventoryItems { get; set; } = new();
    }
}
