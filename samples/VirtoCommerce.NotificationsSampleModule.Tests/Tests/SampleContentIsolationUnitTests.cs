using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Moq;
using VirtoCommerce.NotificationsModule.Core;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Core.Services;
using VirtoCommerce.NotificationsModule.Data.Senders;
using VirtoCommerce.NotificationsModule.Tests.Common;
using VirtoCommerce.NotificationsSampleModule.Web.Models;
using VirtoCommerce.NotificationsSampleModule.Web.Types;
using VirtoCommerce.Platform.Core.Common;
using Xunit;

namespace VirtoCommerce.NotificationsSampleModule.Tests;

/// <summary>
/// Shows that a third-party module plugs into content isolation without changes to the notification module:
/// a custom channel through the message content overrides, and a custom secret-bearing type through the attribute.
/// </summary>
public class SampleContentIsolationUnitTests
{
    private readonly InMemoryNotificationMessageContentRepository _contentRepository = new();

    public SampleContentIsolationUnitTests()
    {
        if (!AbstractTypeFactory<NotificationMessage>.AllTypeInfos.Any(x => x.Type == typeof(TwitterNotificationMessage)))
        {
            AbstractTypeFactory<NotificationMessage>.RegisterType<TwitterNotificationMessage>();
        }

        if (!AbstractTypeFactory<Notification>.AllTypeInfos.Any(x => x.Type == typeof(CustomerInvitationNotification)))
        {
            AbstractTypeFactory<Notification>.RegisterType<CustomerInvitationNotification>();
        }
    }

    [Fact]
    public async Task TwitterMessage_PostIsStoredProtected_AndRestoredForDelivery()
    {
        var contentService = TestContent.CreateContentService(_contentRepository);
        var message = new TwitterNotificationMessage
        {
            Id = Guid.NewGuid().ToString(),
            NotificationType = nameof(PostTwitterNotification),
            Post = "Flash sale for subscribers: https://shop.example/sale?code=VIP-2026",
        };

        await contentService.StoreAsync(message);

        Assert.Equal(ModuleConstants.MessageContent.CreateReference(message.Id), message.Post);
        Assert.DoesNotContain("VIP-2026", _contentRepository.Store[message.Id].ProtectedContent);

        var result = await contentService.RestoreAsync(message);

        Assert.Equal(NotificationContentRestoreResult.Restored, result);
        Assert.Contains("VIP-2026", message.Post);
    }

    [Fact]
    public async Task PostTwitterNotification_ProviderGetsThePost_JournalOnlyTheMarker()
    {
        var savedPosts = new List<string>();
        var deliveredPosts = new List<string>();
        TwitterNotificationMessage journalRow = null;

        var messageService = new Mock<INotificationMessageService>();
        messageService
            .Setup(x => x.SaveNotificationMessagesAsync(It.IsAny<NotificationMessage[]>()))
            .Callback<NotificationMessage[]>(messages =>
            {
                journalRow = (TwitterNotificationMessage)messages.Single().Clone();
                savedPosts.Add(journalRow.Post);
            })
            .Returns(Task.CompletedTask);
        messageService
            .Setup(x => x.GetNotificationsMessageByIds(It.IsAny<string[]>()))
            .ReturnsAsync(() => [(NotificationMessage)journalRow.Clone()]);

        var twitterSender = new Mock<INotificationMessageSender>();
        twitterSender
            .Setup(x => x.SendNotificationAsync(It.IsAny<NotificationMessage>()))
            .Callback<NotificationMessage>(message => deliveredPosts.Add(((TwitterNotificationMessage)message).Post))
            .Returns(Task.CompletedTask);
        var senderFactory = new Mock<INotificationMessageSenderFactory>();
        senderFactory.Setup(x => x.GetSender(It.IsAny<NotificationMessage>())).Returns(twitterSender.Object);

        var sender = new NotificationSender(
            Mock.Of<INotificationTemplateRenderer>(),
            messageService.Object,
            senderFactory.Object,
            TestContent.CreateContentService(_contentRepository));

        var result = await sender.SendNotificationAsync(new PostTwitterNotification { Post = "New arrivals are live", IsActive = true });

        Assert.True(result.IsSuccess);
        Assert.Equal("New arrivals are live", Assert.Single(deliveredPosts));
        Assert.All(savedPosts, post => Assert.StartsWith(ModuleConstants.MessageContent.ReferencePrefix, post));
        Assert.Empty(_contentRepository.Store);
    }

    [Fact]
    public async Task CustomerInvitationNotification_IsSensitive_ContentExpiresSooner()
    {
        var contentService = TestContent.CreateContentService(_contentRepository);
        var message = new EmailNotificationMessage
        {
            Id = Guid.NewGuid().ToString(),
            NotificationType = nameof(CustomerInvitationNotification),
            To = "buyer@example.com",
            Subject = "You're invited",
            Body = "Activate your account: https://shop.example/activate?token=abc",
        };

        await contentService.StoreAsync(message);

        var lifetime = _contentRepository.Store[message.Id].ExpiresAt - DateTime.UtcNow;
        Assert.InRange(lifetime, TimeSpan.FromMinutes(59), TimeSpan.FromMinutes(60));
    }
}
