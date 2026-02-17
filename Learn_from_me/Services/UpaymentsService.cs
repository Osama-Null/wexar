using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace OvensHug.Services
{
    #region DTOs

    public class ChargeRequest
    {
        public required List<ChargeProduct> Products { get; set; }
        public required ChargeOrder Order { get; set; }
        public required ChargeCustomer Customer { get; set; }
        public string? PaymentGatewaySource { get; set; } = null;
        public string Language { get; set; } = "en";
        public string? ReferenceId { get; set; }
        public string? CustomerExtraData { get; set; }
    }

    public class ChargeProduct
    {
        public required string Name { get; set; }
        public string? Description { get; set; }
        public decimal Price { get; set; }
        public int Quantity { get; set; } = 1;
    }

    public class ChargeOrder
    {
        public required string Id { get; set; }
        public string? Reference { get; set; }
        public string? Description { get; set; }
        public string Currency { get; set; } = "KWD";
        public decimal Amount { get; set; }
    }

    public class ChargeCustomer
    {
        public required string UniqueId { get; set; }
        public required string Name { get; set; }
        public string? Email { get; set; }
        public string? Mobile { get; set; }
    }

    public class ChargeResult
    {
        public bool Success { get; set; }
        public string? PaymentLink { get; set; }
        public string? TrackId { get; set; }
        public string? ErrorMessage { get; set; }
    }

    public class PaymentStatusResult
    {
        public bool Success { get; set; }
        public bool IsCaptured { get; set; }
        public string? Result { get; set; }
        public string? RefundOrderId { get; set; }
        public string? TrackId { get; set; }
        public string? PaymentId { get; set; }
        public int? InvoiceId { get; set; }
        public decimal TotalPrice { get; set; }
        public string? CurrencyType { get; set; }
        public string? TransactionDate { get; set; }
        public string? ErrorMessage { get; set; }

        private string? _orderId;
        public string? OrderId
        {
            get => _orderId ?? OrderReference;
            set => _orderId = value;
        }

        private bool? _isPaid;
        public bool IsPaid
        {
            get => _isPaid ?? IsCaptured;
            set => _isPaid = value;
        }

        private string? _orderReference;
        public string? OrderReference
        {
            get => _orderReference ?? _orderId;
            set => _orderReference = value;
        }

        private decimal? _amount;
        public decimal Amount
        {
            get => _amount ?? TotalPrice;
            set => _amount = value;
        }

        private string? _currency;
        public string? Currency
        {
            get => _currency ?? CurrencyType;
            set => _currency = value;
        }

        public string? Status { get; set; }
        public string? TransactionId { get; set; }
    }

    public class RefundRequest
    {
        public required string OrderId { get; set; }
        public decimal TotalPrice { get; set; }
        public required string CustomerFirstName { get; set; }
        public string? CustomerEmail { get; set; }
        public string? CustomerMobileNumber { get; set; }
        public string? Reference { get; set; }
    }

    public class RefundResult
    {
        public bool Success { get; set; }
        public string? OrderId { get; set; }
        public string? RefundOrderId { get; set; }
        public string? RefundArn { get; set; }
        public string? ErrorMessage { get; set; }
    }

    #endregion

    #region API Response DTOs (internal)

    internal class UpaymentsApiResponse<T>
    {
        [JsonPropertyName("status")]
        public bool Status { get; set; }

        [JsonPropertyName("message")]
        public string? Message { get; set; }

        [JsonPropertyName("data")]
        public T? Data { get; set; }
    }

    internal class ChargeResponseData
    {
        [JsonPropertyName("link")]
        public string? Link { get; set; }

        [JsonPropertyName("trackId")]
        public string? TrackId { get; set; }
    }

    internal class PaymentStatusData
    {
        [JsonPropertyName("transaction")]
        public PaymentStatusTransaction? Transaction { get; set; }
    }

    internal class PaymentStatusTransaction
    {
        [JsonPropertyName("result")]
        public string? Result { get; set; }

        [JsonPropertyName("order_id")]
        public string? OrderId { get; set; }

        [JsonPropertyName("refund_order_id")]
        public string? RefundOrderId { get; set; }

        [JsonPropertyName("track_id")]
        public string? TrackId { get; set; }

        [JsonPropertyName("payment_id")]
        public string? PaymentId { get; set; }

        [JsonPropertyName("invoice_id")]
        public int? InvoiceId { get; set; }

        [JsonPropertyName("total_price")]
        public string? TotalPrice { get; set; }

        [JsonPropertyName("currency_type")]
        public string? CurrencyType { get; set; }

        [JsonPropertyName("transaction_date")]
        public string? TransactionDate { get; set; }

        [JsonPropertyName("reference")]
        public string? Reference { get; set; }

        [JsonPropertyName("merchant_requested_order_id")]
        public string? MerchantRequestedOrderId { get; set; }
    }

    internal class RefundResponseData
    {
        [JsonPropertyName("orderId")]
        public string? OrderId { get; set; }

        [JsonPropertyName("refundOrderId")]
        public string? RefundOrderId { get; set; }

        [JsonPropertyName("refundArn")]
        public string? RefundArn { get; set; }
    }

    #endregion

    public interface IUpaymentsService
    {
        Task<ChargeResult> CreateChargeAsync(ChargeRequest request);
        Task<PaymentStatusResult?> GetPaymentStatusAsync(string trackId);
        Task<RefundResult> CreateRefundAsync(RefundRequest request);
    }

    public class UpaymentsService : IUpaymentsService
    {
        private readonly HttpClient _httpClient;
        private readonly UpaymentsOptions _options;
        private readonly ILogger<UpaymentsService> _logger;
        private readonly IHttpContextAccessor? _httpContextAccessor;

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        public UpaymentsService(
            HttpClient httpClient,
            IOptions<UpaymentsOptions> options,
            ILogger<UpaymentsService> logger,
            IHttpContextAccessor? httpContextAccessor = null)
        {
            _httpClient = httpClient;
            _options = options.Value;
            _logger = logger;
            _httpContextAccessor = httpContextAccessor;

            _httpClient.BaseAddress = new Uri(_options.BaseUrl.TrimEnd('/') + "/");
            _httpClient.Timeout = TimeSpan.FromSeconds(_options.TimeoutSeconds);
        }

        public virtual async Task<ChargeResult> CreateChargeAsync(ChargeRequest request)
        {
            _logger.LogInformation("API Key configured: {HasKey}, Length: {Len}", 
                !string.IsNullOrEmpty(_options.ApiKey), _options.ApiKey?.Length ?? 0);
            
            if (string.IsNullOrEmpty(_options.ApiKey))
            {
                _logger.LogError("uPayments API key is not configured");
                return new ChargeResult
                {
                    Success = false,
                    ErrorMessage = "Payment service is not configured"
                };
            }

            // Build the payload - conditionally include paymentGateway for whitelabel mode
            // Non-whitelabel mode: omit paymentGateway to show all enabled payment methods
            // Whitelabel mode: include paymentGateway.src to go directly to specific payment method
            var paymentGatewaySource = request.PaymentGatewaySource ?? _options.DefaultPaymentGatewaySource;
            var useWhitelabel = _options.UseWhitelabel && !string.IsNullOrEmpty(paymentGatewaySource);
            
            _logger.LogInformation(
                "UPayments charge mode: UseWhitelabel={UseWhitelabel}, PaymentGatewaySource={Src}, ConfigUseWhitelabel={ConfigWhitelabel}",
                useWhitelabel, paymentGatewaySource ?? "(null)", _options.UseWhitelabel);
            
            object payload;
            if (useWhitelabel)
            {
                payload = new
                {
                    products = request.Products.Select(p => new
                    {
                        name = p.Name,
                        description = p.Description,
                        price = p.Price,
                        quantity = p.Quantity
                    }).ToList(),
                    order = new
                    {
                        id = request.Order.Id,
                        reference = request.Order.Reference,
                        description = request.Order.Description,
                        currency = request.Order.Currency,
                        amount = request.Order.Amount
                    },
                    paymentGateway = new
                    {
                        src = paymentGatewaySource
                    },
                    language = request.Language,
                    reference = new
                    {
                        id = request.ReferenceId ?? request.Order.Id
                    },
                    customer = new
                    {
                        uniqueId = request.Customer.UniqueId,
                        name = request.Customer.Name,
                        email = request.Customer.Email,
                        mobile = request.Customer.Mobile
                    },
                    returnUrl = _options.ReturnUrl,
                    cancelUrl = _options.CancelUrl,
                    notificationUrl = _options.NotificationUrl,
                    customerExtraData = request.CustomerExtraData
                };
            }
            else
            {
                // Non-whitelabel: omit paymentGateway to show all payment options
                payload = new
                {
                    products = request.Products.Select(p => new
                    {
                        name = p.Name,
                        description = p.Description,
                        price = p.Price,
                        quantity = p.Quantity
                    }).ToList(),
                    order = new
                    {
                        id = request.Order.Id,
                        reference = request.Order.Reference,
                        description = request.Order.Description,
                        currency = request.Order.Currency,
                        amount = request.Order.Amount
                    },
                    language = request.Language,
                    reference = new
                    {
                        id = request.ReferenceId ?? request.Order.Id
                    },
                    customer = new
                    {
                        uniqueId = request.Customer.UniqueId,
                        name = request.Customer.Name,
                        email = request.Customer.Email,
                        mobile = request.Customer.Mobile
                    },
                    returnUrl = _options.ReturnUrl,
                    cancelUrl = _options.CancelUrl,
                    notificationUrl = _options.NotificationUrl,
                    customerExtraData = request.CustomerExtraData
                };
            }

            try
            {
                using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "charge");
                ConfigureRequest(httpRequest);
                httpRequest.Content = JsonContent.Create(payload, options: JsonOptions);

                // Debug: log the full payload being sent
                var payloadJson = JsonSerializer.Serialize(payload, JsonOptions);
                _logger.LogInformation("Creating charge for order {OrderId}, BaseUrl={BaseUrl}, Payload={Payload}", 
                    request.Order.Id, _httpClient.BaseAddress, payloadJson);

                var response = await _httpClient.SendAsync(httpRequest);
                var responseContent = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning(
                        "uPayments charge request failed with status {StatusCode}: {Response}",
                        response.StatusCode,
                        responseContent);

                    // Try to extract a more helpful error message from the response
                    string errorDetail = response.StatusCode.ToString();
                    try
                    {
                        var errorResponse = JsonSerializer.Deserialize<UpaymentsApiResponse<object>>(responseContent, JsonOptions);
                        if (!string.IsNullOrEmpty(errorResponse?.Message))
                        {
                            errorDetail = errorResponse.Message;
                        }
                    }
                    catch { /* Ignore deserialization errors */ }

                    return new ChargeResult
                    {
                        Success = false,
                        ErrorMessage = $"Payment initiation failed: {errorDetail}"
                    };
                }

                var result = JsonSerializer.Deserialize<UpaymentsApiResponse<ChargeResponseData>>(
                    responseContent, JsonOptions);

                if (result == null || !result.Status || result.Data == null)
                {
                    _logger.LogWarning(
                        "uPayments charge response indicates failure: {Message}",
                        result?.Message ?? "Unknown error");

                    return new ChargeResult
                    {
                        Success = false,
                        ErrorMessage = result?.Message ?? "Payment initiation failed"
                    };
                }

                _logger.LogInformation(
                    "Charge created successfully for order {OrderId}, TrackId: {TrackId}",
                    request.Order.Id,
                    result.Data.TrackId);

                return new ChargeResult
                {
                    Success = true,
                    PaymentLink = result.Data.Link,
                    TrackId = result.Data.TrackId
                };
            }
            catch (TaskCanceledException ex) when (ex.InnerException is TimeoutException)
            {
                _logger.LogError(ex, "uPayments charge request timed out for order {OrderId}", request.Order.Id);
                return new ChargeResult
                {
                    Success = false,
                    ErrorMessage = "Payment service timeout"
                };
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(ex, "uPayments charge request failed for order {OrderId}", request.Order.Id);
                return new ChargeResult
                {
                    Success = false,
                    ErrorMessage = "Payment service unavailable"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error during charge creation for order {OrderId}", request.Order.Id);
                return new ChargeResult
                {
                    Success = false,
                    ErrorMessage = "An unexpected error occurred"
                };
            }
        }

        public virtual async Task<PaymentStatusResult?> GetPaymentStatusAsync(string trackId)
        {
            if (string.IsNullOrEmpty(_options.ApiKey))
            {
                _logger.LogError("uPayments API key is not configured");
                return new PaymentStatusResult
                {
                    Success = false,
                    ErrorMessage = "Payment service is not configured"
                };
            }

            try
            {
                using var httpRequest = new HttpRequestMessage(HttpMethod.Get, $"get-payment-status/{trackId}");
                ConfigureRequest(httpRequest);

                _logger.LogInformation("Checking payment status for TrackId: {TrackId}", trackId);

                var response = await _httpClient.SendAsync(httpRequest);
                var responseContent = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    // Use Debug level for health probe (expected 404), Warning for real transactions
                    var isHealthProbe = trackId == "health-check-probe";
                    if (isHealthProbe)
                    {
                        _logger.LogDebug(
                            "Health probe status check returned {StatusCode} (expected for probe)",
                            response.StatusCode);
                    }
                    else
                    {
                        _logger.LogWarning(
                            "uPayments status request failed with status {StatusCode}: {Response}",
                            response.StatusCode,
                            responseContent);
                    }

                    return new PaymentStatusResult
                    {
                        Success = false,
                        ErrorMessage = $"Status check failed: {response.StatusCode}"
                    };
                }

                var result = JsonSerializer.Deserialize<UpaymentsApiResponse<PaymentStatusData>>(
                    responseContent, JsonOptions);

                if (result == null || !result.Status || result.Data?.Transaction == null)
                {
                    _logger.LogWarning(
                        "uPayments status response indicates failure: {Message}",
                        result?.Message ?? "Unknown error");

                    return null;
                }

                var txn = result.Data.Transaction;
                decimal.TryParse(txn.TotalPrice, out var totalPrice);

                var statusResult = new PaymentStatusResult
                {
                    Success = true,
                    IsCaptured = string.Equals(txn.Result, "CAPTURED", StringComparison.OrdinalIgnoreCase),
                    Result = txn.Result,
                    OrderId = txn.OrderId,
                    RefundOrderId = txn.RefundOrderId,
                    TrackId = txn.TrackId,
                    PaymentId = txn.PaymentId,
                    InvoiceId = txn.InvoiceId,
                    TotalPrice = totalPrice,
                    CurrencyType = txn.CurrencyType,
                    TransactionDate = txn.TransactionDate,
                    // Use reference or merchant_requested_order_id for our order ID
                    OrderReference = txn.Reference ?? txn.MerchantRequestedOrderId
                };

                _logger.LogInformation(
                    "Payment status for TrackId {TrackId}: {Result}",
                    trackId,
                    txn.Result);

                return statusResult;
            }
            catch (TaskCanceledException ex) when (ex.InnerException is TimeoutException)
            {
                _logger.LogError(ex, "uPayments status request timed out for TrackId {TrackId}", trackId);
                return new PaymentStatusResult
                {
                    Success = false,
                    ErrorMessage = "Payment service timeout"
                };
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(ex, "uPayments status request failed for TrackId {TrackId}", trackId);
                return new PaymentStatusResult
                {
                    Success = false,
                    ErrorMessage = "Payment service unavailable"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error during status check for TrackId {TrackId}", trackId);
                return new PaymentStatusResult
                {
                    Success = false,
                    ErrorMessage = "An unexpected error occurred"
                };
            }
        }

        public virtual async Task<RefundResult> CreateRefundAsync(RefundRequest request)
        {
            if (string.IsNullOrEmpty(_options.ApiKey))
            {
                _logger.LogError("uPayments API key is not configured");
                return new RefundResult
                {
                    Success = false,
                    ErrorMessage = "Payment service is not configured"
                };
            }

            var payload = new
            {
                orderId = request.OrderId,
                totalPrice = request.TotalPrice,
                customerFirstName = request.CustomerFirstName,
                customerEmail = request.CustomerEmail,
                customerMobileNumber = request.CustomerMobileNumber,
                reference = request.Reference,
                notifyUrl = _options.NotificationUrl
            };

            try
            {
                using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "create-refund");
                ConfigureRequest(httpRequest);
                httpRequest.Content = JsonContent.Create(payload, options: JsonOptions);

                _logger.LogInformation("Creating refund for order {OrderId}", request.OrderId);

                var response = await _httpClient.SendAsync(httpRequest);
                var responseContent = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning(
                        "uPayments refund request failed with status {StatusCode}: {Response}",
                        response.StatusCode,
                        responseContent);

                    return new RefundResult
                    {
                        Success = false,
                        ErrorMessage = $"Refund failed: {response.StatusCode}"
                    };
                }

                var result = JsonSerializer.Deserialize<UpaymentsApiResponse<RefundResponseData>>(
                    responseContent, JsonOptions);

                if (result == null || !result.Status || result.Data == null)
                {
                    _logger.LogWarning(
                        "uPayments refund response indicates failure: {Message}",
                        result?.Message ?? "Unknown error");

                    return new RefundResult
                    {
                        Success = false,
                        ErrorMessage = result?.Message ?? "Refund failed"
                    };
                }

                _logger.LogInformation(
                    "Refund created successfully for order {OrderId}, RefundOrderId: {RefundOrderId}",
                    request.OrderId,
                    result.Data.RefundOrderId);

                return new RefundResult
                {
                    Success = true,
                    OrderId = result.Data.OrderId,
                    RefundOrderId = result.Data.RefundOrderId,
                    RefundArn = result.Data.RefundArn
                };
            }
            catch (TaskCanceledException ex) when (ex.InnerException is TimeoutException)
            {
                _logger.LogError(ex, "uPayments refund request timed out for order {OrderId}", request.OrderId);
                return new RefundResult
                {
                    Success = false,
                    ErrorMessage = "Payment service timeout"
                };
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(ex, "uPayments refund request failed for order {OrderId}", request.OrderId);
                return new RefundResult
                {
                    Success = false,
                    ErrorMessage = "Payment service unavailable"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error during refund for order {OrderId}", request.OrderId);
                return new RefundResult
                {
                    Success = false,
                    ErrorMessage = "An unexpected error occurred"
                };
            }
        }

        private void ConfigureRequest(HttpRequestMessage request)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            var correlationId = _httpContextAccessor?.HttpContext?.TraceIdentifier;
            if (!string.IsNullOrEmpty(correlationId))
            {
                request.Headers.Add("X-Correlation-ID", correlationId);
            }
        }
    }
}
