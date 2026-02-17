namespace OvensHug.Services
{
    public class UpaymentsOptions
    {
        public const string SectionName = "Upayments";

        public string BaseUrl { get; set; } = "https://sandboxapi.upayments.com/api/v1/";
        public string ApiKey { get; set; } = string.Empty;
        public string ReturnUrl { get; set; } = string.Empty;
        public string CancelUrl { get; set; } = string.Empty;
        public string NotificationUrl { get; set; } = string.Empty;
        public int TimeoutSeconds { get; set; } = 30;
        public string DefaultLanguage { get; set; } = "en";
        public string DefaultCurrency { get; set; } = "KWD";
        
        /// <summary>
        /// Payment gateway source for whitelabel mode.
        /// Set to null/empty to use non-whitelabel mode (shows all payment options).
        /// Valid values: "knet", "cc" (credit card), or empty for all options.
        /// </summary>
        public string? DefaultPaymentGatewaySource { get; set; } = null;
        
        /// <summary>
        /// If true, uses whitelabel mode with specific payment gateway.
        /// If false, uses non-whitelabel mode showing all enabled payment methods.
        /// </summary>
        public bool UseWhitelabel { get; set; } = false;
    }
}
