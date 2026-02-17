using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OvensHug.DTOs.EmailModels;
using OvensHug.Models;
using PostmarkDotNet;
using System.Text.Json;

namespace OvensHug.Services
{
    public class PostmarkEmailService : IEmailService
    {
        private readonly PostmarkClient _client;
        private readonly PostmarkOptions _options;
        private readonly ILogger<PostmarkEmailService> _logger;

        public PostmarkEmailService(
            IOptions<PostmarkOptions> options,
            ILogger<PostmarkEmailService> logger)
        {
            _options = options.Value;
            _logger = logger;
            _client = new PostmarkClient(_options.ServerToken);
        }

        public async Task SendOrderConfirmationAsync(string toEmail, Order order, Customer customer)
        {
            var model = BuildOrderEmailModel(order, customer);

            if (!string.IsNullOrEmpty(_options.Templates.OrderConfirmation))
            {
                await SendTemplateEmailAsync(
                    toEmail,
                    _options.Templates.OrderConfirmation,
                    model,
                    _options.From.Orders,
                    _options.MessageStreams.Orders,
                    "OrderConfirmation"
                );
            }
            else
            {
                await SendOrderConfirmationHtmlAsync(toEmail, model);
            }
        }

        public async Task SendOrderStatusUpdateAsync(string toEmail, Order order, OrderStatus newStatus, string? cancellationReason = null)
        {
            var statusDescriptions = new Dictionary<OrderStatus, string>
            {
                [OrderStatus.Processing] = "Your order is being prepared.",
                [OrderStatus.PickedUp] = "Your order has been picked up and is on its way!",
                [OrderStatus.Delivered] = "Your order has been delivered. Enjoy!",
                [OrderStatus.Cancelled] = "Your order has been cancelled."
            };

            var customerName = order.Customer?.Name ?? order.ContactName ?? "Customer";
            var orderNumber = order.Id.ToString();

            var model = new OrderStatusEmailModel
            {
                OrderNumber = orderNumber,
                CustomerName = customerName,
                NewStatus = newStatus.ToString(),
                StatusDescription = statusDescriptions.GetValueOrDefault(newStatus, "Your order status has been updated."),
                UpdatedAt = DateTime.UtcNow.ToString("MMMM dd, yyyy 'at' hh:mm tt"),
                CancellationReason = cancellationReason,
                OrderDetailsUrl = $"{_options.PublicBaseUrl}/orders/{orderNumber}",
                SupportEmail = "support@ovenshugkw.com"
            };

            if (!string.IsNullOrEmpty(_options.Templates.OrderStatusUpdate))
            {
                await SendTemplateEmailAsync(
                    toEmail,
                    _options.Templates.OrderStatusUpdate,
                    model,
                    _options.From.Orders,
                    _options.MessageStreams.Orders,
                    "OrderStatusUpdate"
                );
            }
            else
            {
                await SendOrderStatusUpdateHtmlAsync(toEmail, model);
            }
        }

        public async Task SendDeliveryNotificationAsync(string toEmail, Order order, string deliveryStatus, string? driverName = null, string? driverPhone = null)
        {
            var customerName = order.Customer?.Name ?? order.ContactName ?? "Customer";
            var orderNumber = order.Id.ToString();

            var model = new DeliveryEmailModel
            {
                OrderNumber = orderNumber,
                CustomerName = customerName,
                DeliveryStatus = deliveryStatus,
                DriverName = driverName,
                DriverPhone = driverPhone,
                OrderDetailsUrl = $"{_options.PublicBaseUrl}/orders/{orderNumber}"
            };

            if (!string.IsNullOrEmpty(_options.Templates.DeliveryNotification))
            {
                await SendTemplateEmailAsync(
                    toEmail,
                    _options.Templates.DeliveryNotification,
                    model,
                    _options.From.Orders,
                    _options.MessageStreams.Orders,
                    "DeliveryNotification"
                );
            }
            else
            {
                await SendDeliveryNotificationHtmlAsync(toEmail, model);
            }
        }

