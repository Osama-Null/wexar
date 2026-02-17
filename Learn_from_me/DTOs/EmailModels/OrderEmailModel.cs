namespace OvensHug.DTOs.EmailModels
{
    public class OrderEmailModel
    {
        public string OrderNumber { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public string OrderDate { get; set; } = string.Empty;
        public string PaymentMethod { get; set; } = string.Empty;
        public bool IsPaid { get; set; }
        public string TotalAmount { get; set; } = string.Empty;
        public string Currency { get; set; } = "KWD";
        public string? Notes { get; set; }
        public string OrderDetailsUrl { get; set; } = string.Empty;
        public string SupportEmail { get; set; } = string.Empty;
        public List<OrderItemEmailModel> Items { get; set; } = new();
        public DeliveryAddressEmailModel? DeliveryAddress { get; set; }
    }

    public class OrderItemEmailModel
    {
        public string ProductName { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public string Price { get; set; } = string.Empty;
        public List<string> SelectedOptions { get; set; } = new();
    }

    public class DeliveryAddressEmailModel
    {
        public string Governorate { get; set; } = string.Empty;
        public string Area { get; set; } = string.Empty;
        public string Block { get; set; } = string.Empty;
        public string Street { get; set; } = string.Empty;
        public string HouseNumber { get; set; } = string.Empty;
        public string? AdditionalInfo { get; set; }
    }

    public class OrderStatusEmailModel
    {
        public string OrderNumber { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public string NewStatus { get; set; } = string.Empty;
        public string StatusDescription { get; set; } = string.Empty;
        public string UpdatedAt { get; set; } = string.Empty;
        public string? CancellationReason { get; set; }
        public string OrderDetailsUrl { get; set; } = string.Empty;
        public string SupportEmail { get; set; } = string.Empty;
    }

    public class DeliveryEmailModel
    {
        public string OrderNumber { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public string DeliveryStatus { get; set; } = string.Empty;
        public string? DriverName { get; set; }
        public string? DriverPhone { get; set; }
        public string OrderDetailsUrl { get; set; } = string.Empty;
    }
}
