using System.Net;
using System.Net.Mail;
using GymHub.Application.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GymHub.Infrastructure.Messaging;

public sealed class SmtpEmailSender(
    IOptions<EmailOptions> options,
    ILogger<SmtpEmailSender> logger) : IEmailSender
{
    private readonly EmailOptions _options = options.Value;

    public async Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        if (!_options.SmtpEnabled)
        {
            logger.LogInformation(
                "[Simulated Email] To: {ToName} <{ToEmail}> | Subject: {Subject}\n{Body}",
                message.ToName,
                message.ToEmail,
                message.Subject,
                message.BodyText);
            return new EmailSendResult(true, "SimulatedLog");
        }

        using var mail = new MailMessage
        {
            From = new MailAddress(_options.FromEmail, _options.FromName),
            Subject = message.Subject,
            Body = message.BodyText,
            IsBodyHtml = false
        };
        mail.To.Add(new MailAddress(message.ToEmail, message.ToName));

        using var client = new SmtpClient(_options.Host, _options.Port)
        {
            EnableSsl = _options.EnableSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            Timeout = 10_000
        };

        if (!string.IsNullOrWhiteSpace(_options.Username))
        {
            client.Credentials = new NetworkCredential(_options.Username, _options.Password);
        }

        await client.SendMailAsync(mail, ct);
        logger.LogInformation(
            "[SMTP Email Sent] To: {ToEmail} via {Host}:{Port} | Subject: {Subject}",
            message.ToEmail,
            _options.Host,
            _options.Port,
            message.Subject);

        return new EmailSendResult(true, $"SMTP ({_options.Host}:{_options.Port})");
    }
}
