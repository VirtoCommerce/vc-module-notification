using System;
using System.Linq;
using System.Threading.Tasks;
using Moq;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Core.Services;
using VirtoCommerce.NotificationsModule.Data.Model;
using VirtoCommerce.NotificationsModule.Data.Repositories;
using VirtoCommerce.NotificationsModule.Data.Services;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.Domain;
using VirtoCommerce.Platform.Core.Events;
using Xunit;

namespace VirtoCommerce.NotificationsModule.Tests.UnitTests;

/// <summary>
/// A message saved directly through <see cref="INotificationMessageService"/> (not through the sender) must not
/// reach the journal with its rendered content either.
/// </summary>
public class NotificationMessageServiceContentIsolationUnitTests
{
    private readonly Mock<INotificationRepository> _repositoryMock = new();
    private readonly Mock<INotificationMessageContentService> _contentServiceMock = new();
    private readonly NotificationMessageService _service;

    public NotificationMessageServiceContentIsolationUnitTests()
    {
        if (!AbstractTypeFactory<NotificationMessageEntity>.AllTypeInfos.SelectMany(x => x.AllSubclasses).Contains(typeof(EmailNotificationMessageEntity)))
        {
            AbstractTypeFactory<NotificationMessageEntity>.RegisterType<EmailNotificationMessageEntity>();
        }

        _repositoryMock.Setup(x => x.UnitOfWork).Returns(Mock.Of<IUnitOfWork>());
        _repositoryMock.Setup(x => x.GetMessagesByIdsAsync(It.IsAny<string[]>())).ReturnsAsync([]);

        _contentServiceMock
            .Setup(x => x.StoreAsync(It.IsAny<NotificationMessage>()))
            .Callback((NotificationMessage message) => message.SetRenderedContent("[REDACTED] content-ref:" + message.Id))
            .Returns(Task.CompletedTask);

        _service = new NotificationMessageService(() => _repositoryMock.Object, Mock.Of<IEventPublisher>(), _contentServiceMock.Object);
    }

    [Fact]
    public async Task SaveNotificationMessagesAsync_RenderedContent_IsMovedToProtectedStoreBeforeSave()
    {
        NotificationMessageEntity savedEntity = null;
        _repositoryMock.Setup(x => x.Add(It.IsAny<NotificationMessageEntity>())).Callback((NotificationMessageEntity entity) => savedEntity = entity);

        var message = new EmailNotificationMessage
        {
            NotificationType = "OrderPaidEmailNotification",
            From = "shop@example.com",
            To = "customer@example.com",
            Subject = "subject",
            Body = "secret body",
        };

        await _service.SaveNotificationMessagesAsync([message]);

        _contentServiceMock.Verify(x => x.StoreAsync(message), Times.Once);
        Assert.False(string.IsNullOrEmpty(message.Id));
        var savedBody = Assert.IsType<EmailNotificationMessageEntity>(savedEntity).Body;
        Assert.StartsWith("[REDACTED]", savedBody);
    }
}
