namespace OvensHug.Services
{
    public class PostmarkOptions
    {
        public const string SectionName = "Postmark";
        public string ServerToken { get; set; } = string.Empty;
        public string PublicBaseUrl { get; set; } = string.Empty;
        public FromAddresses From { get; set; } = new();
        public MessageStreams MessageStreams { get; set; } = new();
        public EmailTemplates Templates { get; set; } = new();
    }

    public class FromAddresses
    {
        public string Orders { get; set; } = "orders@ovenshugkw.com";
        public string Security { get; set; } = "security@ovenshugkw.com";
    }

    public class MessageStreams
    {
        public string Orders { get; set; } = "outbound";
        public string Security { get; set; } = "outbound";
    }

    /// <summary>
    /// Template aliases for Postmark templates.
    /// Use the alias name from Postmark dashboard (e.g., "OrderConfirmation").
    /// </summary>
    public class EmailTemplates
    {
        public string? OrderConfirmation { get; set; }
        public string? OrderStatusUpdate { get; set; }
        public string? DeliveryNotification { get; set; }
        public string? PasswordReset { get; set; }
        public string? EmailVerification { get; set; }
        public string? LoginOtp { get; set; }
        public string? AccountLockout { get; set; }
    }
}
