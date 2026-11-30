using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VirtoCommerce.NotificationsModule.Core;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Core.Services;
using VirtoCommerce.NotificationsModule.Data.Services;
using VirtoCommerce.NotificationsModule.Tests.Common;
using VirtoCommerce.NotificationsModule.Web.Controllers;
using Xunit;

namespace VirtoCommerce.NotificationsModule.Tests.UnitTests;

public class NotificationsControllerResendUnitTests
{
    private readonly InMemoryNotificationMessageContentRepository _contentRepository = new();
    private readonly Mock<INotificationMessageService> _messageServiceMock = new();
    private readonly Mock<INotificationSender> _senderMock = new();
    private readonly NotificationMessageContentService _contentService;
    private NotificationMessage[] _savedMessages;

    public NotificationsControllerResendUnitTests()
    {
        _contentService = new NotificationMessageContentService(
            () => _contentRepository,
            new NotificationContentProtector(new EphemeralDataProtectionProvider()),
            TestSettings.CreateSettingsManager().Object,
            NullLogger<NotificationMessageContentService>.Instance);

        _messageServiceMock
            .Setup(x => x.SaveNotificationMessagesAsync(It.IsAny<NotificationMessage[]>()))
            .Callback<NotificationMessage[]>(messages => _savedMessages = messages)
            .Returns(Task.CompletedTask);
    }

    [Fact]
    public async Task Resend_ContentStillKept_CopiesContentAndEnqueuesNewMessage()
    {
        var original = await CreateStoredMessageAsync("Reset link with token");

        var result = await CreateController().ResendNotifications([original.Id]);

        Assert.IsType<OkResult>(result);
        var clone = (EmailNotificationMessage)Assert.Single(_savedMessages);
        Assert.NotEqual(original.Id, clone.Id);
        Assert.Equal(ModuleConstants.MessageContent.CreateReference(clone.Id), clone.Body);
        Assert.Equal(NotificationMessageStatus.Pending, clone.Status);
        Assert.True(_contentRepository.Store.ContainsKey(clone.Id));
        _senderMock.Verify(x => x.EnqueueNotificationSending(clone.Id), Times.Once);
    }

    [Fact]
    public async Task Resend_ContentExpired_Returns409_AndSavesNothing()
    {
        var original = await CreateStoredMessageAsync("Reset link with token");
        _contentRepository.Store[original.Id].ExpiresAt = DateTime.UtcNow.AddMinutes(-1);

        var result = await CreateController().ResendNotifications([original.Id]);

        var conflict = Assert.IsType<ConflictObjectResult>(result);
        Assert.Contains(original.Id, conflict.Value?.ToString());
        Assert.Null(_savedMessages);
        Assert.Single(_contentRepository.Store);
        _senderMock.Verify(x => x.EnqueueNotificationSending(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task Resend_RedactedByMigration_Returns409()
    {
        var message = new EmailNotificationMessage
        {
            Id = "redacted-1",
            NotificationType = "ResetPasswordEmailNotification",
            Status = NotificationMessageStatus.Sent,
            Body = ModuleConstants.MessageContent.RedactedMarker,
        };
        _messageServiceMock.Setup(x => x.GetNotificationsMessageByIds(It.IsAny<string[]>())).ReturnsAsync([message]);

        var result = await CreateController().ResendNotifications([message.Id]);

        Assert.IsType<ConflictObjectResult>(result);
        Assert.Null(_savedMessages);
    }

    [Fact]
    public async Task Resend_ContentNotStored_MovesContentToStoreBeforeSave()
    {
        var message = new EmailNotificationMessage
        {
            Id = "direct-1",
            NotificationType = "ResetPasswordEmailNotification",
            Status = NotificationMessageStatus.Error,
            Body = "Reset link with token=abc",
        };
        _messageServiceMock.Setup(x => x.GetNotificationsMessageByIds(It.IsAny<string[]>())).ReturnsAsync([message]);

        var result = await CreateController().ResendNotifications([message.Id]);

        Assert.IsType<OkResult>(result);
        var clone = (EmailNotificationMessage)Assert.Single(_savedMessages);
        Assert.Equal(ModuleConstants.MessageContent.CreateReference(clone.Id), clone.Body);
        Assert.DoesNotContain("token=", _contentRepository.Store[clone.Id].ProtectedContent);
    }

    private async Task<EmailNotificationMessage> CreateStoredMessageAsync(string content)
    {
        var message = new EmailNotificationMessage
        {
            Id = Guid.NewGuid().ToString(),
            NotificationType = "ResetPasswordEmailNotification",
            To = "customer@example.com",
            Subject = "Reset password link",
            Body = content,
            Status = NotificationMessageStatus.Error,
        };
        await _contentService.StoreAsync(message);

        _messageServiceMock
            .Setup(x => x.GetNotificationsMessageByIds(It.IsAny<string[]>()))
            .ReturnsAsync(() => [(NotificationMessage)message.Clone()]);

        return message;
    }

    private NotificationsController CreateController()
    {
        return new NotificationsController(
            Mock.Of<INotificationSearchService>(),
            Mock.Of<INotificationService>(),
            Mock.Of<INotificationTemplateRenderer>(),
            _senderMock.Object,
            Mock.Of<INotificationMessageSearchService>(),
            _messageServiceMock.Object,
            Mock.Of<INotificationMessageSenderFactory>(),
            new NotificationMessageResendService(_messageServiceMock.Object, _contentService, _senderMock.Object));
    }
}
