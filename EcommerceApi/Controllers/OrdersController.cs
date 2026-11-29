using EcommerceApi.Constants;
using EcommerceApi.Data;
using EcommerceApi.DTOs;
using EcommerceApi.Entities;
using EcommerceApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace EcommerceApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class OrdersController : ControllerBase
    {
        // طلب بالبطاقة مستني الدفع أكتر من المدة دي بيتحوّل لـ "فشل الدفع" والمخزون بيرجع
        private static readonly TimeSpan PaymentTimeout = TimeSpan.FromMinutes(60);

        private readonly ApplicationDbContext _context;
        private readonly IPaymentGateway _demoGateway;
        private readonly PaymobService _paymob;
        private readonly PaymentSettings _paymentSettings;

        public OrdersController(
            ApplicationDbContext context,
            IPaymentGateway demoGateway,
            PaymobService paymob,
            PaymentSettings paymentSettings)
        {
            _context = context;
            _demoGateway = demoGateway;
            _paymob = paymob;
            _paymentSettings = paymentSettings;
        }

        // POST: api/orders
        // السعر والاسم والصورة بتتجاب من الداتابيز، والكلاينت يبعت ProductId و Quantity بس
        [HttpPost]
        public async Task<IActionResult> CreateOrder([FromBody] OrderCreateDto dto)
        {
            var userEmail = User.FindFirstValue(ClaimTypes.Email);
            if (string.IsNullOrEmpty(userEmail))
                return Unauthorized();

            if (!Enum.TryParse<PaymentMethod>(dto.PaymentMethod, true, out var paymentMethod) ||
                !Enum.IsDefined(paymentMethod))
                return BadRequest(new { message = "Invalid payment method." });

            var hosted = _paymentSettings.IsHosted;

            if (paymentMethod == PaymentMethod.Card)
            {
                if (!_paymentSettings.CardAvailable)
                    return BadRequest(new { message = "Card payment is currently unavailable." });

                if (!hosted && dto.Card == null)
                    return BadRequest(new { message = "Card details are required." });
            }

            // دمج المنتجات المكررة في الطلب
            var requested = dto.Items
                .GroupBy(i => i.ProductId)
                .Select(g => new { ProductId = g.Key, Quantity = g.Sum(x => x.Quantity) })
                .ToList();

            var ids = requested.Select(r => r.ProductId).ToList();
            var products = await _context.Products
                .Where(p => ids.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id);

            var orderItems = new List<OrderItem>();

            foreach (var r in requested)
            {
                if (!products.TryGetValue(r.ProductId, out var product))
                    return BadRequest(new { message = $"Product {r.ProductId} was not found." });

                if (product.StockQuantity < r.Quantity)
                    return BadRequest(new
                    {
                        message = $"Not enough stock for \"{product.Name}\". Available: {product.StockQuantity}."
                    });

                product.StockQuantity -= r.Quantity;

                orderItems.Add(new OrderItem
                {
                    ProductId = product.Id,
                    ProductName = product.Name,
                    PictureUrl = product.PictureUrl,
                    UnitPrice = product.Price,
                    Quantity = r.Quantity
                });
            }

            var subtotal = orderItems.Sum(i => i.UnitPrice * i.Quantity);

            // الوضع التجريبي: سحب مباشر، ولو فشل مفيش طلب بيتعمل ولا مخزون بيتخصم
            var demoResult = new PaymentResult();
            if (paymentMethod == PaymentMethod.Card && !hosted)
            {
                demoResult = await _demoGateway.ChargeAsync(subtotal, "EGP", new CardDetails
                {
                    CardHolder = dto.Card!.CardHolder,
                    CardNumber = dto.Card.CardNumber,
                    ExpiryMonth = dto.Card.ExpiryMonth,
                    ExpiryYear = dto.Card.ExpiryYear,
                    Cvv = dto.Card.Cvv
                });

                if (!demoResult.Success)
                    return BadRequest(new
                    {
                        message = string.IsNullOrWhiteSpace(demoResult.ErrorMessage)
                            ? "Payment failed."
                            : demoResult.ErrorMessage
                    });
            }

            var status = paymentMethod == PaymentMethod.CashOnDelivery
                ? OrderStatus.Pending
                : hosted ? OrderStatus.AwaitingPayment : OrderStatus.PaymentReceived;

            var order = new Order
            {
                BuyerEmail = userEmail,
                PhoneNumber = dto.PhoneNumber.Trim(),
                ShipToAddress = new Address
                {
                    FirstName = dto.ShippingAddress.FirstName.Trim(),
                    LastName = dto.ShippingAddress.LastName.Trim(),
                    Street = dto.ShippingAddress.Street.Trim(),
                    City = dto.ShippingAddress.City.Trim(),
                    State = dto.ShippingAddress.State?.Trim() ?? string.Empty,
                    ZipCode = dto.ShippingAddress.ZipCode?.Trim() ?? string.Empty,
                    Country = string.IsNullOrWhiteSpace(dto.ShippingAddress.Country)
                        ? "Egypt"
                        : dto.ShippingAddress.Country.Trim()
                },
                orderItems = orderItems,
                Subtotal = subtotal,
                OrderDate = DateTime.UtcNow,
                PaymentMethod = paymentMethod,
                PaymentReference = demoResult.Reference,
                CardBrand = demoResult.CardBrand,
                CardLast4 = demoResult.CardLast4,
                Status = status
            };

            _context.orders.Add(order);
            await _context.SaveChangesAsync(); // الطلب وخصم المخزون في نفس الـ transaction

            string? paymentUrl = null;

            if (paymentMethod == PaymentMethod.Card && hosted)
            {
                var session = await _paymob.CreateSessionAsync(order, userEmail);

                if (!session.Success)
                {
                    order.Status = OrderStatus.PaymentFailed;
                    await StockHelper.RestoreAsync(_context, order);
                    await _context.SaveChangesAsync();
                    return BadRequest(new { message = "Could not start the payment. Please try again." });
                }

                order.PaymentReference = session.PaymentOrderId;
                await _context.SaveChangesAsync();
                paymentUrl = session.PaymentUrl;
            }

            return Ok(new { order = ToDto(order), paymentUrl });
        }

        // GET: api/orders  (طلبات المستخدم الحالي بس)
        [HttpGet]
        public async Task<ActionResult<IEnumerable<OrderDto>>> GetOrdersForUser()
        {
            var userEmail = User.FindFirstValue(ClaimTypes.Email);

            await ExpireStaleOrdersAsync(userEmail);

            var orders = await _context.orders
                .AsNoTracking()
                .Include(o => o.orderItems)
                .Where(o => o.BuyerEmail == userEmail)
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();

            return Ok(orders.Select(ToDto));
        }

        // GET: api/orders/all  (للأدمن بس: كل الطلبات)
        [HttpGet("all")]
        [Authorize(Roles = AppRoles.Admin)]
        public async Task<ActionResult<IEnumerable<OrderDto>>> GetAllOrders()
        {
            var orders = await _context.orders
                .AsNoTracking()
                .Include(o => o.orderItems)
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();

            return Ok(orders.Select(ToDto));
        }

        // GET: api/orders/5  (صفحة نتيجة الدفع بتسأل منه لحد ما الحالة تتأكد)
        [HttpGet("{id:int}")]
        public async Task<ActionResult<OrderDto>> GetOrder(int id)
        {
            var userEmail = User.FindFirstValue(ClaimTypes.Email);

            var order = await _context.orders
                .AsNoTracking()
                .Include(o => o.orderItems)
                .FirstOrDefaultAsync(o => o.Id == id && o.BuyerEmail == userEmail);

            if (order == null)
                return NotFound(new { message = "Order not found" });

            return Ok(ToDto(order));
        }

        // POST: api/orders/5/pay  (إعادة محاولة الدفع لطلب بالبطاقة لسه مدفعش)
        [HttpPost("{id:int}/pay")]
        public async Task<IActionResult> PayOrder(int id)
        {
            var userEmail = User.FindFirstValue(ClaimTypes.Email);
            if (string.IsNullOrEmpty(userEmail))
                return Unauthorized();

            if (!_paymentSettings.IsHosted || !_paymentSettings.CardAvailable)
                return BadRequest(new { message = "Online payment is currently unavailable." });

            var order = await _context.orders
                .Include(o => o.orderItems)
                .FirstOrDefaultAsync(o => o.Id == id && o.BuyerEmail == userEmail);

            if (order == null)
                return NotFound(new { message = "Order not found" });

            if (order.PaymentMethod != PaymentMethod.Card ||
                (order.Status != OrderStatus.AwaitingPayment && order.Status != OrderStatus.PaymentFailed))
                return BadRequest(new { message = "This order cannot be paid." });

            if (order.Status == OrderStatus.PaymentFailed)
            {
                // المخزون كان اترجّع، نحجزه تاني
                var error = await StockHelper.TryReserveAsync(_context, order);
                if (error != null)
                    return BadRequest(new { message = error });

                order.Status = OrderStatus.AwaitingPayment;
                order.OrderDate = DateTime.UtcNow;
                await _context.SaveChangesAsync();
            }

            var session = await _paymob.CreateSessionAsync(order, userEmail);
            if (!session.Success)
                return BadRequest(new { message = "Could not start the payment. Please try again." });

            order.PaymentReference = session.PaymentOrderId;
            await _context.SaveChangesAsync();

            return Ok(new { order = ToDto(order), paymentUrl = session.PaymentUrl });
        }

        // POST: api/orders/5/cancel  (العميل يلغي طلبه لو لسه ما اتجهّزش ولا اتدفع)
        [HttpPost("{id:int}/cancel")]
        public async Task<IActionResult> CancelOrder(int id)
        {
            var userEmail = User.FindFirstValue(ClaimTypes.Email);

            var order = await _context.orders
                .Include(o => o.orderItems)
                .FirstOrDefaultAsync(o => o.Id == id && o.BuyerEmail == userEmail);

            if (order == null)
                return NotFound(new { message = "Order not found" });

            if (order.Status == OrderStatus.PaymentReceived)
                return BadRequest(new { message = "This order is already paid. Please contact support to cancel and refund it." });

            var cancellable = order.Status == OrderStatus.Pending ||
                              order.Status == OrderStatus.AwaitingPayment ||
                              order.Status == OrderStatus.PaymentFailed;
            if (!cancellable)
                return BadRequest(new { message = "This order can no longer be cancelled." });

            // المخزون بيرجع بس لو لسه محجوز (في حالة فشل الدفع كان اترجّع قبل كده)
            if (order.Status != OrderStatus.PaymentFailed)
                await StockHelper.RestoreAsync(_context, order);

            order.Status = OrderStatus.Cancelled;
            await _context.SaveChangesAsync();

            return Ok(ToDto(order));
        }

        // PUT: api/orders/5/status  (للأدمن بس)
        [HttpPut("{id:int}/status")]
        [Authorize(Roles = AppRoles.Admin)]
        public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateOrderStatusDto dto)
        {
            if (!Enum.TryParse<OrderStatus>(dto.Status, true, out var status) || !Enum.IsDefined(status))
                return BadRequest(new { message = "Invalid status." });

            var order = await _context.orders
                 .Include(o => o.orderItems)
                 .FirstOrDefaultAsync(o => o.Id == id);
            if (order == null)
                return NotFound(new { message = "Order not found" });

            // الطلب الملغي أو اللي فشل دفعه مخزونه اترجّع، فمينفعش يتفتح تاني
            var stockReleased = order.Status == OrderStatus.Cancelled || order.Status == OrderStatus.PaymentFailed;
            if (stockReleased && status != OrderStatus.Cancelled && status != OrderStatus.PaymentFailed)
                return BadRequest(new { message = "This order is closed; its stock was already released." });

            if (status == OrderStatus.Cancelled && !stockReleased)
                await StockHelper.RestoreAsync(_context, order);

            order.Status = status;
            await _context.SaveChangesAsync();

            return Ok(new { id = order.Id, status = order.Status.ToString() });
        }

        private async Task ExpireStaleOrdersAsync(string? userEmail)
        {
            if (string.IsNullOrEmpty(userEmail)) return;

            var cutoff = DateTime.UtcNow - PaymentTimeout;
            var stale = await _context.orders
                .Include(o => o.orderItems)
                .Where(o => o.BuyerEmail == userEmail &&
                            o.Status == OrderStatus.AwaitingPayment &&
                            o.OrderDate < cutoff)
                .ToListAsync();

            if (stale.Count == 0) return;

            foreach (var order in stale)
            {
                order.Status = OrderStatus.PaymentFailed;
                await StockHelper.RestoreAsync(_context, order);
            }

            await _context.SaveChangesAsync();
        }

        private static OrderDto ToDto(Order o) => new OrderDto
        {
            Id = o.Id,
            OrderDate = o.OrderDate,
            BuyerEmail = o.BuyerEmail,
            Status = o.Status.ToString(),
            Subtotal = o.Subtotal,
            PhoneNumber = o.PhoneNumber,
            PaymentMethod = o.PaymentMethod.ToString(),
            CardBrand = o.CardBrand,
            CardLast4 = o.CardLast4,
            ShipToAddress = new ShippingAddressDto
            {
                FirstName = o.ShipToAddress.FirstName,
                LastName = o.ShipToAddress.LastName,
                Street = o.ShipToAddress.Street,
                City = o.ShipToAddress.City,
                State = o.ShipToAddress.State,
                ZipCode = o.ShipToAddress.ZipCode,
                Country = o.ShipToAddress.Country
            },
            Items = o.orderItems.Select(i => new OrderItemDto
            {
                ProductId = i.ProductId,
                ProductName = i.ProductName,
                PictureUrl = i.PictureUrl,
                UnitPrice = i.UnitPrice,
                Quantity = i.Quantity
            }).ToList()
        };
    }
}
