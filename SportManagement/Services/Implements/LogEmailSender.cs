using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements
{
    public class LogEmailSender : IEmailSender
    {
        private readonly ILogger<LogEmailSender> _logger;

        public LogEmailSender(ILogger<LogEmailSender> logger)
        {
            _logger = logger;
        }

        public Task SendAsync(string toEmail, string subject, string body)
        {
            _logger.LogWarning(
                "No email transport is configured: the email '{Subject}' to {Recipient} was NOT delivered.",
                subject, EmailLogging.MaskRecipient(toEmail));

            return Task.CompletedTask;
        }
    }

    internal static class EmailLogging
    {
        // "john.doe@gmail.com" -> "j***@gmail.com"
        public static string MaskRecipient(string? email)
        {
            if (string.IsNullOrWhiteSpace(email))
                return "***";

            var at = email.IndexOf('@');
            return at <= 0 ? "***" : email[0] + "***" + email.Substring(at);
        }
    }
}