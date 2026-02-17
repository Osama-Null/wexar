using System.Text.Json.Serialization;

namespace OvensHug.DTOs.RequestDTOs
{
    public class UpaymentsWebhookDTO
    {
        [JsonPropertyName("result")]
        public string? Result { get; set; }

        [JsonPropertyName("order_id")]
        public string? OrderId { get; set; }  // uPayments order ID

        [JsonPropertyName("payment_id")]
        public string? PaymentId { get; set; }

        [JsonPropertyName("invoice_id")]
        public int? InvoiceId { get; set; }

        [JsonPropertyName("track_id")]
        public string? TrackId { get; set; }

        [JsonPropertyName("tran_id")]
        public string? TranId { get; set; }

        [JsonPropertyName("ref")]
        public string? Ref { get; set; }

        [JsonPropertyName("auth")]
        public string? Auth { get; set; }

        [JsonPropertyName("post_date")]
        public string? PostDate { get; set; }

        [JsonPropertyName("transaction_date")]
        public string? TransactionDate { get; set; }

        [JsonPropertyName("requested_order_id")]
        public string? RequestedOrderId { get; set; }  // Our order ID

        [JsonPropertyName("total_price")]
        public string? TotalPrice { get; set; }

        [JsonPropertyName("currency_type")]
        public string? CurrencyType { get; set; }

        [JsonPropertyName("payment_type")]
        public string? PaymentType { get; set; }

        [JsonPropertyName("error_message")]
        public string? ErrorMessage { get; set; }

        [JsonPropertyName("refund_order_id")]
        public string? RefundOrderId { get; set; }

        [JsonPropertyName("refund_arn")]
        public string? RefundArn { get; set; }
    }
}
