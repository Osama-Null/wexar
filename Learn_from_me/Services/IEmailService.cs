using OvensHug.Models;

namespace OvensHug.Services
{
    public interface IEmailService
    {
        // Order emails
        Task SendOrderConfirmationAsync(string toEmail, Order order, Customer customer);
        Task SendOrderStatusUpdateAsync(string toEmail, Order order, OrderStatus newStatus, string? cancellationReason = null);
        Task SendDeliveryNotificationAsync(string toEmail, Order order, string deliveryStatus, string? driverName = null, string? driverPhone = null);

        // Security emails
        Task SendPasswordResetEmailAsync(string toEmail, string resetUrl);
        Task SendEmailVerificationOtpAsync(string toEmail, string otpCode, int expiryMinutes, string firstName);
        Task SendLoginOtpAsync(string toEmail, string otpCode, int expiryMinutes, string firstName);
        Task SendAccountLockoutAsync(string toEmail, string firstName, string unlockUrl);

        // Generic
        Task SendEmailAsync(string toEmail, string subject, string body);
    }
}
