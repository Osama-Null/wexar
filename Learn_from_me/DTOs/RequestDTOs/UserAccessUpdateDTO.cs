namespace OvensHug.DTOs.RequestDTOs
{
    public class UserAccessUpdateDTO
    {
        public bool? IsActive { get; set; }

        public bool? ForcePasswordReset { get; set; }
    }
}
