using Microsoft.Extensions.Logging;

namespace TBS.Web.Identity;

/// <summary>
/// Transactional email for confirmation, password reset and price alerts.
/// </summary>
public interface ITbsEmailSender
{
    Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default);
}

/// <summary>
/// Development stub that logs instead of sending.
///
/// Because email confirmation is required to sign in, a silent failure here
/// would look exactly like a broken signup flow. The confirmation link is
/// therefore logged at Warning, so it is visible without turning on verbose
/// logging and is obviously not something to leave running in production.
/// </summary>
public sealed class ConsoleEmailSender(ILogger<ConsoleEmailSender> logger) : ITbsEmailSender
{
    public Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default)
    {
        logger.LogWarning(
            "EMAIL NOT SENT (ConsoleEmailSender is a development stub).\nTo: {To}\nSubject: {Subject}\nBody:\n{Body}",
            toEmail, subject, htmlBody);

        return Task.CompletedTask;
    }
}
