using Microsoft.Extensions.Options;
using System.Net;
using System.Net.Mail;

namespace EcommerceApi.Services
{
    // بتتقرا من قسم "Email" في الإعدادات (User Secrets على اللوكال، وإعدادات السيرفر وقت الرفع)
    public class EmailOptions
    {
        public string Host { get; set; } = "smtp.gmail.com";
        public int Port { get; set; } = 587;
        public string User { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;   // App Password مش باسورد الإيميل العادي
        public string From { get; set; } = string.Empty;
        public string FromName { get; set; } = "E-Store";
    }

    public class EmailService
    {
        private readonly EmailOptions _options;
        private readonly ILogger<EmailService> _logger;

        public EmailService(IOptions<EmailOptions> options, ILogger<EmailService> logger)
        {
            _options = options.Value;
            _logger = logger;
        }

        public bool IsConfigured =>
            !string.IsNullOrWhiteSpace(_options.User) && !string.IsNullOrWhiteSpace(_options.Password);

        public async Task<bool> SendAsync(string to, string subject, string htmlBody)
        {
            try
            {
                using var client = new SmtpClient(_options.Host, _options.Port)
                {
                    EnableSsl = true,
                    Credentials = new NetworkCredential(_options.User, _options.Password)
                };

                var from = string.IsNullOrWhiteSpace(_options.From) ? _options.User : _options.From;

                using var message = new MailMessage
                {
                    From = new MailAddress(from, _options.FromName),
                    Subject = subject,
                    Body = htmlBody,
                    IsBodyHtml = true
                };
                message.To.Add(to);

                await client.SendMailAsync(message);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send email to {To}", to);
                return false;
            }
        }
    }
}