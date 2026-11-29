namespace EcommerceApi.Services
{
    // بيانات البطاقة بتعدّي هنا بس وقت الدفع، ومبتتخزنش ولا بتتسجل في أي مكان
    public class CardDetails
    {
        public string CardHolder { get; set; } = string.Empty;
        public string CardNumber { get; set; } = string.Empty;
        public int ExpiryMonth { get; set; }
        public int ExpiryYear { get; set; }
        public string Cvv { get; set; } = string.Empty;
    }

    public class PaymentResult
    {
        public bool Success { get; set; }
        public string Reference { get; set; } = string.Empty;
        public string CardLast4 { get; set; } = string.Empty;
        public string CardBrand { get; set; } = string.Empty;
        public string ErrorMessage { get; set; } = string.Empty;
    }

    public interface IPaymentGateway
    {
        string Name { get; }
        bool IsDemo { get; }
        Task<PaymentResult> ChargeAsync(decimal amount, string currency, CardDetails card);
    }
}
