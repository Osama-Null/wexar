namespace OvensHug.DTOs.ResponseDTOs
{
    public class PaymentTransactionDTO
    {
        public int Id { get; set; }
        public int OrderId { get; set; }
        public string? ProviderTransactionId { get; set; }
        public int AttemptNumber { get; set; }
        public decimal Amount { get; set; }
        public string Status { get; set; } = null!;
        public string? FailureCode { get; set; }
        public string? FailureMessage { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
