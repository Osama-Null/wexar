namespace OvensHug.Models
{
    /// <summary>
    /// Join entity linking an OrderItem to a selected Option.
    /// Preserves the customer's option selections at the time of order creation.
    /// </summary>
    public class OrderItemOption
    {
        public int Id { get; set; }

        public int OrderItemId { get; set; }
        public OrderItem OrderItem { get; set; } = default!;

        public int OptionId { get; set; }
        public Option Option { get; set; } = default!;
    }
}
