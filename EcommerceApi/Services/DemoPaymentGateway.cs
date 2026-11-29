namespace EcommerceApi.Services
{
    // بوابة تجريبية: مفيش فلوس بتتسحب فعلاً.
    //   4242 4242 4242 4242  -> نجاح
    //   4000 0000 0000 0002  -> رفض
    // أي رقم تاني لازم يعدّي Luhn والتاريخ والـ CVV وبينجح.
    public class DemoPaymentGateway : IPaymentGateway
    {
        public string Name => "Demo";
        public bool IsDemo => true;

        public Task<PaymentResult> ChargeAsync(decimal amount, string currency, CardDetails card)
        {
            var digits = new string((card.CardNumber ?? string.Empty).Where(char.IsDigit).ToArray());

            if (digits.Length < 13 || digits.Length > 19 || !PassesLuhn(digits))
                return Task.FromResult(Fail("رقم البطاقة غير صحيح / Invalid card number"));

            var now = DateTime.UtcNow;
            var year = card.ExpiryYear < 100 ? 2000 + card.ExpiryYear : card.ExpiryYear;
            if (card.ExpiryMonth < 1 || card.ExpiryMonth > 12 ||
                year < now.Year || (year == now.Year && card.ExpiryMonth < now.Month))
                return Task.FromResult(Fail("البطاقة منتهية أو تاريخ الانتهاء غير صحيح / Card expired or invalid expiry"));

            var cvv = card.Cvv ?? string.Empty;
            if (cvv.Length < 3 || cvv.Length > 4 || !cvv.All(char.IsDigit))
                return Task.FromResult(Fail("كود الأمان (CVV) غير صحيح / Invalid CVV"));

            if (digits == "4000000000000002")
                return Task.FromResult(Fail("تم رفض البطاقة / Card declined"));

            return Task.FromResult(new PaymentResult
            {
                Success = true,
                Reference = "DEMO-" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(),
                CardLast4 = digits[^4..],
                CardBrand = DetectBrand(digits)
            });
        }

        private static PaymentResult Fail(string message) =>
            new PaymentResult { Success = false, ErrorMessage = message };

        private static string DetectBrand(string digits)
        {
            if (digits.StartsWith('4')) return "Visa";
            if (digits.Length >= 2)
            {
                var p2 = int.Parse(digits[..2]);
                if (p2 >= 51 && p2 <= 55) return "Mastercard";
            }
            if (digits.Length >= 4)
            {
                var p4 = int.Parse(digits[..4]);
                if (p4 >= 2221 && p4 <= 2720) return "Mastercard";
            }
            return "Card";
        }

        private static bool PassesLuhn(string digits)
        {
            var sum = 0;
            var alt = false;
            for (var i = digits.Length - 1; i >= 0; i--)
            {
                var n = digits[i] - '0';
                if (alt)
                {
                    n *= 2;
                    if (n > 9) n -= 9;
                }
                sum += n;
                alt = !alt;
            }
            return sum % 10 == 0;
        }
    }
}
