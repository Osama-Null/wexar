using Microsoft.EntityFrameworkCore;
using OvensHug.Data;
using OvensHug.Models;

namespace OvensHug.Services
{
    public interface IPaymentConfigService
    {
        Task<PaymentConfig> GetConfigAsync();
        Task<PaymentConfig> UpdateConfigAsync(bool onlinePaymentEnabled, string? disabledMessage);
        Task<bool> IsOnlinePaymentEnabledAsync();
    }

    public class PaymentConfigService : IPaymentConfigService
    {
        private readonly ApplicationDbContext _db;
        private readonly ILogger<PaymentConfigService> _logger;

        public PaymentConfigService(ApplicationDbContext db, ILogger<PaymentConfigService> logger)
        {
            _db = db;
            _logger = logger;
        }

        public async Task<PaymentConfig> GetConfigAsync()
        {
            var config = await _db.PaymentConfigs.OrderBy(c => c.Id).FirstOrDefaultAsync();
            if (config == null)
            {
                config = new PaymentConfig
                {
                    OnlinePaymentEnabled = true,
                    DisabledMessage = null,
                    UpdatedAt = DateTime.UtcNow
                };
                _db.PaymentConfigs.Add(config);
                await _db.SaveChangesAsync();
            }
            return config;
        }

        public async Task<PaymentConfig> UpdateConfigAsync(bool onlinePaymentEnabled, string? disabledMessage)
        {
            var config = await GetConfigAsync();

            config.OnlinePaymentEnabled = onlinePaymentEnabled;
            config.DisabledMessage = disabledMessage;
            config.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync();

            _logger.LogInformation("Payment config updated: OnlinePaymentEnabled={Enabled}", onlinePaymentEnabled);

            return config;
        }

        public async Task<bool> IsOnlinePaymentEnabledAsync()
        {
            var config = await _db.PaymentConfigs.OrderBy(c => c.Id).FirstOrDefaultAsync();
            return config?.OnlinePaymentEnabled ?? true;
        }
    }
}
