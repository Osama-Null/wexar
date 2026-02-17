using System.Net;

namespace OvensHug.Services
{
    public interface IClientIpResolver
    {
        string? GetClientIp(HttpContext context);
    }

    public class ClientIpResolver : IClientIpResolver
    {
        public string? GetClientIp(HttpContext context)
        {
            if (context == null) return null;

            var cfConnectingIp = context.Request.Headers["CF-Connecting-IP"].FirstOrDefault();
            if (!string.IsNullOrEmpty(cfConnectingIp))
            {
                var parsed = cfConnectingIp.Trim();
                if (IPAddress.TryParse(parsed, out _))
                    return parsed;
            }

            var forwardedFor = context.Request.Headers["X-Forwarded-For"].FirstOrDefault();
            if (!string.IsNullOrEmpty(forwardedFor))
            {
                var firstIp = forwardedFor.Split(',')[0].Trim();
                if (IPAddress.TryParse(firstIp, out _))
                    return firstIp;
            }

            return context.Connection.RemoteIpAddress?.ToString();
        }
    }
}
