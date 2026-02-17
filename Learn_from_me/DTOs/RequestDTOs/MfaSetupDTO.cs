using System.ComponentModel.DataAnnotations;

namespace OvensHug.DTOs.RequestDTOs
{
    public class MfaSetupDTO
    {
        [Required(ErrorMessage = "Password is required to set up MFA")]
        public string Password { get; set; } = null!;
    }
}
