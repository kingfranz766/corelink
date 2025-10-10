using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;
using CoreLink.Models;

namespace CoreLink.Services
{
    public class EmailService
    {
        private readonly SmtpSettings _smtpSettings;

        public EmailService(IOptions<SmtpSettings> smtpSettings)
        {
            _smtpSettings = smtpSettings.Value;
        }

        public async Task SendEmailAsync(string toEmail, string subject, string body)
        {
            using (var client = new SmtpClient(_smtpSettings.Host, _smtpSettings.Port))
            {
                client.EnableSsl = true;
                client.Credentials = new NetworkCredential(_smtpSettings.User, _smtpSettings.Pass);

                var mailMessage = new MailMessage
                {
                    From = new MailAddress(_smtpSettings.User, "CoreLink Support"),
                    Subject = subject,
                    Body = body,
                    IsBodyHtml = true
                };

                mailMessage.To.Add(toEmail);

                await client.SendMailAsync(mailMessage);
            }
        }
    }
}
