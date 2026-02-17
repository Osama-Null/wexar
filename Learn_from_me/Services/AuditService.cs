using OvensHug.Data;
using OvensHug.Models;

namespace OvensHug.Services
{
    /// <summary>
    /// Simple audit logging service that records high‑level actions to the AuditLogs table.
    /// For full auditing, consider using EF Core interceptors or third‑party packages.
    /// </summary>
    public interface IAuditService
    {
        Task LogAsync(string entityName, string action, string? userId);
    }
    public class AuditService : IAuditService
    {
        private readonly ApplicationDbContext _db;
        public AuditService(ApplicationDbContext db)
        {
            _db = db;
        }
        public async Task LogAsync(string entityName, string action, string? userId)
        {
            var log = new AuditLog
            {
                EntityName = entityName,
                Action = action,
                Timestamp = DateTime.UtcNow,
                UserId = userId
            };
            _db.AuditLogs.Add(log);
            await _db.SaveChangesAsync();
        }
    }
}
