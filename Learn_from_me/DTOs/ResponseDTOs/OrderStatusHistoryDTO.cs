namespace OvensHug.DTOs.ResponseDTOs
{
    public class OrderStatusHistoryDTO
    {
        public OrderStatus Status { get; set; }
        public DateTime ChangedAt { get; set; }
    }
}
