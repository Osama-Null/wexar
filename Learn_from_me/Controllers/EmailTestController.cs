using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OvensHug.Models;
using OvensHug.Services;

namespace OvensHug.Controllers
{
    /// <summary>
    /// Test controller for email templates. Development only.
    /// DELETE THIS CONTROLLER BEFORE PRODUCTION.
    /// </summary>
    [ApiController]
    [Route("api/v1/test/email")]
    public class EmailTestController : ControllerBase
    {
        private readonly IEmailService _emailService;
        private readonly IConfiguration _configuration;
        private readonly ILogger<EmailTestController> _logger;

        public EmailTestController(
            IEmailService emailService,
            IConfiguration configuration,
            ILogger<EmailTestController> logger)
        {
            _emailService = emailService;
            _configuration = configuration;
            _logger = logger;
        }

        /// <summary>
        /// Test password reset email template
        /// </summary>
        [HttpPost("password-reset")]
        [AllowAnonymous]
        public async Task<IActionResult> TestPasswordReset([FromQuery] string email = "yourPersonalEmail@gmail.com")
        {
            if (!IsDevelopment()) return NotFound();

            await _emailService.SendPasswordResetEmailAsync(
                email,
                "https://ovenshugkw.com/reset-password?token=test-token-12345"
            );

            return Ok(new { message = $"Password reset email sent to {email}" });
        }

        /// <summary>
        /// Test email verification template
        /// </summary>
        [HttpPost("email-verification")]
        [AllowAnonymous]
        public async Task<IActionResult> TestEmailVerification([FromQuery] string email = "yourPersonalEmail@gmail.com")
        {
            if (!IsDevelopment()) return NotFound();

            await _emailService.SendEmailVerificationOtpAsync(
                email,
                "123456",
                10,
                "Sam"
            );

            return Ok(new { message = $"Email verification OTP sent to {email}" });
        }

        /// <summary>
        /// Test login OTP template
        /// </summary>
        [HttpPost("login-otp")]
        [AllowAnonymous]
        public async Task<IActionResult> TestLoginOtp([FromQuery] string email = "yourPersonalEmail@gmail.com")
        {
            if (!IsDevelopment()) return NotFound();

            await _emailService.SendLoginOtpAsync(
                email,
                "847291",
                5,
                "Sam"
            );

            return Ok(new { message = $"Login OTP email sent to {email}" });
        }

        /// <summary>
        /// Test account lockout template
        /// </summary>
        [HttpPost("account-lockout")]
        [AllowAnonymous]
        public async Task<IActionResult> TestAccountLockout([FromQuery] string email = "yourPersonalEmail@gmail.com")
        {
            if (!IsDevelopment()) return NotFound();

            await _emailService.SendAccountLockoutAsync(
                email,
                "Sam",
                "https://ovenshugkw.com/unlock-account?token=test-token-12345"
            );

            return Ok(new { message = $"Account lockout email sent to {email}" });
        }

        /// <summary>
        /// Test order confirmation template
        /// </summary>
        [HttpPost("order-confirmation")]
        [AllowAnonymous]
        public async Task<IActionResult> TestOrderConfirmation([FromQuery] string email = "yourPersonalEmail@gmail.com")
        {
            if (!IsDevelopment()) return NotFound();

            // Create mock order and customer
            var order = new Order
            {
                Id = 12345,
                ContactName = "Sam Walker",
                ContactEmail = email,
                OrderDate = DateTime.UtcNow,
                PaymentMethod = PaymentMethod.Online,
                IsPaid = true,
                TotalAmount = 15.500m,
                Note = "Please ring the doorbell twice",
                ShippingAddress = new ShippingAddress
                {
                    Governorate = "Hawalli",
                    Area = "Salmiya",
                    Block = "10",
                    Street = "Salem Al-Mubarak",
                    HouseNumber = "42"
                },
                OrderItems = new List<OrderItem>
                {
                    new OrderItem
                    {
                        Product = new Product { Name = "Chocolate Cake" },
                        Quantity = 1,
                        Price = 8.000m
                    },
                    new OrderItem
                    {
                        Product = new Product { Name = "Red Velvet Cupcakes (6 pcs)" },
                        Quantity = 2,
                        Price = 3.750m
                    }
                }
            };

            var customer = new Customer
            {
                Name = "Sam Walker",
                Email = email
            };

            await _emailService.SendOrderConfirmationAsync(email, order, customer);

            return Ok(new { message = $"Order confirmation email sent to {email}" });
        }

        /// <summary>
        /// Test order status update template
        /// </summary>
        [HttpPost("order-status")]
        [AllowAnonymous]
        public async Task<IActionResult> TestOrderStatusUpdate(
            [FromQuery] string email = "yourPersonalEmail@gmail.com",
            [FromQuery] string status = "Processing")
        {
            if (!IsDevelopment()) return NotFound();

            var order = new Order
            {
                Id = 12345,
                ContactName = "Sam Walker"
            };

            var orderStatus = Enum.Parse<OrderStatus>(status, true);

            await _emailService.SendOrderStatusUpdateAsync(
                email,
                order,
                orderStatus,
                orderStatus == OrderStatus.Cancelled ? "Customer requested cancellation" : null
            );

            return Ok(new { message = $"Order status update ({status}) email sent to {email}" });
        }

        /// <summary>
        /// Test delivery notification template
        /// </summary>
        [HttpPost("delivery-notification")]
        [AllowAnonymous]
        public async Task<IActionResult> TestDeliveryNotification([FromQuery] string email = "yourPersonalEmail@gmail.com")
        {
            if (!IsDevelopment()) return NotFound();

            var order = new Order
            {
                Id = 12345,
                ContactName = "Sam Walker"
            };

            await _emailService.SendDeliveryNotificationAsync(
                email,
                order,
                "Your order is out for delivery!",
                "Ahmed",
                "+965 9876 5432"
            );

            return Ok(new { message = $"Delivery notification email sent to {email}" });
        }

        private bool IsDevelopment()
        {
            var env = _configuration["ASPNETCORE_ENVIRONMENT"] ?? 
                      Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? 
                      "Production";
            return env.Equals("Development", StringComparison.OrdinalIgnoreCase);
        }
    }
}
