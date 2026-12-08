using MailKit.Security;
using Microsoft.Extensions.Options;
using Moq;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Core.Services;
using VirtoCommerce.NotificationsModule.MicrosoftGraph;
using VirtoCommerce.NotificationsModule.Smtp;
using Xunit;

namespace VirtoCommerce.NotificationsModule.Tests.UnitTests;

public class EmailSenderSecurityUnitTests
{
    private const string DefaultSender = "noreply@shop.example";

    [Theory]
    [InlineData(null, DefaultSender)]
    [InlineData("", DefaultSender)]
    [InlineData(DefaultSender, DefaultSender)]
    [InlineData("NOREPLY@shop.example", "NOREPLY@shop.example")]
    [InlineData("sales@shop.example", "sales@shop.example")]
    [InlineData("ceo@shop.example", DefaultSender)]
    public void MicrosoftGraph_GetSenderMailbox_OnlyDefaultOrAllowedMailbox(string from, string expectedMailbox)
    {
        var sender = new TestMicrosoftGraphSender(new MicrosoftGraphSenderOptions { AllowedSenders = ["sales@shop.example"] });

        var mailbox = sender.GetMailbox(new EmailNotificationMessage { From = from });

        Assert.Equal(expectedMailbox, mailbox);
    }

    [Theory]
    [InlineData(false, false, SecureSocketOptions.StartTls)]
    [InlineData(true, false, SecureSocketOptions.SslOnConnect)]
    [InlineData(false, true, SecureSocketOptions.StartTlsWhenAvailable)]
    [InlineData(true, true, SecureSocketOptions.SslOnConnect)]
    public void Smtp_GetSecureSocketOptions_RequiresTlsUnlessInsecureAllowed(bool forceSslTls, bool allowInsecureConnection, SecureSocketOptions expected)
    {
        var sender = new TestSmtpSender(new SmtpSenderOptions
        {
            SmtpServer = "smtp.example",
            Login = "user",
            Password = "secret",
            ForceSslTls = forceSslTls,
            AllowInsecureConnection = allowInsecureConnection,
        });

        Assert.Equal(expected, sender.GetSocketOptions());
    }

    private sealed class TestMicrosoftGraphSender(MicrosoftGraphSenderOptions options)
        : MicrosoftGraphEmailNotificationMessageSender(
            Options.Create(options),
            Options.Create(new EmailSendingOptions { DefaultSender = DefaultSender }),
            Mock.Of<IEmailAttachmentService>())
    {
        public string GetMailbox(EmailNotificationMessage message) => GetSenderMailbox(message);
    }

    private sealed class TestSmtpSender(SmtpSenderOptions options)
        : SmtpEmailNotificationMessageSender(
            Options.Create(options),
            Options.Create(new EmailSendingOptions { DefaultSender = DefaultSender }),
            Mock.Of<IEmailAttachmentService>())
    {
        public SecureSocketOptions GetSocketOptions() => GetSecureSocketOptions();
    }
}
