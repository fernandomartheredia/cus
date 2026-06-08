using System.Net;
using System.Net.Mail;
using Cus.Api.Infrastructure;
using Microsoft.Extensions.Options;

namespace Cus.Api.Services;

public sealed class EmailService
{
    private readonly SmtpOptions _options;

    public EmailService(IOptions<SmtpOptions> options)
    {
        _options = options.Value;
    }

    public async Task SendCusEmailAsync(
        string to,
        string subject,
        string bodyHtml,
        byte[]? pdfAttachment = null,
        string? attachmentName = null)
    {
        if (string.IsNullOrWhiteSpace(_options.Host))
        {
            throw new InvalidOperationException("SMTP is not configured. Set Smtp:Host before sending emails.");
        }

        using var message = new MailMessage
        {
            From = new MailAddress(_options.FromEmail, _options.FromName),
            Subject = subject,
            Body = bodyHtml,
            IsBodyHtml = true
        };
        message.To.Add(to);

        if (pdfAttachment is not null)
        {
            var stream = new MemoryStream(pdfAttachment);
            message.Attachments.Add(new Attachment(stream, attachmentName ?? "ficha-cus.pdf", "application/pdf"));
        }

        using var smtp = new SmtpClient(_options.Host, _options.Port)
        {
            EnableSsl = _options.EnableSsl
        };

        if (!string.IsNullOrWhiteSpace(_options.UserName))
        {
            smtp.Credentials = new NetworkCredential(_options.UserName, _options.Password);
        }

        await smtp.SendMailAsync(message);
    }
}
