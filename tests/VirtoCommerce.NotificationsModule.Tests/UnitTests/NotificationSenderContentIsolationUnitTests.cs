using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Mail;
using System.Threading.Tasks;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using Moq;
using Scriban.Runtime;
using VirtoCommerce.NotificationsModule.Core;
using VirtoCommerce.NotificationsModule.Core.Exceptions;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Core.Model.Search;
using VirtoCommerce.NotificationsModule.Core.Services;
using VirtoCommerce.NotificationsModule.Core.Types;
using VirtoCommerce.NotificationsModule.Data.Model;
using VirtoCommerce.NotificationsModule.Data.Senders;
using VirtoCommerce.NotificationsModule.LiquidRenderer;
using VirtoCommerce.NotificationsModule.LiquidRenderer.Filters;
using VirtoCommerce.NotificationsModule.Tests.Common;
using VirtoCommerce.Platform.Core.Common;
using Xunit;

namespace VirtoCommerce.NotificationsModule.Tests.UnitTests;

/// <summary>
/// The rendered content (here a password-reset link) must reach the provider but never the journal or its events.
/// </summary>
public class NotificationSenderContentIsolationUnitTests
{
    private const string ResetLink = "https://shop.example/reset?userId=42&token=CfDJ8-secret-token";

    private readonly InMemoryNotificationMessageContentRepository _contentRepository = new();
    private readonly IDataProtectionProvider _dataProtectionProvider = new EphemeralDataProtectionProvider();
    private readonly Mock<INotificationMessageService> _messageServiceMock = new();
    private readonly Mock<INotificationMessageSender> _messageSenderMock = new();
    private readonly List<string> _savedBodies = new();
    private readonly List<string> _deliveredBodies = new();
    private EmailNotificationMessage _journalRow;

    public NotificationSenderContentIsolationUnitTests()
    {
        if (!AbstractTypeFactory<NotificationTemplate>.AllTypeInfos.SelectMany(x => x.AllSubclasses).Contains(typeof(EmailNotificationTemplate)))
            AbstractTypeFactory<NotificationTemplate>.RegisterType<EmailNotificationTemplate>().MapToType<NotificationTemplateEntity>();

        if (!AbstractTypeFactory<NotificationMessage>.AllTypeInfos.SelectMany(x => x.AllSubclasses).Contains(typeof(EmailNotificationMessage)))
            AbstractTypeFactory<NotificationMessage>.RegisterType<EmailNotificationMessage>().MapToType<NotificationMessageEntity>();

        if (!AbstractTypeFactory<NotificationScriptObject>.AllTypeInfos.SelectMany(x => x.AllSubclasses).Contains(typeof(NotificationScriptObject)))
            AbstractTypeFactory<NotificationScriptObject>.RegisterType<NotificationScriptObject>()
                .WithFactory(() => new NotificationScriptObject(null, null));

        // The journal: remember what each save wrote, and return the stored row to the delivery path.
        _messageServiceMock
            .Setup(x => x.SaveNotificationMessagesAsync(It.IsAny<NotificationMessage[]>()))
            .Callback<NotificationMessage[]>(messages =>
            {
                var message = (EmailNotificationMessage)messages.Single();
                _savedBodies.Add(message.Body);
                _journalRow = (EmailNotificationMessage)message.Clone();
            })
            .Returns(Task.CompletedTask);
        _messageServiceMock
            .Setup(x => x.GetNotificationsMessageByIds(It.IsAny<string[]>()))
            .ReturnsAsync(() => new NotificationMessage[] { (EmailNotificationMessage)_journalRow.Clone() });

        _messageSenderMock
            .Setup(x => x.SendNotificationAsync(It.IsAny<NotificationMessage>()))
            .Callback<NotificationMessage>(message => _deliveredBodies.Add(((EmailNotificationMessage)message).Body))
            .Returns(Task.CompletedTask);
    }

