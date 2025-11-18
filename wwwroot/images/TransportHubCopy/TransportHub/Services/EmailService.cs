using System;
using System.Net;
using System.Net.Mail;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.Extensions.Logging;

namespace TransportHub.Services
{
    public class EmailService : IEmailSender
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<EmailService> _logger;

        public EmailService(IConfiguration configuration, ILogger<EmailService> logger)
        {
            _configuration = configuration;
            _logger = logger;
        }

        public async Task SendEmailAsync(string email, string subject, string htmlMessage)
        {
            try
            {
                var smtpUsername = _configuration["Email:SmtpUsername"];
                var smtpPassword = _configuration["Email:SmtpPassword"];
                var smtpHost = _configuration["Email:SmtpHost"];
                var smtpPort = int.Parse(_configuration["Email:SmtpPort"]);
                var fromEmail = _configuration["Email:FromEmail"];
                var fromName = _configuration["Email:FromName"];

                _logger.LogInformation($"Attempting to send email to {email} using {smtpHost}:{smtpPort}");

                using (var client = new SmtpClient())
                {
                    client.Credentials = new NetworkCredential(smtpUsername, smtpPassword);
                    client.Host = smtpHost;
                    client.Port = smtpPort;
                    client.EnableSsl = true;
                    client.DeliveryMethod = SmtpDeliveryMethod.Network;

                    using (var emailMessage = new MailMessage())
                    {
                        emailMessage.From = new MailAddress(fromEmail, fromName);
                        emailMessage.To.Add(new MailAddress(email));
                        emailMessage.Subject = subject;
                        emailMessage.Body = htmlMessage;
                        emailMessage.IsBodyHtml = true;

                        await client.SendMailAsync(emailMessage);
                        _logger.LogInformation($"Email sent successfully to {email}");
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError($"Failed to send email to {email}. Error: {ex.Message}");
                _logger.LogError($"Stack trace: {ex.StackTrace}");
                throw; // Rethrow to let the calling code handle the error
            }
        }
    }
} 