        public async Task SendPasswordResetEmailAsync(string toEmail, string resetUrl)
        {
            var model = new PasswordResetEmailModel
            {
                FirstName = "Customer",
                ResetUrl = resetUrl,
                ExpiryTime = "1 hour",
                SupportEmail = "support@ovenshugkw.com"
            };

            if (!string.IsNullOrEmpty(_options.Templates.PasswordReset))
            {
                await SendTemplateEmailAsync(
                    toEmail,
                    _options.Templates.PasswordReset,
                    model,
                    _options.From.Security,
                    _options.MessageStreams.Security,
                    "PasswordReset"
                );
            }
            else
            {
                await SendPasswordResetHtmlAsync(toEmail, model);
            }
        }

        public async Task SendEmailVerificationOtpAsync(string toEmail, string otpCode, int expiryMinutes, string firstName)
        {
            var model = new EmailVerificationModel
            {
                FirstName = firstName,
                OtpCode = otpCode,
                ExpiryMinutes = expiryMinutes,
                SupportEmail = "support@ovenshugkw.com"
            };

            if (!string.IsNullOrEmpty(_options.Templates.EmailVerification))
            {
                await SendTemplateEmailAsync(
                    toEmail,
                    _options.Templates.EmailVerification,
                    model,
                    _options.From.Security,
                    _options.MessageStreams.Security,
                    "EmailVerification"
                );
            }
            else
            {
                await SendEmailVerificationHtmlAsync(toEmail, model);
            }
        }

        public async Task SendLoginOtpAsync(string toEmail, string otpCode, int expiryMinutes, string firstName)
        {
            var model = new LoginOtpEmailModel
            {
                FirstName = firstName,
                OtpCode = otpCode,
                ExpiryMinutes = expiryMinutes,
                SupportEmail = "support@ovenshugkw.com"
            };

            if (!string.IsNullOrEmpty(_options.Templates.LoginOtp))
            {
                await SendTemplateEmailAsync(
                    toEmail,
                    _options.Templates.LoginOtp,
                    model,
                    _options.From.Security,
                    _options.MessageStreams.Security,
                    "LoginOtp"
                );
            }
            else
            {
                await SendLoginOtpHtmlAsync(toEmail, model);
            }
        }

        public async Task SendAccountLockoutAsync(string toEmail, string firstName, string unlockUrl)
        {
            var model = new AccountLockoutEmailModel
            {
                FirstName = firstName,
                UnlockUrl = unlockUrl,
                SupportEmail = "support@ovenshugkw.com"
            };

            if (!string.IsNullOrEmpty(_options.Templates.AccountLockout))
            {
                await SendTemplateEmailAsync(
                    toEmail,
                    _options.Templates.AccountLockout,
                    model,
                    _options.From.Security,
                    _options.MessageStreams.Security,
                    "AccountLockout"
                );
            }
            else
            {
                await SendAccountLockoutHtmlAsync(toEmail, model);
            }
        }

