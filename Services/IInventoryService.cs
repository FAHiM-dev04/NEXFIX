using System.Security.Claims;
using NEXFIX.ViewModels;

namespace NEXFIX.Services
{
    public interface IInventoryService
    {
        Task<(int? CompanyId, int? UserId)> GetAuthorizedContextAsync(
            ClaimsPrincipal user,
            params string[] allowedRoles);

        Task EnsureDefaultSetupAsync(int companyId);

        Task<InventoryOperationResult> CreateItemAsync(
            int companyId,
            int userId,
            InventoryItemFormViewModel model);

        Task<InventoryOperationResult> RecordAdjustmentAsync(
            int companyId,
            int userId,
            StockAdjustmentFormViewModel model);

        Task<InventoryOperationResult<int>> CreatePurchaseAsync(
            int companyId,
            int userId,
            PurchaseCreateViewModel model);

        Task<InventoryOperationResult<int>> CreateSupplierReturnAsync(
            int companyId,
            int userId,
            SupplierReturnCreateViewModel model);

        Task<InventoryOperationResult> AddRepairJobPartAsync(
            int companyId,
            int userId,
            bool isTechnicianOnly,
            int repairJobId,
            int inventoryItemId,
            decimal quantityUsed,
            string? notes);

        Task<InventoryOperationResult> RemoveRepairJobPartAsync(
            int companyId,
            int userId,
            bool isTechnicianOnly,
            int repairJobPartId);
    }

    public class InventoryOperationResult
    {
        public bool Succeeded { get; set; }
        public string? ErrorMessage { get; set; }

        public static InventoryOperationResult Ok() => new() { Succeeded = true };
        public static InventoryOperationResult Fail(string message) =>
            new() { Succeeded = false, ErrorMessage = message };
    }

    public sealed class InventoryOperationResult<T> : InventoryOperationResult
    {
        public T? Value { get; set; }

        public static InventoryOperationResult<T> Ok(T value) =>
            new() { Succeeded = true, Value = value };

        public new static InventoryOperationResult<T> Fail(string message) =>
            new() { Succeeded = false, ErrorMessage = message };
    }
}
