namespace EcommerceApi.Services
{
    // Payment:Provider = "Demo" (بطاقة تجريبية من غير بوابة) أو "Paymob" (دفع حقيقي عبر صفحة Paymob)
    public class PaymentSettings
    {
        private readonly IConfiguration _configuration;
        private readonly PaymobService _paymob;

        public PaymentSettings(IConfiguration configuration, PaymobService paymob)
        {
            _configuration = configuration;
            _paymob = paymob;
        }

        public bool IsHosted =>
            string.Equals(_configuration["Payment:Provider"], "Paymob", StringComparison.OrdinalIgnoreCase);

        public bool CardAvailable =>
            _configuration.GetValue("Payment:CardEnabled", true) && (!IsHosted || _paymob.IsConfigured);
    }
}
