namespace OvensHug.DTOs.ResponseDTOs
{
    public class RefundSummaryDTO
    {
        public bool Refundable { get; set; }
        public decimal TotalRefunded { get; set; }
        public string Status { get; set; } = "None"; // "None" | "Pending" | "PartiallyRefunded" | "Refunded" | "Failed"
    }
}
