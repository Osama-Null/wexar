namespace OvensHug.Services
{
    public interface ICorrelationIdAccessor
    {
        string? GetCorrelationId();
    }

    public class CorrelationIdAccessor : ICorrelationIdAccessor
    {
        private readonly IHttpContextAccessor _httpContextAccessor;

        public CorrelationIdAccessor(IHttpContextAccessor httpContextAccessor)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        public string? GetCorrelationId()
        {
            var context = _httpContextAccessor.HttpContext;
            if (context == null)
            {
                return null;
            }

            if (context.Items.TryGetValue("CorrelationId", out var correlationId) && correlationId is string id)
            {
                return id;
            }

            return context.TraceIdentifier;
        }
    }
}
