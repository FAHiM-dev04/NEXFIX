using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using NEXFIX.Models;

namespace NEXFIX.ViewModels
{
    public class InventoryItemFormViewModel
    {
        public int InventoryItemId { get; set; }

        [Required(ErrorMessage = "SKU is required.")]
        [MaxLength(60)]
        public string SKU { get; set; } = string.Empty;

        [Required(ErrorMessage = "Item name is required.")]
        [MaxLength(150)]
        public string ItemName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Category is required.")]
        public int InventoryCategoryId { get; set; }

        [Required(ErrorMessage = "Unit is required.")]
        public int InventoryUnitId { get; set; }

        [MaxLength(100)]
        public string? Brand { get; set; }

        [MaxLength(200)]
        public string? ModelCompatibility { get; set; }

        [Range(0, 999999999.99)]
        public decimal CostPrice { get; set; }

        [Range(0, 999999999.99)]
        public decimal SellingPrice { get; set; }

        [Range(0, 999999999.99)]
        public decimal InitialStock { get; set; }

        [Range(0, 999999999.99)]
        public decimal ReorderLevel { get; set; } = 5;

        [MaxLength(100)]
        public string? Location { get; set; }

        public bool IsActive { get; set; } = true;

        public List<SelectListItem> Categories { get; set; } = new();

        public List<SelectListItem> Units { get; set; } = new();
    }

    public class InventorySetupViewModel
    {
        public List<InventoryCategory> Categories { get; set; } = new();

        public List<InventoryUnit> Units { get; set; } = new();
    }

    public class StockAdjustmentFormViewModel
    {
        [Required(ErrorMessage = "Select an inventory item.")]
        public int InventoryItemId { get; set; }

        [Required]
        public string AdjustmentType { get; set; } = "Increase";

        [Required]
        [Range(0.01, 999999999.99, ErrorMessage = "Quantity must be greater than zero.")]
        public decimal Quantity { get; set; }

        [Required(ErrorMessage = "Adjustment reason is required.")]
        [MaxLength(150)]
        public string Reason { get; set; } = "Stock Count Correction";

        [MaxLength(500)]
        public string? Notes { get; set; }

        public List<SelectListItem> Items { get; set; } = new();
    }
}
