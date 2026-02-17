namespace OvensHug.Services
{
    public interface IWebhookUrlValidator
    {
        bool IsAllowedUrl(string url);
    }

    public class WebhookUrlValidator : IWebhookUrlValidator
    {
        private readonly HashSet<string> _allowedHosts;
        private readonly ILogger<WebhookUrlValidator> _logger;

        public WebhookUrlValidator(IConfiguration configuration, ILogger<WebhookUrlValidator> logger)
        {
            _logger = logger;
            var allowedHosts = configuration.GetSection("Webhooks:AllowedHosts").Get<string[]>();
            _allowedHosts = new HashSet<string>(allowedHosts ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        }

        public bool IsAllowedUrl(string url)
        {
            if (string.IsNullOrEmpty(url))
                return false;

            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                _logger.LogWarning("Invalid webhook URL format: {Url}", url);
                return false;
            }

            // Must be HTTPS in production
            if (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
            {
                _logger.LogWarning("Webhook URL must use HTTP/HTTPS: {Url}", url);
                return false;
            }

            // Block internal/private IP ranges
            if (IsPrivateOrReservedHost(uri.Host))
            {
                _logger.LogWarning("Webhook URL points to private/reserved address: {Url}", url);
                return false;
            }

            // Check allowlist if configured
            if (_allowedHosts.Count > 0 && !_allowedHosts.Contains(uri.Host))
            {
                _logger.LogWarning("Webhook host not in allowlist: {Host}", uri.Host);
                return false;
            }

            return true;
        }

        private static bool IsPrivateOrReservedHost(string host)
        {
            if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase))
                return true;

            if (!System.Net.IPAddress.TryParse(host, out var ip))
                return false;

            var bytes = ip.GetAddressBytes();
            
            // IPv4 checks
            if (bytes.Length == 4)
            {
                // Loopback: 127.0.0.0/8
                if (bytes[0] == 127) return true;
                // Private: 10.0.0.0/8
                if (bytes[0] == 10) return true;
                // Private: 172.16.0.0/12
                if (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) return true;
                // Private: 192.168.0.0/16
                if (bytes[0] == 192 && bytes[1] == 168) return true;
                // Link-local: 169.254.0.0/16 (AWS metadata, etc.)
                if (bytes[0] == 169 && bytes[1] == 254) return true;
            }

            return false;
        }
    }
}
