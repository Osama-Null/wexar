using Microsoft.Extensions.Logging;
using OvensHug.Models;

namespace OvensHug.Services
{
    /// <summary>
    /// Development-only email service that logs emails to the console.
    /// Replace with a real implementation (SMTP, SendGrid, etc.) for production.
    /// </summary>
    public class ConsoleEmailService : IEmailService
    {
        private readonly ILogger<ConsoleEmailService> _logger;

        public ConsoleEmailService(ILogger<ConsoleEmailService> logger)
        {
            _logger = logger;
        }

        public Task SendOrderConfirmationAsync(string toEmail, Order order, Customer customer)
        {
            _logger.LogInformation(
                "[DEV EMAIL] Order Confirmation\n" +
                "To: {Email}\n" +
                "Order: {OrderId}\n" +
                "Customer: {CustomerName}\n" +
                "Total: {Total:C}",
                toEmail, order.Id, customer.Name, order.TotalAmount);

            return Task.CompletedTask;
        }

        public Task SendOrderStatusUpdateAsync(string toEmail, Order order, OrderStatus newStatus, string? cancellationReason = null)
        {
            _logger.LogInformation(
                "[DEV EMAIL] Order Status Update\n" +
                "To: {Email}\n" +
                "Order: {OrderId}\n" +
                "New Status: {Status}\n" +
                "Cancellation Reason: {Reason}",
                toEmail, order.Id, newStatus, cancellationReason ?? "N/A");

            return Task.CompletedTask;
        }

        public Task SendDeliveryNotificationAsync(string toEmail, Order order, string deliveryStatus, string? driverName = null, string? driverPhone = null)
        {
            _logger.LogInformation(
                "[DEV EMAIL] Delivery Notification\n" +
                "To: {Email}\n" +
                "Order: {OrderId}\n" +
                "Delivery Status: {Status}\n" +
                "Driver: {Driver} ({Phone})",
                toEmail, order.Id, deliveryStatus, driverName ?? "N/A", driverPhone ?? "N/A");

            return Task.CompletedTask;
        }

        public Task SendPasswordResetEmailAsync(string toEmail, string resetUrl)
        {
            _logger.LogInformation(
                "[DEV EMAIL] Password Reset Request\n" +
                "To: {Email}\n" +
                "Subject: Reset Your OvensHug Password\n" +
                "Body: Click the link below to reset your password:\n{ResetUrl}\n" +
                "This link expires in 1 hour.",
                toEmail, resetUrl);

            return Task.CompletedTask;
        }

        public Task SendEmailVerificationOtpAsync(string toEmail, string otpCode, int expiryMinutes, string firstName)
        {
            _logger.LogInformation(
                "[DEV EMAIL] Email Verification OTP\n" +
                "To: {Email}\n" +
                "First Name: {FirstName}\n" +
                "OTP Code: {OtpCode}\n" +
                "Expires in: {Expiry} minutes",
                toEmail, firstName, otpCode, expiryMinutes);

            return Task.CompletedTask;
        }

        public Task SendLoginOtpAsync(string toEmail, string otpCode, int expiryMinutes, string firstName)
        {
            _logger.LogInformation(
                "[DEV EMAIL] Login OTP\n" +
                "To: {Email}\n" +
                "First Name: {FirstName}\n" +
                "OTP Code: {OtpCode}\n" +
                "Expires in: {Expiry} minutes",
                toEmail, firstName, otpCode, expiryMinutes);

            return Task.CompletedTask;
        }

        public Task SendAccountLockoutAsync(string toEmail, string firstName, string unlockUrl)
        {
            _logger.LogInformation(
                "[DEV EMAIL] Account Lockout\n" +
                "To: {Email}\n" +
                "First Name: {FirstName}\n" +
                "Unlock URL: {UnlockUrl}",
                toEmail, firstName, unlockUrl);

            return Task.CompletedTask;
        }

        public Task SendEmailAsync(string toEmail, string subject, string body)
        {
            _logger.LogInformation(
                "[DEV EMAIL]\nTo: {Email}\nSubject: {Subject}\nBody:\n{Body}",
                toEmail, subject, body);

            return Task.CompletedTask;
        }
    }
}
