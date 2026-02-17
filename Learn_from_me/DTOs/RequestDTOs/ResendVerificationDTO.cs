using System.ComponentModel.DataAnnotations;

namespace OvensHug.DTOs.RequestDTOs
{
    public class ResendVerificationDTO
    {
        [Required]
        public string Email { get; set; } = string.Empty;
    }
}
