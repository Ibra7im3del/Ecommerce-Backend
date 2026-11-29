namespace EcommerceApi.Entities
{
    // مهم: القيم القديمة (0,1,2) متغيرتش عشان الداتا الموجودة تفضل صح، والجديد اتضاف في الآخر
    public enum OrderStatus
    {
        Pending = 0,
        PaymentReceived = 1,
        PaymentFailed = 2,
        Processing = 3,
        Shipped = 4,
        Delivered = 5,
        Cancelled = 6,
        AwaitingPayment = 7   // طلب بالبطاقة مستني تأكيد الدفع من البوابة
    }

    // الطلبات القديمة هتتحسب CashOnDelivery (القيمة 0)
    public enum PaymentMethod
    {
        CashOnDelivery = 0,
        Card = 1
    }

    public class Order
    {
        public int Id { get; set; }
        public string BuyerEmail { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
        public DateTime OrderDate { get; set; } = DateTime.UtcNow;
        public Address ShipToAddress { get; set; } = new Address();
        public List<OrderItem> orderItems { get; set; } = new List<OrderItem>();
        public decimal Subtotal { get; set; }
        public OrderStatus Status { get; set; } = OrderStatus.Pending;

        // الدفع: بنخزن المرجع وآخر 4 أرقام بس، مفيش رقم بطاقة ولا CVV بيتخزن
        public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.CashOnDelivery;
        public string PaymentReference { get; set; } = string.Empty;
        public string CardBrand { get; set; } = string.Empty;
        public string CardLast4 { get; set; } = string.Empty;
    }
}
