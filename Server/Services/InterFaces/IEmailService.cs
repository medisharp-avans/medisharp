namespace Server.Services.Interfaces
{
    public interface IEmailService
    {
        /// <summary>Sends a plain text email to one recipient.</summary>
        Task SendAsync(string to, string subject, string body);

        /// <summary>Sends an email with one PDF attachment. Fails when no mail transport is configured.</summary>
        Task SendPdfAsync(string to, string subject, string body, string fileName, byte[] pdf);
    }
}
