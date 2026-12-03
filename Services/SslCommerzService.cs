using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using NEXFIX.Models;

namespace NEXFIX.Services
{
    /// <summary>
    /// Integrates with SSLCommerz v4 Session and Validation APIs.
    /// </summary>
    public class SslCommerzService : ISslCommerzService
    {
        private readonly HttpClient _httpClient;
        private readonly SslCommerzOptions _options;

        public SslCommerzService(
            HttpClient httpClient,
            IOptions<SslCommerzOptions> options)
        {
            _httpClient = httpClient;
            _options = options.Value;
        }

        public bool IsConfigured =>
            !string.IsNullOrWhiteSpace(_options.StoreId) &&
            !string.IsNullOrWhiteSpace(_options.StorePassword);

        public bool IsSandbox => _options.IsSandbox;

        public async Task<SslCommerzSessionResult> CreateSessionAsync(
            SslCommerzSessionRequest request,
            CancellationToken cancellationToken = default)
        {
            if (!IsConfigured)
            {
                return new SslCommerzSessionResult
                {
                    Succeeded = false,
                    ErrorMessage = "SSLCommerz StoreId and StorePassword are not configured in appsettings.json."
                };
            }

            var metaA = $"{request.CompanyId}:{request.RepairJobId}:{request.UserId}";
            var amountFormatted = request.Amount.ToString("F2", CultureInfo.InvariantCulture);
            var signature = ComputeCallbackSignature(
                request.TransactionId,
                request.CompanyId,
                request.RepairJobId,
                request.UserId,
                request.Amount);

            var payload = new Dictionary<string, string>
            {
                ["store_id"] = _options.StoreId.Trim(),
                ["store_passwd"] = _options.StorePassword.Trim(),
                ["total_amount"] = amountFormatted,
                ["currency"] = string.IsNullOrWhiteSpace(_options.Currency) ? "BDT" : _options.Currency.Trim(),
                ["tran_id"] = request.TransactionId,
                ["success_url"] = request.SuccessUrl,
                ["fail_url"] = request.FailUrl,
                ["cancel_url"] = request.CancelUrl,
                ["ipn_url"] = request.IpnUrl,
                ["shipping_method"] = "NO",
                ["num_of_item"] = "1",
                ["product_name"] = Truncate(request.ProductName, 250, "Repair Service"),
                ["product_category"] = "Repair Service",
                ["product_profile"] = "general",
                ["cus_name"] = Truncate(request.CustomerName, 50, "Customer"),
                ["cus_email"] = Truncate(request.CustomerEmail, 50, "customer@nexfix.local"),
                ["cus_add1"] = Truncate(request.CustomerAddress, 50, "Dhaka"),
                ["cus_city"] = "Dhaka",
                ["cus_country"] = "Bangladesh",
                ["cus_phone"] = Truncate(request.CustomerPhone, 20, "01700000000"),
                ["value_a"] = metaA,
                ["value_b"] = amountFormatted,
                ["value_c"] = signature
            };

            try
            {
                using var content = new FormUrlEncodedContent(payload);
                using var response = await _httpClient.PostAsync(
                    $"{_options.BaseUrl}/gwprocess/v4/api.php",
                    content,
                    cancellationToken);

                var json = await response.Content.ReadAsStringAsync(cancellationToken);

                if (!response.IsSuccessStatusCode)
                {
                    return new SslCommerzSessionResult
                    {
                        Succeeded = false,
                        ErrorMessage = $"SSLCommerz gateway returned HTTP {(int)response.StatusCode}."
                    };
                }

                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                var status = root.TryGetProperty("status", out var statusEl)
                    ? statusEl.GetString()
                    : null;

                var gatewayUrl = root.TryGetProperty("GatewayPageURL", out var urlEl)
                    ? urlEl.GetString()
                    : null;

                var sessionKey = root.TryGetProperty("sessionkey", out var keyEl)
                    ? keyEl.GetString()
                    : null;

                var failedReason = root.TryGetProperty("failedreason", out var reasonEl)
                    ? reasonEl.GetString()
                    : null;

                if (string.Equals(status, "SUCCESS", StringComparison.OrdinalIgnoreCase) &&
                    !string.IsNullOrWhiteSpace(gatewayUrl))
                {
                    return new SslCommerzSessionResult
                    {
                        Succeeded = true,
                        GatewayUrl = gatewayUrl,
                        SessionKey = sessionKey
                    };
                }

                return new SslCommerzSessionResult
                {
                    Succeeded = false,
                    ErrorMessage = !string.IsNullOrWhiteSpace(failedReason)
                        ? failedReason
                        : "Unable to initialize SSLCommerz payment session."
                };
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException || ex is JsonException)
            {
                return new SslCommerzSessionResult
                {
                    Succeeded = false,
                    ErrorMessage = "Failed to communicate with SSLCommerz gateway."
                };
            }
        }

