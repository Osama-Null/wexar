using Microsoft.EntityFrameworkCore;
using OvensHug.Data;
using OvensHug.Models;

namespace OvensHug.Services
{
    public class SecurityAuditService : ISecurityAuditService
    {
        private readonly ApplicationDbContext _db;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly ILogger<SecurityAuditService> _logger;

        public SecurityAuditService(
            ApplicationDbContext db,
            IHttpContextAccessor httpContextAccessor,
            ILogger<SecurityAuditService> logger)
        {
            _db = db;
            _httpContextAccessor = httpContextAccessor;
            _logger = logger;
        }

        public async Task LogAsync(SecurityAuditEvent evt, CancellationToken ct = default)
        {
            var httpContext = _httpContextAccessor.HttpContext;
            var requestPath = evt.RequestPath ?? httpContext?.Request.Path.Value;
            var controller = evt.Controller ?? InferControllerFromPath(requestPath);
            var category = evt.Category ?? GetCategoryForController(controller);

            var log = new SecurityAuditLog
            {
                ActorUserId = evt.ActorUserId,
                ActorEmail = evt.ActorEmail,
                TargetUserId = evt.TargetUserId,
                TargetEmail = evt.TargetEmail,
                Action = evt.Action,
                Result = evt.Result,
                Severity = evt.Severity,
                IpAddress = evt.IpAddress ?? GetClientIpAddress(httpContext),
                UserAgent = evt.UserAgent ?? GetUserAgent(httpContext),
                CorrelationId = evt.CorrelationId ?? GetCorrelationId(httpContext),
                MetadataJson = evt.MetadataJson,
                RequestPath = requestPath,
                Controller = controller,
                Category = category,
                Timestamp = DateTime.UtcNow
            };

            try
            {
                _db.SecurityAuditLogs.Add(log);
                await _db.SaveChangesAsync(ct);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to write security audit log for action {Action}", evt.Action);
            }
        }

        public async Task<List<SecurityAuditLog>> GetLogsAsync(SecurityAuditQuery query, CancellationToken ct = default)
        {
            var q = BuildQuery(query);

            var skip = (query.PageNumber - 1) * query.PageSize;

            return await q
                .OrderByDescending(l => l.Timestamp)
                .Skip(skip)
                .Take(query.PageSize)
                .ToListAsync(ct);
        }

        public async Task<int> GetTotalCountAsync(SecurityAuditQuery query, CancellationToken ct = default)
        {
            return await BuildQuery(query).CountAsync(ct);
        }

        private IQueryable<SecurityAuditLog> BuildQuery(SecurityAuditQuery query)
        {
            var q = _db.SecurityAuditLogs.AsQueryable();

            if (query.StartDate.HasValue)
            {
                q = q.Where(l => l.Timestamp >= query.StartDate.Value);
            }

            if (query.EndDate.HasValue)
            {
                q = q.Where(l => l.Timestamp <= query.EndDate.Value);
            }

            if (!string.IsNullOrEmpty(query.ActorUserId))
            {
                q = q.Where(l => l.ActorUserId == query.ActorUserId);
            }

            if (!string.IsNullOrEmpty(query.TargetUserId))
            {
                q = q.Where(l => l.TargetUserId == query.TargetUserId);
            }

            if (!string.IsNullOrEmpty(query.Action))
            {
                q = q.Where(l => l.Action == query.Action);
            }

            if (query.MinSeverity.HasValue)
            {
                q = q.Where(l => l.Severity >= query.MinSeverity.Value);
            }

            if (!string.IsNullOrEmpty(query.Controller))
            {
                q = q.Where(l => l.Controller == query.Controller);
            }

            if (!string.IsNullOrEmpty(query.Category))
            {
                q = q.Where(l => l.Category == query.Category);
            }

            return q;
        }

        private static string? GetClientIpAddress(HttpContext? context)
        {
            if (context == null) return null;

            var cfIp = context.Request.Headers["CF-Connecting-IP"].FirstOrDefault();
            if (!string.IsNullOrEmpty(cfIp) && System.Net.IPAddress.TryParse(cfIp.Trim(), out _))
                return cfIp.Trim();

            var forwardedFor = context.Request.Headers["X-Forwarded-For"].FirstOrDefault();
            if (!string.IsNullOrEmpty(forwardedFor))
            {
                var firstIp = forwardedFor.Split(',')[0].Trim();
                if (System.Net.IPAddress.TryParse(firstIp, out _))
                    return firstIp;
            }

            return context.Connection.RemoteIpAddress?.ToString();
        }

        private static string? GetUserAgent(HttpContext? context)
        {
            return context?.Request.Headers.UserAgent.FirstOrDefault();
        }

        private static string? GetCorrelationId(HttpContext? context)
        {
            if (context == null) return null;

            if (context.Items.TryGetValue("CorrelationId", out var correlationId) && correlationId is string id)
            {
                return id;
            }

            return context.TraceIdentifier;
        }

        private static string? InferControllerFromPath(string? path)
        {
            if (string.IsNullOrEmpty(path))
                return null;

            if (path.StartsWith("/__breakglass", StringComparison.OrdinalIgnoreCase))
                return "BreakGlass";

            var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length < 3)
                return null;

            var controllerSegment = segments[2];
            return controllerSegment switch
            {
                "admin" => "Admin",
                "auth" => "Auth",
                "orders" => "Orders",
                "products" => "Products",
                "categories" => "Categories",
                "cart" => "Cart",
                "deliveries" => "Deliveries",
                "health" => "Health",
                "users" => "Users",
                "payments" => "Payments",
                _ => controllerSegment
            };
        }

        private static string? GetCategoryForController(string? controller)
        {
            if (string.IsNullOrEmpty(controller))
                return null;

            return controller switch
            {
                "Admin" => "Admin",
                "Auth" => "Auth",
                "Orders" => "Orders",
                "Products" => "Products",
                "Categories" => "Catalog",
                "Cart" => "Cart",
                "Deliveries" => "Delivery",
                "Health" => "Health",
                "BreakGlass" => "BreakGlass",
                "Users" => "Users",
                "Payments" => "Payments",
                _ => "Other"
            };
        }
    }
}
