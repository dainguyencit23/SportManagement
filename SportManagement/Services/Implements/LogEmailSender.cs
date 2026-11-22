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
            _logger.LogInformation("MOCK EMAIL to {To} | {Subject} | {Body}", toEmail, subject, body);
            return Task.CompletedTask;
        }
    }
}
