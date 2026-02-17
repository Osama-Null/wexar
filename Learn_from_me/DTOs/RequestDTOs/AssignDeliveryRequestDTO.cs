namespace OvensHug.DTOs.RequestDTOs
{
    /// <summary>
    /// Request used to assign a delivery agent to an order.  Only users with
    /// CanManageOrders permissions may call this endpoint.
    /// </summary>
    public class AssignDeliveryRequestDTO
    {
        public int OrderId { get; set; }
        public string DeliveryAgentId { get; set; } = null!;
    }
}
