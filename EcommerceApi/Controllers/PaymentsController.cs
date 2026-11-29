using EcommerceApi.Data;
using EcommerceApi.Entities;
using EcommerceApi.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace EcommerceApi.Controllers
{
    [Route("api/payments")]
    [ApiController]
    public class PaymentsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly IPaymentGateway _demoGateway;
        private readonly PaymobService _paymob;
        private readonly PaymentSettings _paymentSettings;
        private readonly ILogger<PaymentsController> _logger;

        public PaymentsController(
            ApplicationDbContext context,
            IPaymentGateway demoGateway,
            PaymobService paymob,
            PaymentSettings paymentSettings,
            ILogger<PaymentsController> logger)
        {
            _context = context;
            _demoGateway = demoGateway;
            _paymob = paymob;
            _paymentSettings = paymentSettings;
            _logger = logger;
        }

        // GET: api/payments/config  (الفرونت بيسأل منه إيه طرق الدفع المتاحة)
        // mode: "hosted" = التحويل لصفحة Paymob، "direct" = فورم تجريبي جوه الموقع
        [HttpGet("config")]
        public IActionResult GetConfig()
        {
            return Ok(new
            {
                cashEnabled = true,
                cardEnabled = _paymentSettings.CardAvailable,
                mode = _paymentSettings.IsHosted ? "hosted" : "direct",
                demoMode = !_paymentSettings.IsHosted && _demoGateway.IsDemo
            });
        }

        // POST: api/payments/paymob/webhook  (Paymob بتنده عليه بعد كل عملية دفع)
        [HttpPost("paymob/webhook")]
        public async Task<IActionResult> PaymobWebhook([FromBody] JsonElement body)
        {
            if (!_paymentSettings.IsHosted || !_paymob.IsConfigured)
                return NotFound();

            if (body.ValueKind != JsonValueKind.Object || !body.TryGetProperty("obj", out var obj))
                return BadRequest(new { message = "Invalid payload" });

            var hmac = Request.Query["hmac"].ToString();
            if (!_paymob.VerifyHmac(obj, hmac))
            {
                _logger.LogWarning("Paymob webhook rejected: invalid HMAC.");
                return BadRequest(new { message = "Invalid signature" });
            }

            var paymobOrderId = PaymobService.ReadPath(obj, "order.id");

            Order? order = null;
            if (!string.IsNullOrEmpty(paymobOrderId))
            {
                order = await _context.orders
                    .Include(o => o.orderItems)
                    .FirstOrDefaultAsync(o => o.PaymentReference == paymobOrderId);
            }

            if (order == null)
            {
                // احتياطي: رقم الطلب عندنا بيبدأ بيه الـ special_reference
                var merchantRef = PaymobService.ReadPath(obj, "order.merchant_order_id");
                var idPart = merchantRef.Split('-')[0];
                if (int.TryParse(idPart, out var orderId))
                {
                    order = await _context.orders
                        .Include(o => o.orderItems)
                        .FirstOrDefaultAsync(o => o.Id == orderId);
                }
            }

            if (order == null)
            {
                _logger.LogWarning("Paymob webhook: no matching order for Paymob order {PaymobOrderId}.", paymobOrderId);
                return Ok(); // رد 200 عشان Paymob متفضلش تعيد الإرسال
            }

            var success = PaymobService.ReadPath(obj, "success") == "true";
            var pending = PaymobService.ReadPath(obj, "pending") == "true";

            if (success && !pending)
            {
                var paidCents = long.TryParse(PaymobService.ReadPath(obj, "amount_cents"), out var cents) ? cents : -1;
                if (paidCents != PaymobService.ToCents(order.Subtotal))
                {
                    _logger.LogError("Paymob webhook: amount mismatch for order {OrderId} (paid {Paid}, expected {Expected}).",
                        order.Id, paidCents, PaymobService.ToCents(order.Subtotal));
                    return Ok();
                }

                if (order.Status == OrderStatus.AwaitingPayment || order.Status == OrderStatus.PaymentFailed)
                {
                    var stockWasReleased = order.Status == OrderStatus.PaymentFailed;

                    order.Status = OrderStatus.PaymentReceived;
                    order.CardLast4 = PaymobService.ReadPath(obj, "source_data.pan");
                    order.CardBrand = PaymobService.ReadPath(obj, "source_data.sub_type");

                    if (stockWasReleased)
                    {
                        var error = await StockHelper.TryReserveAsync(_context, order);
                        if (error != null)
                            _logger.LogWarning("Order {OrderId} was paid after its stock was released: {Error}", order.Id, error);
                    }
                }
            }
            else if (!success && !pending)
            {
                if (order.Status == OrderStatus.AwaitingPayment)
                {
                    order.Status = OrderStatus.PaymentFailed;
                    await StockHelper.RestoreAsync(_context, order);
                }
            }
            else if (order.Status == OrderStatus.Cancelled)
            {
                _logger.LogWarning("Order {OrderId} was paid after being cancelled; a refund is needed.", order.Id);
            }

            await _context.SaveChangesAsync();
            return Ok();
        }
    }
}
