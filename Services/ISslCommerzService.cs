namespace NEXFIX.Services
{
    public interface ISslCommerzService
    {
        bool IsConfigured { get; }

        bool IsSandbox { get; }

        Task<SslCommerzSessionResult> CreateSessionAsync(
            SslCommerzSessionRequest request,
            CancellationToken cancellationToken = default);

        Task<SslCommerzValidationResult> ValidateTransactionAsync(
            string validationId,
            CancellationToken cancellationToken = default);

        string ComputeCallbackSignature(
            string transactionId,
            int companyId,
            int repairJobId,
            int userId,
            decimal amount);

        bool VerifyCallbackSignature(
            string transactionId,
            int companyId,
            int repairJobId,
            int userId,
            decimal amount,
            string? signature);
    }

    public class SslCommerzSessionRequest
    {
        public string TransactionId { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string SuccessUrl { get; set; } = string.Empty;
        public string FailUrl { get; set; } = string.Empty;
        public string CancelUrl { get; set; } = string.Empty;
        public string IpnUrl { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public string CustomerEmail { get; set; } = string.Empty;
        public string CustomerPhone { get; set; } = string.Empty;
        public string CustomerAddress { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public int CompanyId { get; set; }
        public int RepairJobId { get; set; }
        public int UserId { get; set; }
    }

    public class SslCommerzSessionResult
    {
        public bool Succeeded { get; set; }
        public string? GatewayUrl { get; set; }
        public string? SessionKey { get; set; }
        public string? ErrorMessage { get; set; }
    }

    public class SslCommerzValidationResult
    {
        public bool IsValid { get; set; }
        public string? Status { get; set; }
        public string? TransactionId { get; set; }
        public string? ValidationId { get; set; }
        public string? BankTransactionId { get; set; }
        public string? CardType { get; set; }
        public decimal Amount { get; set; }
        public string? ErrorMessage { get; set; }
    }
}
