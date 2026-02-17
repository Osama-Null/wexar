namespace OvensHug.DTOs.ResponseDTOs
{
    public class PaymentTransactionDetailDTO : PaymentTransactionDTO
    {
        public string? GatewayResponse { get; set; }
        public string? IdempotencyKey { get; set; }
    }
}