        public async Task SendEmailAsync(string toEmail, string subject, string body)
        {
            try
            {
                var message = new PostmarkMessage
                {
                    To = toEmail,
                    From = _options.From.Orders,
                    Subject = subject,
                    HtmlBody = body,
                    TextBody = StripHtml(body),
                    MessageStream = _options.MessageStreams.Orders,
                    TrackOpens = true
                };

                var result = await _client.SendMessageAsync(message);

                if (result.Status == PostmarkStatus.Success)
                {
                    _logger.LogInformation("Email sent successfully to {Email}, MessageId: {MessageId}",
                        toEmail, result.MessageID);
                }
                else
                {
                    _logger.LogWarning("Failed to send email to {Email}: {ErrorCode} - {Message}",
                        toEmail, result.ErrorCode, result.Message);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error sending email to {Email}", toEmail);
            }
        }

        private async Task SendTemplateEmailAsync<T>(
            string toEmail,
            string templateAlias,
            T model,
            string fromAddress,
            string messageStream,
            string emailType) where T : class
        {
            try
            {
                // Serialize to JSON and parse as dynamic object for Postmark
                var jsonOptions = new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                };
                var json = JsonSerializer.Serialize(model, jsonOptions);
                _logger.LogInformation("[{EmailType}] Template data: {Json}", emailType, json);
                var templateModel = ConvertJsonToDictionary(JsonDocument.Parse(json).RootElement);

                var message = new TemplatedPostmarkMessage
                {
                    To = toEmail,
                    From = fromAddress,
                    TemplateAlias = templateAlias,
                    TemplateModel = templateModel,
                    MessageStream = messageStream,
                    TrackOpens = true
                };

                var result = await _client.SendMessageAsync(message);

                if (result.Status == PostmarkStatus.Success)
                {
                    _logger.LogInformation(
                        "[{EmailType}] Sent to {Email}, MessageId: {MessageId}",
                        emailType, toEmail, result.MessageID);
                }
                else
                {
                    _logger.LogWarning(
                        "[{EmailType}] Failed to send to {Email}: {ErrorCode} - {Message}",
                        emailType, toEmail, result.ErrorCode, result.Message);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[{EmailType}] Error sending to {Email}", emailType, toEmail);
            }
        }

        private OrderEmailModel BuildOrderEmailModel(Order order, Customer customer)
        {
            var orderNumber = order.Id.ToString();
            var model = new OrderEmailModel
            {
                OrderNumber = orderNumber,
                CustomerName = customer.Name ?? order.ContactName ?? "Customer",
                OrderDate = order.OrderDate.ToString("MMMM dd, yyyy 'at' hh:mm tt"),
                PaymentMethod = order.PaymentMethod.ToString(),
                IsPaid = order.IsPaid,
                TotalAmount = order.TotalAmount.ToString("F3"),
                Currency = "KWD",
                Notes = order.Note,
                OrderDetailsUrl = $"{_options.PublicBaseUrl}/orders/{orderNumber}",
                SupportEmail = "support@ovenshugkw.com"
            };

            if (order.OrderItems != null)
            {
                foreach (var item in order.OrderItems)
                {
                    var selectedOptions = new List<string>();
                    if (item.SelectedOptions != null)
                    {
                        foreach (var so in item.SelectedOptions)
                        {
                            var groupName = so.Option?.OptionGroup?.Name ?? "Option";
                            var optionName = so.Option?.Name ?? "Selected";
                            selectedOptions.Add($"{groupName}: {optionName}");
                        }
                    }

                    model.Items.Add(new OrderItemEmailModel
                    {
                        ProductName = item.Product?.Name ?? "Product",
                        Quantity = item.Quantity,
                        Price = item.Price.ToString("F3"),
                        SelectedOptions = selectedOptions
                    });
                }
            }

            if (order.ShippingAddress != null)
            {
                model.DeliveryAddress = new DeliveryAddressEmailModel
                {
                    Governorate = order.ShippingAddress.Governorate,
                    Area = order.ShippingAddress.Area,
                    Block = order.ShippingAddress.Block ?? string.Empty,
                    Street = order.ShippingAddress.Street ?? string.Empty,
                    HouseNumber = order.ShippingAddress.HouseNumber,
                    AdditionalInfo = order.ShippingAddress.AdditionalDetails
                };
            }

            return model;
        }

        private async Task SendOrderConfirmationHtmlAsync(string toEmail, OrderEmailModel model)
        {
            var itemsHtml = string.Join("", model.Items.Select(item =>
                $"<tr><td style='padding:8px;border-bottom:1px solid #eee'>{item.ProductName}</td>" +
                $"<td style='padding:8px;border-bottom:1px solid #eee;text-align:center'>{item.Quantity}</td>" +
                $"<td style='padding:8px;border-bottom:1px solid #eee;text-align:right'>{item.Price} {model.Currency}</td></tr>"
            ));

            var addressHtml = model.DeliveryAddress != null
                ? $"<p><strong>Delivery Address:</strong><br>{model.DeliveryAddress.Area}, Block {model.DeliveryAddress.Block}, " +
                  $"Street {model.DeliveryAddress.Street}, House {model.DeliveryAddress.HouseNumber}</p>"
                : "";

            var html = $@"
<!DOCTYPE html>
<html>
<head><meta charset='utf-8'></head>
<body style='font-family:Arial,sans-serif;max-width:600px;margin:0 auto;padding:20px'>
    <div style='background:#f8d7da;padding:20px;text-align:center;border-radius:8px 8px 0 0'>
        <h1 style='color:#721c24;margin:0'>OvensHug</h1>
    </div>
    <div style='padding:20px;background:#fff;border:1px solid #ddd'>
        <h2>Order Confirmation</h2>
        <p>Dear {model.CustomerName},</p>
        <p>Thank you for your order! We're excited to prepare your delicious treats.</p>
        
        <div style='background:#f9f9f9;padding:15px;border-radius:4px;margin:20px 0'>
            <p><strong>Order Number:</strong> {model.OrderNumber}</p>
            <p><strong>Order Date:</strong> {model.OrderDate}</p>
            <p><strong>Payment Method:</strong> {model.PaymentMethod}</p>
            <p><strong>Status:</strong> {(model.IsPaid ? "Paid ✓" : "Pending Payment")}</p>
        </div>

        <h3>Order Items</h3>
        <table style='width:100%;border-collapse:collapse'>
            <thead>
                <tr style='background:#f0f0f0'>
                    <th style='padding:10px;text-align:left'>Item</th>
                    <th style='padding:10px;text-align:center'>Qty</th>
                    <th style='padding:10px;text-align:right'>Price</th>
                </tr>
            </thead>
            <tbody>{itemsHtml}</tbody>
            <tfoot>
                <tr style='font-weight:bold'>
                    <td colspan='2' style='padding:10px;text-align:right'>Total:</td>
                    <td style='padding:10px;text-align:right'>{model.TotalAmount} {model.Currency}</td>
                </tr>
            </tfoot>
        </table>

        {addressHtml}

        <p style='margin-top:20px'>
            <a href='{model.OrderDetailsUrl}' style='background:#28a745;color:#fff;padding:10px 20px;text-decoration:none;border-radius:4px'>
                View Order Details
            </a>
        </p>
    </div>
    <div style='padding:15px;background:#f0f0f0;text-align:center;font-size:12px;color:#666'>
        <p>Questions? Contact us at {model.SupportEmail}</p>
        <p>© {DateTime.Now.Year} OvensHug. All rights reserved.</p>
    </div>
</body>
</html>";

            await SendHtmlEmailAsync(toEmail, $"Order Confirmation - {model.OrderNumber}", html, _options.From.Orders, _options.MessageStreams.Orders);
        }

        private async Task SendOrderStatusUpdateHtmlAsync(string toEmail, OrderStatusEmailModel model)
        {
            var statusColor = model.NewStatus switch
            {
                "Processing" => "#17a2b8",
                "PickedUp" => "#ffc107",
                "Delivered" => "#28a745",
                "Cancelled" => "#dc3545",
                _ => "#6c757d"
            };

            var cancellationHtml = !string.IsNullOrEmpty(model.CancellationReason)
                ? $"<p><strong>Reason:</strong> {model.CancellationReason}</p>"
                : "";

            var html = $@"
<!DOCTYPE html>
<html>
<head><meta charset='utf-8'></head>
<body style='font-family:Arial,sans-serif;max-width:600px;margin:0 auto;padding:20px'>
    <div style='background:#f8d7da;padding:20px;text-align:center;border-radius:8px 8px 0 0'>
        <h1 style='color:#721c24;margin:0'>OvensHug</h1>
    </div>
    <div style='padding:20px;background:#fff;border:1px solid #ddd'>
        <h2>Order Status Update</h2>
        <p>Dear {model.CustomerName},</p>
        
        <div style='background:{statusColor};color:#fff;padding:15px;border-radius:4px;text-align:center;margin:20px 0'>
            <h3 style='margin:0'>{model.NewStatus}</h3>
        </div>

        <p>{model.StatusDescription}</p>
        {cancellationHtml}
        
        <div style='background:#f9f9f9;padding:15px;border-radius:4px;margin:20px 0'>
            <p><strong>Order Number:</strong> {model.OrderNumber}</p>
            <p><strong>Updated:</strong> {model.UpdatedAt}</p>
        </div>

        <p>
            <a href='{model.OrderDetailsUrl}' style='background:#007bff;color:#fff;padding:10px 20px;text-decoration:none;border-radius:4px'>
                View Order Details
            </a>
        </p>
    </div>
    <div style='padding:15px;background:#f0f0f0;text-align:center;font-size:12px;color:#666'>
        <p>Questions? Contact us at {model.SupportEmail}</p>
    </div>
</body>
</html>";

            await SendHtmlEmailAsync(toEmail, $"Order Update - {model.OrderNumber}: {model.NewStatus}", html, _options.From.Orders, _options.MessageStreams.Orders);
        }

        private async Task SendDeliveryNotificationHtmlAsync(string toEmail, DeliveryEmailModel model)
        {
            var driverInfo = !string.IsNullOrEmpty(model.DriverName)
                ? $"<p><strong>Driver:</strong> {model.DriverName}" +
                  (!string.IsNullOrEmpty(model.DriverPhone) ? $" ({model.DriverPhone})" : "") + "</p>"
                : "";

            var html = $@"
<!DOCTYPE html>
<html>
<head><meta charset='utf-8'></head>
<body style='font-family:Arial,sans-serif;max-width:600px;margin:0 auto;padding:20px'>
    <div style='background:#f8d7da;padding:20px;text-align:center;border-radius:8px 8px 0 0'>
        <h1 style='color:#721c24;margin:0'>OvensHug</h1>
    </div>
    <div style='padding:20px;background:#fff;border:1px solid #ddd'>
        <h2>Delivery Update</h2>
        <p>Dear {model.CustomerName},</p>
        
        <div style='background:#28a745;color:#fff;padding:15px;border-radius:4px;text-align:center;margin:20px 0'>
            <h3 style='margin:0'>{model.DeliveryStatus}</h3>
        </div>

        {driverInfo}
        
        <div style='background:#f9f9f9;padding:15px;border-radius:4px;margin:20px 0'>
            <p><strong>Order Number:</strong> {model.OrderNumber}</p>
        </div>

        <p>
            <a href='{model.OrderDetailsUrl}' style='background:#007bff;color:#fff;padding:10px 20px;text-decoration:none;border-radius:4px'>
                Track Your Order
            </a>
        </p>
    </div>
</body>
</html>";

            await SendHtmlEmailAsync(toEmail, $"Delivery Update - {model.OrderNumber}", html, _options.From.Orders, _options.MessageStreams.Orders);
        }

        private async Task SendPasswordResetHtmlAsync(string toEmail, PasswordResetEmailModel model)
        {
            var html = $@"
<!DOCTYPE html>
<html>
<head><meta charset='utf-8'></head>
<body style='font-family:Arial,sans-serif;max-width:600px;margin:0 auto;padding:20px'>
    <div style='background:#f8d7da;padding:20px;text-align:center;border-radius:8px 8px 0 0'>
        <h1 style='color:#721c24;margin:0'>OvensHug</h1>
    </div>
    <div style='padding:20px;background:#fff;border:1px solid #ddd'>
        <h2>Reset Your Password</h2>
        <p>Dear {model.FirstName},</p>
        <p>We received a request to reset your password. Click the button below to create a new password:</p>
        
        <p style='text-align:center;margin:30px 0'>
            <a href='{model.ResetUrl}' style='background:#dc3545;color:#fff;padding:12px 30px;text-decoration:none;border-radius:4px;font-weight:bold'>
                Reset Password
            </a>
        </p>
        
        <p style='color:#666;font-size:14px'>This link will expire in {model.ExpiryTime}.</p>
        <p style='color:#666;font-size:14px'>If you didn't request this, please ignore this email or contact support.</p>
    </div>
    <div style='padding:15px;background:#f0f0f0;text-align:center;font-size:12px;color:#666'>
        <p>Questions? Contact us at {model.SupportEmail}</p>
    </div>
</body>
</html>";

            await SendHtmlEmailAsync(toEmail, "Reset Your OvensHug Password", html, _options.From.Security, _options.MessageStreams.Security);
        }

        private async Task SendEmailVerificationHtmlAsync(string toEmail, EmailVerificationModel model)
        {
            var html = $@"
<!DOCTYPE html>
<html>
<head><meta charset='utf-8'></head>
<body style='font-family:Arial,sans-serif;max-width:600px;margin:0 auto;padding:20px'>
    <div style='background:#6b4f4b;padding:20px;text-align:center;border-radius:8px 8px 0 0'>
        <h1 style='color:#fff;margin:0'>OvensHug</h1>
    </div>
    <div style='padding:20px;background:#fff;border:1px solid #ddd'>
        <h2>Verify Your Email</h2>
        <p>Dear {model.FirstName},</p>
        <p>Welcome to OvensHug! Use this code to verify your email:</p>
        
        <div style='background:#D6C5B3;padding:20px;text-align:center;margin:20px 0;border-radius:8px'>
            <span style='font-size:32px;font-weight:bold;letter-spacing:8px;font-family:monospace;color:#6b4f4b'>{model.OtpCode}</span>
        </div>
        
        <p style='color:#666;font-size:14px'>This code expires in {model.ExpiryMinutes} minutes.</p>
        <p style='color:#dc3545;font-size:14px'><strong>Never share this code with anyone.</strong> OvensHug will never ask for your code.</p>
    </div>
    <div style='padding:15px;background:#f0f0f0;text-align:center;font-size:12px;color:#666'>
        <p>Didn't create an account? Ignore this email.</p>
    </div>
</body>
</html>";

            await SendHtmlEmailAsync(toEmail, "Verify Your OvensHug Email", html, _options.From.Security, _options.MessageStreams.Security);
        }

        private async Task SendLoginOtpHtmlAsync(string toEmail, LoginOtpEmailModel model)
        {
            var html = $@"
<!DOCTYPE html>
<html>
<head><meta charset='utf-8'></head>
<body style='font-family:Arial,sans-serif;max-width:600px;margin:0 auto;padding:20px'>
    <div style='background:#f8d7da;padding:20px;text-align:center;border-radius:8px 8px 0 0'>
        <h1 style='color:#721c24;margin:0'>OvensHug</h1>
    </div>
    <div style='padding:20px;background:#fff;border:1px solid #ddd'>
        <h2>Your Security Code</h2>
        <p>Dear {model.FirstName},</p>
        <p>Use this code to complete your sign-in:</p>
        
        <div style='background:#f0f0f0;padding:20px;text-align:center;margin:20px 0;border-radius:8px'>
            <span style='font-size:32px;font-weight:bold;letter-spacing:8px;font-family:monospace'>{model.OtpCode}</span>
        </div>
        
        <p style='color:#666;font-size:14px'>This code expires in {model.ExpiryMinutes} minutes.</p>
        <p style='color:#dc3545;font-size:14px'><strong>Never share this code with anyone.</strong> OvensHug will never ask for your code.</p>
    </div>
    <div style='padding:15px;background:#f0f0f0;text-align:center;font-size:12px;color:#666'>
        <p>If you didn't request this code, please contact us at {model.SupportEmail}</p>
    </div>
</body>
</html>";

            await SendHtmlEmailAsync(toEmail, "Your OvensHug Security Code", html, _options.From.Security, _options.MessageStreams.Security);
        }

        private async Task SendAccountLockoutHtmlAsync(string toEmail, AccountLockoutEmailModel model)
        {
            var html = $@"
<!DOCTYPE html>
<html>
<head><meta charset='utf-8'></head>
<body style='font-family:Arial,sans-serif;max-width:600px;margin:0 auto;padding:20px'>
    <div style='background:#dc3545;padding:20px;text-align:center;border-radius:8px 8px 0 0'>
        <h1 style='color:#fff;margin:0'>OvensHug Security Alert</h1>
    </div>
    <div style='padding:20px;background:#fff;border:1px solid #ddd'>
        <h2>Account Locked</h2>
        <p>Dear {model.FirstName},</p>
        <p>Your account has been locked due to multiple failed login attempts. This is a security measure to protect your account.</p>
        
        <div style='background:#fff3cd;padding:15px;border-radius:4px;margin:20px 0;border-left:4px solid #ffc107'>
            <p style='margin:0'><strong>What to do:</strong></p>
            <p style='margin:10px 0 0'>Contact our support team to unlock your account.</p>
        </div>

        <p style='text-align:center;margin:30px 0'>
            <a href='{model.UnlockUrl}' style='background:#007bff;color:#fff;padding:12px 30px;text-decoration:none;border-radius:4px;font-weight:bold'>
                Request Unlock
            </a>
        </p>
        
        <p style='color:#666;font-size:14px'>If this wasn't you, please contact us immediately.</p>
    </div>
    <div style='padding:15px;background:#f0f0f0;text-align:center;font-size:12px;color:#666'>
        <p>Contact support at {model.SupportEmail}</p>
    </div>
</body>
</html>";

            await SendHtmlEmailAsync(toEmail, "OvensHug Account Locked - Action Required", html, _options.From.Security, _options.MessageStreams.Security);
        }

        private async Task SendHtmlEmailAsync(string toEmail, string subject, string htmlBody, string from, string messageStream)
        {
            try
            {
                var message = new PostmarkMessage
                {
                    To = toEmail,
                    From = from,
                    Subject = subject,
                    HtmlBody = htmlBody,
                    TextBody = StripHtml(htmlBody),
                    MessageStream = messageStream,
                    TrackOpens = true
                };

                var result = await _client.SendMessageAsync(message);

                if (result.Status == PostmarkStatus.Success)
                {
                    _logger.LogInformation("Email sent to {Email}: {Subject}, MessageId: {MessageId}",
                        toEmail, subject, result.MessageID);
                }
                else
                {
                    _logger.LogWarning("Failed to send email to {Email}: {ErrorCode} - {Message}",
                        toEmail, result.ErrorCode, result.Message);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error sending email to {Email}: {Subject}", toEmail, subject);
            }
        }

        private static string StripHtml(string html)
        {
            return System.Text.RegularExpressions.Regex.Replace(html, "<[^>]*>", " ")
                .Replace("&nbsp;", " ")
                .Replace("  ", " ")
                .Trim();
        }

        /// <summary>
        /// Converts a JsonElement to a Dictionary that Postmark can properly serialize,
        /// including nested arrays and objects.
        /// </summary>
        private static Dictionary<string, object> ConvertJsonToDictionary(JsonElement element)
        {
            var dict = new Dictionary<string, object>();
            
            foreach (var prop in element.EnumerateObject())
            {
                dict[prop.Name] = ConvertJsonValue(prop.Value);
            }
            
            return dict;
        }

        private static object ConvertJsonValue(JsonElement element)
        {
            return element.ValueKind switch
            {
                JsonValueKind.Object => ConvertJsonToDictionary(element),
                JsonValueKind.Array => element.EnumerateArray().Select(ConvertJsonValue).ToList(),
                JsonValueKind.String => element.GetString() ?? string.Empty,
                JsonValueKind.Number => element.TryGetInt64(out var l) ? l : element.GetDouble(),
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                JsonValueKind.Null => null!,
                _ => element.ToString()
            };
        }
    }
}
