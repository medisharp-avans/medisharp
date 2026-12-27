using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using Microsoft.Extensions.Options;
using Server.Options;
using MailAttachment = System.Net.Mail.Attachment;

namespace Server.Services
{
    public class EmailService(IOptions<SMTPOptions> options, IHostEnvironment env, ILogger<EmailService> logger) : IEmailService
    {
        private readonly SMTPOptions _smtp = options.Value;

        public Task SendAsync(string to, string subject, string body) =>
            SendAsync(to, subject, body, null);

        public Task SendPdfAsync(string to, string subject, string body, string fileName, byte[] pdf) =>
            SendAsync(to, subject, body, (fileName, pdf));

        private async Task SendAsync(string to, string subject, string body, (string FileName, byte[] Content)? pdf)
        {
            if (!string.IsNullOrEmpty(_smtp.PickupDirectory))
            {
                var from = string.IsNullOrEmpty(_smtp.Username) ? "noreply@medisharp.test" : _smtp.Username;
                using var pickupMessage = CreateMessage(from, to, subject, body, pdf);
                await WriteToPickupDirectoryAsync(pickupMessage);
                return;
            }

            if (string.IsNullOrEmpty(_smtp.Username) || string.IsNullOrEmpty(_smtp.Password))
            {
                // Without SMTP settings, development (and the E2E tests) can still log in via the console log.
                if (pdf is not null || !env.IsDevelopment())
                    throw new InvalidOperationException("SMTP is not configured. Set SMTP:Username and SMTP:Password.");

                logger.LogWarning("SMTP not configured, email not sent. {Subject}: {Body}", subject, body);
                return;
            }

            using var message = CreateMessage(_smtp.Username, to, subject, body, pdf);
            using var client = new SmtpClient(_smtp.Host, _smtp.Port)
            {
                EnableSsl = true,
                Credentials = new NetworkCredential(_smtp.Username, _smtp.Password)
            };
            if (pdf is null)
            {
                await client.SendMailAsync(message);
                return;
            }

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await client.SendMailAsync(message, timeout.Token);
        }

        private async Task WriteToPickupDirectoryAsync(MailMessage message)
        {
            var directory = Path.GetFullPath(Path.Combine(env.ContentRootPath, _smtp.PickupDirectory));
            Directory.CreateDirectory(directory);

            using var client = new SmtpClient
            {
                DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory,
                PickupDirectoryLocation = directory
            };
            await client.SendMailAsync(message);
            if (logger.IsEnabled(LogLevel.Information))
                logger.LogInformation("Email written to {Directory}", directory);
        }

        // Quoted-printable keeps the text (and the login code) readable in the .eml file.
        private MailMessage CreateMessage(string from, string to, string subject, string body,
            (string FileName, byte[] Content)? pdf)
        {
            var message = new MailMessage(new MailAddress(from, _smtp.FromName), new MailAddress(to))
            {
                Subject = subject,
                Body = body,
                BodyEncoding = Encoding.UTF8,
                BodyTransferEncoding = System.Net.Mime.TransferEncoding.QuotedPrintable
            };

            if (pdf is { } attachment)
            message.Attachments.Add(new MailAttachment(new MemoryStream(attachment.Content, writable: false),
                    attachment.FileName, MediaTypeNames.Application.Pdf));

            return message;
        }
    }
}
