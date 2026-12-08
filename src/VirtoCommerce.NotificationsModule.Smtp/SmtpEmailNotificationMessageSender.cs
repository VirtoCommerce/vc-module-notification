using System;
using System.Threading.Tasks;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using VirtoCommerce.NotificationsModule.Core.Exceptions;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Core.Services;
using VirtoCommerce.Platform.Core.Common;

namespace VirtoCommerce.NotificationsModule.Smtp;

public class SmtpEmailNotificationMessageSender : INotificationMessageSender
{
    public const string Name = "Smtp";
    private readonly SmtpSenderOptions _smtpOptions;
    private readonly EmailSendingOptions _emailSendingOptions;
    private readonly IEmailAttachmentService _attachmentService;

    public SmtpEmailNotificationMessageSender(
        IOptions<SmtpSenderOptions> smtpOptions,
        IOptions<EmailSendingOptions> emailSendingOptions,
        IEmailAttachmentService attachmentService)
    {
        _smtpOptions = smtpOptions.Value;
        _emailSendingOptions = emailSendingOptions.Value;
        _attachmentService = attachmentService;
    }

    public virtual bool CanSend(NotificationMessage message)
    {
        return message is EmailNotificationMessage;
    }

    public async Task SendNotificationAsync(NotificationMessage message)
    {
        var emailNotificationMessage = message as EmailNotificationMessage ?? throw new ArgumentException($"The message is not {nameof(EmailNotificationMessage)} type");

        try
        {
            using var mailMsg = new MimeMessage();

            SetupMailCustomHeaders(mailMsg);

            SetupMailAddresses(emailNotificationMessage, mailMsg);

            SetupMailSubject(emailNotificationMessage, mailMsg);

            await SetupMailBody(emailNotificationMessage, mailMsg);

            await SendMail(mailMsg);
        }
        catch (Exception ex)
        {
            throw new SentNotificationException(ex);
        }
    }

    protected virtual async Task SendMail(MimeMessage mailMsg)
    {
        using var client = new SmtpClient();
        await client.ConnectAsync(_smtpOptions.SmtpServer, _smtpOptions.Port, GetSecureSocketOptions());

        if (!client.IsSecure && !_smtpOptions.AllowInsecureConnection)
        {
            throw new InvalidOperationException("The SMTP connection is not encrypted.");
        }

        await client.AuthenticateAsync(_smtpOptions.Login, _smtpOptions.Password);
        await client.SendAsync(mailMsg);
        await client.DisconnectAsync(quit: true);
    }

    protected virtual SecureSocketOptions GetSecureSocketOptions()
    {
        if (_smtpOptions.ForceSslTls)
        {
            return SecureSocketOptions.SslOnConnect;
        }

        return _smtpOptions.AllowInsecureConnection
            ? SecureSocketOptions.StartTlsWhenAvailable
            : SecureSocketOptions.StartTls;
    }

    protected virtual async Task SetupMailBody(EmailNotificationMessage emailNotificationMessage, MimeMessage mailMsg)
    {
        #pragma warning disable VC0016
        var builder = new BodyBuilder { HtmlBody = emailNotificationMessage.Body };
        #pragma warning restore VC0016

        foreach (var attachment in emailNotificationMessage.Attachments ?? [])
        {
            await using var stream = await _attachmentService.GetStreamAsync(attachment);
            await builder.Attachments.AddAsync(attachment.FileName, stream);
        }

        mailMsg.Body = builder.ToMessageBody();
    }

    protected virtual void SetupMailSubject(EmailNotificationMessage emailNotificationMessage, MimeMessage mailMsg)
    {
        mailMsg.Subject = emailNotificationMessage.Subject;
    }

    protected virtual void SetupMailAddresses(EmailNotificationMessage emailNotificationMessage, MimeMessage mailMsg)
    {
        mailMsg.From.Add(MailboxAddress.Parse(emailNotificationMessage.From ?? _emailSendingOptions.DefaultSender));
        mailMsg.To.Add(MailboxAddress.Parse(emailNotificationMessage.To));

        if (!string.IsNullOrEmpty(emailNotificationMessage.ReplyTo) &&
            MailboxAddress.TryParse(emailNotificationMessage.ReplyTo, out var replyToAddress))
        {
            mailMsg.ReplyTo.Add(replyToAddress);
        }
        else if (!string.IsNullOrEmpty(_emailSendingOptions.DefaultReplyTo) &&
            MailboxAddress.TryParse(_emailSendingOptions.DefaultReplyTo, out var defaultReplyToAddress))
        {
            mailMsg.ReplyTo.Add(defaultReplyToAddress);
        }

        if (!emailNotificationMessage.CC.IsNullOrEmpty())
        {
            foreach (var ccEmail in emailNotificationMessage.CC)
            {
                if (MailboxAddress.TryParse(ccEmail, out var address))
                {
                    mailMsg.Cc.Add(address);
                }
            }
        }

        if (!emailNotificationMessage.BCC.IsNullOrEmpty())
        {
            foreach (var bccEmail in emailNotificationMessage.BCC)
            {
                if (MailboxAddress.TryParse(bccEmail, out var address))
                {
                    mailMsg.Bcc.Add(address);
                }
            }
        }
    }

    protected virtual void SetupMailCustomHeaders(MimeMessage mailMsg)
    {
        if (!_smtpOptions.CustomHeaders.IsNullOrEmpty())
        {
            foreach (var header in _smtpOptions.CustomHeaders)
            {
                mailMsg.Headers.Add(header.Key, header.Value);
            }
        }
    }
}