    [Fact]
    public async Task SendNotificationAsync_DeliversContent_ButJournalOnlyHoldsReference()
    {
        var result = await CreateSender().SendNotificationAsync(CreateResetPasswordNotification());

        Assert.True(result.IsSuccess);
        Assert.Contains(ResetLink, Assert.Single(_deliveredBodies));
        Assert.NotEmpty(_savedBodies);
        Assert.All(_savedBodies, body =>
        {
            Assert.StartsWith(ModuleConstants.MessageContent.ReferencePrefix, body);
            Assert.DoesNotContain("token=", body);
        });
        Assert.Equal(NotificationMessageStatus.Sent, _journalRow.Status);
    }

    [Fact]
    public async Task SendNotificationAsync_Success_DeletesStoredContent()
    {
        await CreateSender().SendNotificationAsync(CreateResetPasswordNotification());

        Assert.Empty(_contentRepository.Store);
    }

    [Fact]
    public async Task SendNotificationAsync_ProviderError_KeepsContentForRetry_AndStoresShortError()
    {
        _messageSenderMock
            .Setup(x => x.SendNotificationAsync(It.IsAny<NotificationMessage>()))
            .ThrowsAsync(new SmtpException("Mailbox unavailable"));

        var result = await CreateSender().SendNotificationAsync(CreateResetPasswordNotification());

        Assert.False(result.IsSuccess);
        Assert.Single(_contentRepository.Store);
        Assert.Equal(NotificationMessageStatus.Error, _journalRow.Status);
        Assert.StartsWith(ModuleConstants.MessageContent.ReferencePrefix, _journalRow.Body);
        Assert.StartsWith("System.Net.Mail.SmtpException: ", _journalRow.LastSendError);
        Assert.DoesNotContain(" at ", _journalRow.LastSendError);
        Assert.True(_journalRow.LastSendError.Length <= ModuleConstants.MessageContent.MaxSendErrorLength);
    }

    [Fact]
    public async Task SendNotificationAsync_WrappedProviderError_StoresMessageWithoutStackTrace()
    {
        // Real senders wrap provider errors as SentNotificationException(ex); its message is ex.ToString(), stack included.
        _messageSenderMock
            .Setup(x => x.SendNotificationAsync(It.IsAny<NotificationMessage>()))
            .ThrowsAsync(new SentNotificationException(CaptureThrown(() => throw new NotSupportedException("The SMTP server does not support authentication."))));

        var result = await CreateSender().SendNotificationAsync(CreateResetPasswordNotification());

        Assert.False(result.IsSuccess);
        Assert.Equal(
            "VirtoCommerce.NotificationsModule.Core.Exceptions.SentNotificationException: System.NotSupportedException: The SMTP server does not support authentication.",
            _journalRow.LastSendError);
    }

    private static Exception CaptureThrown(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            return ex;
        }

