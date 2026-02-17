namespace OvensHug.Services
{
    public record PaymentHealthResult
    {
        public bool IsHealthy { get; init; }
        public string? Message { get; init; }
        public DateTime LastChecked { get; init; }
        public int? ResponseTimeMs { get; init; }
    }

    public interface IPaymentHealthService
    {
        Task<PaymentHealthResult> CheckHealthAsync(CancellationToken ct = default);
        Task<bool> IsHealthyAsync(CancellationToken ct = default);
    }
}
