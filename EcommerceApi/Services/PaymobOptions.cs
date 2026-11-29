namespace EcommerceApi.Services
{
    // بتتقرا من قسم "Paymob" في الإعدادات (على السيرفر بس، مش في الكود)
    public class PaymobOptions
    {
        public string SecretKey { get; set; } = string.Empty;   // egy_sk_...
        public string PublicKey { get; set; } = string.Empty;   // egy_pk_...
        public string HmacSecret { get; set; } = string.Empty;  // من Settings > Account Info
        public int IntegrationId { get; set; }                  // Online Card integration id
        public string BaseUrl { get; set; } = "https://accept.paymob.com";
        public string FrontendBaseUrl { get; set; } = string.Empty;   // https://ecommerce-frontend-mu-mocha.vercel.app
        public string NotificationUrl { get; set; } = string.Empty;   // https://e-stoore.runasp.net/api/payments/paymob/webhook
    }
}