        throw new InvalidOperationException("The action didn't throw.");
    }

    [Fact]
    public async Task TrySendNotificationMessageAsync_ContentUnavailable_RecordsErrorWithoutSending()
    {
        _journalRow = new EmailNotificationMessage
        {
            Id = "message-1",
            NotificationType = nameof(ResetPasswordEmailNotification),
            To = "to@example.com",
            Subject = "Reset password link",
            Body = ModuleConstants.MessageContent.CreateReference("message-1"),
        };

        var result = await CreateSender().TrySendNotificationMessageAsync("message-1");

        Assert.False(result.IsSuccess);
        Assert.Empty(_deliveredBodies);
        Assert.Equal(NotificationMessageStatus.Error, _journalRow.Status);
        Assert.StartsWith("Content unavailable", _journalRow.LastSendError);
    }

    [Fact]
    public async Task TrySendNotificationMessageAsync_AlreadySent_DoesNotSendAgain()
    {
        _journalRow = new EmailNotificationMessage
        {
            Id = "message-1",
            Status = NotificationMessageStatus.Sent,
            Body = ModuleConstants.MessageContent.CreateReference("message-1"),
        };

        var result = await CreateSender().TrySendNotificationMessageAsync("message-1");

        Assert.True(result.IsSuccess);
        Assert.Empty(_deliveredBodies);
        _messageServiceMock.Verify(x => x.SaveNotificationMessagesAsync(It.IsAny<NotificationMessage[]>()), Times.Never);
    }

    [Fact]
    public async Task TrySendNotificationMessageAsync_LegacyMessage_IsDeliveredFromBody_ThenRedacted()
    {
        _journalRow = new EmailNotificationMessage
        {
            Id = "legacy-1",
            NotificationType = nameof(ResetPasswordEmailNotification),
            To = "to@example.com",
            Subject = "Reset password link",
            Body = $"<a href=\"{ResetLink}\">reset</a>",
        };

        var result = await CreateSender().TrySendNotificationMessageAsync("legacy-1");

        Assert.True(result.IsSuccess);
        Assert.Contains(ResetLink, Assert.Single(_deliveredBodies));
        Assert.StartsWith(ModuleConstants.MessageContent.RedactedMarker, _journalRow.Body);
    }

    [Fact]
    public async Task TrySendNotificationMessageAsync_LegacyMessage_ProviderError_MovesContentToProtectedStore()
    {
        _journalRow = new EmailNotificationMessage
        {
            Id = "legacy-1",
            NotificationType = nameof(ResetPasswordEmailNotification),
            To = "to@example.com",
            Subject = "Reset password link",
            Body = $"<a href=\"{ResetLink}\">reset</a>",
        };
        _messageSenderMock
            .Setup(x => x.SendNotificationAsync(It.IsAny<NotificationMessage>()))
            .ThrowsAsync(new SmtpException("Mailbox unavailable"));
        var contentService = TestContent.CreateContentService(_contentRepository, _dataProtectionProvider);

        var result = await CreateSender().TrySendNotificationMessageAsync("legacy-1");

        Assert.False(result.IsSuccess);
        Assert.Equal(NotificationMessageStatus.Error, _journalRow.Status);
        Assert.Equal(ModuleConstants.MessageContent.CreateReference("legacy-1"), _journalRow.Body);
        Assert.Single(_savedBodies);
        Assert.All(_savedBodies, body => Assert.DoesNotContain("token=", body));

        // The content is kept encrypted for a resend.
        Assert.DoesNotContain("token=", _contentRepository.Store["legacy-1"].ProtectedContent);
        var restored = (EmailNotificationMessage)_journalRow.Clone();
        Assert.Equal(NotificationContentRestoreResult.Restored, await contentService.RestoreAsync(restored));
        Assert.Contains(ResetLink, restored.Body);
    }

    private NotificationSender CreateSender()
    {
        var layoutSearchService = new Mock<INotificationLayoutSearchService>();
        layoutSearchService
            .Setup(x => x.SearchAsync(It.IsAny<NotificationLayoutSearchCriteria>(), It.IsAny<bool>()))
            .ReturnsAsync(new NotificationLayoutSearchResult { Results = new List<NotificationLayout>() });
        var layoutService = new Mock<INotificationLayoutService>();
        Func<ITemplateLoader> templateLoaderFactory = () => new LayoutTemplateLoader(layoutService.Object);
        var renderer = new LiquidTemplateRenderer(
            Options.Create(new LiquidRenderOptions { CustomFilterTypes = new HashSet<Type> { typeof(UrlFilters), typeof(TranslationFilter) } }),
            templateLoaderFactory,
            layoutSearchService.Object);

        var senderFactory = new Mock<INotificationMessageSenderFactory>();
        senderFactory.Setup(x => x.GetSender(It.IsAny<NotificationMessage>())).Returns(_messageSenderMock.Object);

        // Only SendNotificationAsync / TrySendNotificationMessageAsync run here, so the BackgroundJob facade is never used.
        return new NotificationSender(renderer, _messageServiceMock.Object, senderFactory.Object, TestContent.CreateContentService(_contentRepository, _dataProtectionProvider));
    }

    private static ResetPasswordEmailNotification CreateResetPasswordNotification()
    {
        return new ResetPasswordEmailNotification
        {
            Url = ResetLink,
            From = "shop@example.com",
            To = "customer@example.com",
            IsActive = true,
            Templates = new List<NotificationTemplate>
            {
                new EmailNotificationTemplate
                {
                    Subject = "Reset password link",
                    Body = "Click <a href=\"{{ url }}\">here</a> to reset your password.",
                },
            },
        };
    }
}
