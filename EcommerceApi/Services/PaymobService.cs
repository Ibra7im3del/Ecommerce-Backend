using EcommerceApi.Entities;
using Microsoft.Extensions.Options;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace EcommerceApi.Services
{
    public class HostedPaymentSession
    {
        public bool Success { get; set; }
        public string PaymentUrl { get; set; } = string.Empty;
        public string PaymentOrderId { get; set; } = string.Empty;
        public string ErrorMessage { get; set; } = string.Empty;
    }

    // تكامل Paymob (Intention API + Unified Checkout): العميل بيتحوّل لصفحة Paymob ويدفع هناك،
    // وبيانات البطاقة مبتعدّيش على السيرفر بتاعنا خالص. التأكيد بييجي من الـ webhook.
    public class PaymobService
    {
        private readonly HttpClient _http;
        private readonly PaymobOptions _options;
        private readonly ILogger<PaymobService> _logger;

        // الحقول اللي Paymob بتحسب عليها الـ HMAC بالترتيب ده بالظبط (من وثائق Paymob)
        private static readonly string[] HmacFields =
        {
            "amount_cents", "created_at", "currency", "error_occured", "has_parent_transaction",
            "id", "integration_id", "is_3d_secure", "is_auth", "is_capture", "is_refunded",
            "is_standalone_payment", "is_voided", "order.id", "owner", "pending",
            "source_data.pan", "source_data.sub_type", "source_data.type", "success"
        };

        public PaymobService(HttpClient http, IOptions<PaymobOptions> options, ILogger<PaymobService> logger)
        {
            _http = http;
            _options = options.Value;
            _logger = logger;
        }

        public bool IsConfigured =>
            !string.IsNullOrWhiteSpace(_options.SecretKey) &&
            !string.IsNullOrWhiteSpace(_options.PublicKey) &&
            !string.IsNullOrWhiteSpace(_options.HmacSecret) &&
            _options.IntegrationId > 0 &&
            !string.IsNullOrWhiteSpace(_options.FrontendBaseUrl) &&
            !string.IsNullOrWhiteSpace(_options.NotificationUrl);

        public async Task<HostedPaymentSession> CreateSessionAsync(Order order, string buyerEmail)
        {
            var amountCents = ToCents(order.Subtotal);
            var address = order.ShipToAddress;

            // مرجع فريد لكل محاولة دفع (رقم الطلب في الأول)
            var reference = $"{order.Id}-{Guid.NewGuid():N}";
            reference = reference[..Math.Min(40, reference.Length)];

            var payload = new
            {
                amount = amountCents,
                currency = "EGP",
                payment_methods = new[] { _options.IntegrationId },
                items = order.orderItems.Select(i => new
                {
                    name = Truncate(i.ProductName, 50),
                    amount = ToCents(i.UnitPrice),
                    quantity = i.Quantity
                }).ToList(),
                billing_data = new
                {
                    first_name = OrNa(address.FirstName),
                    last_name = OrNa(address.LastName),
                    email = buyerEmail,
                    phone_number = OrNa(order.PhoneNumber),
                    street = OrNa(Truncate(address.Street, 100)),
                    city = OrNa(address.City),
                    state = OrNa(address.State),
                    country = "EG",
                    postal_code = OrNa(address.ZipCode)
                },
                special_reference = reference,
                notification_url = _options.NotificationUrl,
                redirection_url = $"{_options.FrontendBaseUrl.TrimEnd('/')}/payment/result?order={order.Id}"
            };

            try
            {
                using var request = new HttpRequestMessage(
                    HttpMethod.Post, $"{_options.BaseUrl.TrimEnd('/')}/v1/intention/");
                request.Headers.Authorization = new AuthenticationHeaderValue("Token", _options.SecretKey);
                request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

                using var response = await _http.SendAsync(request);
                var body = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogError("Paymob create intention failed ({Status}): {Body}", (int)response.StatusCode, body);
                    return new HostedPaymentSession { ErrorMessage = "Could not start the payment." };
                }

                using var doc = JsonDocument.Parse(body);
                var root = doc.RootElement;

                var clientSecret = root.TryGetProperty("client_secret", out var cs) ? cs.GetString() : null;
                if (string.IsNullOrWhiteSpace(clientSecret))
                {
                    _logger.LogError("Paymob response had no client_secret: {Body}", body);
                    return new HostedPaymentSession { ErrorMessage = "Could not start the payment." };
                }

                var paymobOrderId = root.TryGetProperty("intention_order_id", out var oid) ? oid.ToString() : string.Empty;

                var url = $"{_options.BaseUrl.TrimEnd('/')}/unifiedcheckout/" +
                          $"?publicKey={Uri.EscapeDataString(_options.PublicKey)}" +
                          $"&clientSecret={Uri.EscapeDataString(clientSecret)}";

                return new HostedPaymentSession
                {
                    Success = true,
                    PaymentUrl = url,
                    PaymentOrderId = paymobOrderId
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Paymob create intention threw an exception.");
                return new HostedPaymentSession { ErrorMessage = "Could not start the payment." };
            }
        }

        // التحقق من توقيع الـ callback (HMAC-SHA512 على 20 حقل متجمعين من غير فواصل)
        public bool VerifyHmac(JsonElement obj, string? receivedHmac)
        {
            if (string.IsNullOrWhiteSpace(receivedHmac) || string.IsNullOrWhiteSpace(_options.HmacSecret))
                return false;

            var concatenated = new StringBuilder();
            foreach (var field in HmacFields)
                concatenated.Append(ReadPath(obj, field));

            using var hmac = new HMACSHA512(Encoding.UTF8.GetBytes(_options.HmacSecret));
            var computed = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(concatenated.ToString())))
                .ToLowerInvariant();

            var expectedBytes = Encoding.UTF8.GetBytes(computed);
            var receivedBytes = Encoding.UTF8.GetBytes(receivedHmac.Trim().ToLowerInvariant());

            return expectedBytes.Length == receivedBytes.Length &&
                   CryptographicOperations.FixedTimeEquals(expectedBytes, receivedBytes);
        }

        public static string ReadPath(JsonElement element, string path)
        {
            var current = element;
            foreach (var part in path.Split('.'))
            {
                if (current.ValueKind != JsonValueKind.Object || !current.TryGetProperty(part, out var next))
                    return string.Empty;
                current = next;
            }

            return current.ValueKind switch
            {
                JsonValueKind.String => current.GetString() ?? string.Empty,
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                JsonValueKind.Null => string.Empty,
                JsonValueKind.Undefined => string.Empty,
                _ => current.GetRawText()
            };
        }

        public static long ToCents(decimal amount) => (long)Math.Round(amount * 100m, MidpointRounding.AwayFromZero);

        private static string Truncate(string value, int max) =>
            string.IsNullOrEmpty(value) ? string.Empty : (value.Length <= max ? value : value[..max]);

        private static string OrNa(string? value) => string.IsNullOrWhiteSpace(value) ? "NA" : value.Trim();
    }
}