        public async Task<SslCommerzValidationResult> ValidateTransactionAsync(
            string validationId,
            CancellationToken cancellationToken = default)
        {
            if (!IsConfigured || string.IsNullOrWhiteSpace(validationId))
            {
                return new SslCommerzValidationResult
                {
                    IsValid = false,
                    ErrorMessage = "Missing SSLCommerz configuration or validation ID."
                };
            }

            var queryUrl =
                $"{_options.BaseUrl}/validator/api/validationserverAPI.php" +
                $"?val_id={Uri.EscapeDataString(validationId)}" +
                $"&store_id={Uri.EscapeDataString(_options.StoreId.Trim())}" +
                $"&store_passwd={Uri.EscapeDataString(_options.StorePassword.Trim())}" +
                $"&format=json";

            try
            {
                using var response = await _httpClient.GetAsync(queryUrl, cancellationToken);
                var json = await response.Content.ReadAsStringAsync(cancellationToken);

                if (!response.IsSuccessStatusCode)
                {
                    return new SslCommerzValidationResult
                    {
                        IsValid = false,
                        ErrorMessage = $"SSLCommerz validation returned HTTP {(int)response.StatusCode}."
                    };
                }

                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                var status = root.TryGetProperty("status", out var statusEl)
                    ? statusEl.GetString()
                    : null;

                var tranId = root.TryGetProperty("tran_id", out var tranEl)
                    ? tranEl.GetString()
                    : null;

                var valId = root.TryGetProperty("val_id", out var valEl)
                    ? valEl.GetString()
                    : validationId;

                var bankTranId = root.TryGetProperty("bank_tran_id", out var bankEl)
                    ? bankEl.GetString()
                    : null;

                var cardType = root.TryGetProperty("card_type", out var cardEl)
                    ? cardEl.GetString()
                    : null;

                decimal amount = 0;
                if (root.TryGetProperty("amount", out var amountEl))
                {
                    if (amountEl.ValueKind == JsonValueKind.String)
                    {
                        decimal.TryParse(
                            amountEl.GetString(),
                            NumberStyles.Number,
                            CultureInfo.InvariantCulture,
                            out amount);
                    }
                    else if (amountEl.ValueKind == JsonValueKind.Number)
                    {
                        amountEl.TryGetDecimal(out amount);
                    }
                }

                bool validStatus =
                    string.Equals(status, "VALID", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(status, "VALIDATED", StringComparison.OrdinalIgnoreCase);

                return new SslCommerzValidationResult
                {
                    IsValid = validStatus,
                    Status = status,
                    TransactionId = tranId,
                    ValidationId = valId,
                    BankTransactionId = bankTranId,
                    CardType = cardType,
                    Amount = amount,
                    ErrorMessage = validStatus ? null : $"Validation status: {status ?? "UNKNOWN"}"
                };
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException || ex is JsonException)
            {
                return new SslCommerzValidationResult
                {
                    IsValid = false,
                    ErrorMessage = "Failed to validate transaction with SSLCommerz."
                };
            }
        }

        public string ComputeCallbackSignature(
            string transactionId,
            int companyId,
            int repairJobId,
            int userId,
            decimal amount)
        {
            var data = $"{transactionId}|{companyId}|{repairJobId}|{userId}|{amount.ToString("F2", CultureInfo.InvariantCulture)}";
            var keyBytes = Encoding.UTF8.GetBytes(_options.StorePassword ?? string.Empty);
            var dataBytes = Encoding.UTF8.GetBytes(data);

            using var hmac = new HMACSHA256(keyBytes);
            var hash = hmac.ComputeHash(dataBytes);
            return Convert.ToHexString(hash);
        }

        public bool VerifyCallbackSignature(
            string transactionId,
            int companyId,
            int repairJobId,
            int userId,
            decimal amount,
            string? signature)
        {
            if (string.IsNullOrWhiteSpace(signature) || !IsConfigured)
                return false;

            var expected = ComputeCallbackSignature(transactionId, companyId, repairJobId, userId, amount);
            return CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(expected),
                Encoding.UTF8.GetBytes(signature.Trim().ToUpperInvariant()));
        }

        private static string Truncate(string? value, int maxLength, string fallback)
        {
            var trimmed = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
            return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
        }
    }
}
