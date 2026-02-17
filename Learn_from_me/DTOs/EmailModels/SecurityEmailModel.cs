namespace OvensHug.DTOs.EmailModels
{
    public class PasswordResetEmailModel
    {
        public string FirstName { get; set; } = string.Empty;
        public string ResetUrl { get; set; } = string.Empty;
        public string ExpiryTime { get; set; } = string.Empty;
        public string SupportEmail { get; set; } = string.Empty;
    }

    public class EmailVerificationModel
    {
        public string FirstName { get; set; } = string.Empty;
        public string OtpCode { get; set; } = string.Empty;
        public int ExpiryMinutes { get; set; }
        public string SupportEmail { get; set; } = string.Empty;
    }

    public class LoginOtpEmailModel
    {
        public string FirstName { get; set; } = string.Empty;
        public string OtpCode { get; set; } = string.Empty;
        public int ExpiryMinutes { get; set; }
        public string SupportEmail { get; set; } = string.Empty;
    }

    public class AccountLockoutEmailModel
    {
        public string FirstName { get; set; } = string.Empty;
        public string UnlockUrl { get; set; } = string.Empty;
        public string SupportEmail { get; set; } = string.Empty;
    }
}
