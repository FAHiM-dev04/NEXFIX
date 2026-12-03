namespace NEXFIX.Models
{
    /// <summary>
    /// Configuration options for the SSLCommerz payment gateway.
    /// </summary>
    public class SslCommerzOptions
    {
        public string StoreId { get; set; } = string.Empty;

        public string StorePassword { get; set; } = string.Empty;

        public bool IsSandbox { get; set; } = true;

        public string Currency { get; set; } = "BDT";

        public string BaseUrl => IsSandbox
            ? "https://sandbox.sslcommerz.com"
            : "https://securepay.sslcommerz.com";
    }
}
