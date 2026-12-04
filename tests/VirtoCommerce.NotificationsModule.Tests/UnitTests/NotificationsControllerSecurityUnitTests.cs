using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VirtoCommerce.NotificationsModule.Core.Exceptions;
using Moq;
using VirtoCommerce.NotificationsModule.Core;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Core.Model.Search;
using VirtoCommerce.NotificationsModule.Core.Services;
using VirtoCommerce.NotificationsModule.Tests.NotificationTypes;
using VirtoCommerce.NotificationsModule.Web.Controllers;
using VirtoCommerce.NotificationsModule.Web.Model;
using VirtoCommerce.Platform.Core.Common;
using Xunit;

namespace VirtoCommerce.NotificationsModule.Tests.UnitTests
{
    public class NotificationsControllerSecurityUnitTests
    {
        private readonly Mock<INotificationSearchService> _searchServiceMock = new();
        private readonly Mock<INotificationSender> _notificationSenderMock = new();
        private readonly Mock<INotificationMessageSenderFactory> _senderFactoryMock = new();
        private readonly Mock<INotificationMessageSender> _messageSenderMock = new();
        private readonly Mock<INotificationTemplateRenderer> _rendererMock = new();
        private readonly NotificationsController _controller;

        public NotificationsControllerSecurityUnitTests()
        {
            if (!AbstractTypeFactory<NotificationMessage>.AllTypeInfos.SelectMany(x => x.AllSubclasses).Contains(typeof(EmailNotificationMessage)))
            {
                AbstractTypeFactory<NotificationMessage>.RegisterType<EmailNotificationMessage>();
            }

            _rendererMock
                .Setup(x => x.RenderAsync(It.IsAny<NotificationRenderContext>()))
                .ReturnsAsync((NotificationRenderContext context) => context.Template);
            _senderFactoryMock
                .Setup(x => x.GetSender(It.IsAny<NotificationMessage>()))
                .Returns(_messageSenderMock.Object);

            _controller = new NotificationsController(
                _searchServiceMock.Object,
                Mock.Of<INotificationService>(),
                _rendererMock.Object,
                _notificationSenderMock.Object,
                Mock.Of<INotificationMessageSearchService>(),
                Mock.Of<INotificationMessageService>(),
                _senderFactoryMock.Object,
                Mock.Of<INotificationMessageResendService>());
        }

        [Fact]
        public async Task RenderingTemplate_RenderLimitExceeded_ReturnsBadRequest()
        {
            _rendererMock
                .Setup(x => x.RenderAsync(It.IsAny<NotificationRenderContext>()))
                .ThrowsAsync(new NotificationTemplateRenderException("The template took longer than 00:00:30 to render."));

            var result = await _controller.RenderingTemplate(new NotificationTemplateRequest { Text = "x", Data = CreateUntrustedEmailNotification() }, "default");

            Assert.IsType<BadRequestObjectResult>(result);
        }

        [Fact]
        public void SharePreview_RequiresUpdatePermission()
        {
            var method = typeof(NotificationsController).GetMethod(nameof(NotificationsController.SharePreview));

            var policies = method!.GetCustomAttributes<AuthorizeAttribute>().Select(x => x.Policy).ToList();

            Assert.Contains(ModuleConstants.Security.Permissions.Update, policies);
            Assert.DoesNotContain(ModuleConstants.Security.Permissions.ReadTemplates, policies);
        }

        [Fact]
        public async Task SharePreview_CallerSetsSenderCopiesAndAttachments_SendsOnlyToRecipient()
        {
            EmailNotificationMessage sentMessage = null;
            _messageSenderMock
                .Setup(x => x.SendNotificationAsync(It.IsAny<NotificationMessage>()))
                .Callback((NotificationMessage message) => sentMessage = (EmailNotificationMessage)message)
                .Returns(Task.CompletedTask);

            var request = new NotificationTemplateRequest
            {
                Text = "body",
                Data = CreateUntrustedEmailNotification(),
            };

            await _controller.SharePreview(request, "default");

            Assert.NotNull(sentMessage);
            Assert.Equal("me@example.com", sentMessage.To);
            Assert.Null(sentMessage.From);
            Assert.Null(sentMessage.ReplyTo);
            Assert.True(sentMessage.CC.IsNullOrEmpty());
            Assert.True(sentMessage.BCC.IsNullOrEmpty());
            Assert.True(sentMessage.Attachments.IsNullOrEmpty());
        }

        [Fact]
        public async Task SendNotification_CallerSuppliesAttachments_AttachmentsIgnored()
        {
            Notification sentNotification = null;
            SetupStoredNotification();
            _notificationSenderMock
                .Setup(x => x.SendNotificationAsync(It.IsAny<Notification>()))
                .Callback((Notification notification) => sentNotification = notification)
                .ReturnsAsync(new NotificationSendResult());

            await _controller.SendNotification(CreateUntrustedEmailNotification());

            var email = Assert.IsType<EmailNotification>(sentNotification, exactMatch: false);
            Assert.Equal("me@example.com", email.To);
            Assert.True(email.Attachments.IsNullOrEmpty());
        }

        [Fact]
        public async Task ScheduleSendNotification_CallerSuppliesAttachments_AttachmentsIgnored()
        {
            Notification scheduledNotification = null;
            SetupStoredNotification();
            _notificationSenderMock
                .Setup(x => x.ScheduleSendNotificationAsync(It.IsAny<Notification>()))
                .Callback((Notification notification) => scheduledNotification = notification)
                .Returns(Task.CompletedTask);

            await _controller.ScheduleSendNotification(CreateUntrustedEmailNotification());

            var email = Assert.IsType<EmailNotification>(scheduledNotification, exactMatch: false);
            Assert.Equal("me@example.com", email.To);
            Assert.True(email.Attachments.IsNullOrEmpty());
        }

        private void SetupStoredNotification()
        {
            _searchServiceMock
                .Setup(x => x.SearchNotificationsAsync(It.IsAny<NotificationSearchCriteria>()))
                .ReturnsAsync(new NotificationSearchResult { Results = [new SampleEmailNotification()] });
        }

        private static SampleEmailNotification CreateUntrustedEmailNotification()
        {
            return new SampleEmailNotification
            {
                From = "ceo@example.com",
                To = "me@example.com",
                ReplyTo = "reply@example.com",
                CC = ["cc@example.com"],
                BCC = ["bcc@example.com"],
                Attachments = new List<EmailAttachment>
                {
                    new() { FileName = "appsettings.json", Url = "appsettings.json" },
                    new() { FileName = "metadata.txt", Url = "http://169.254.169.254/latest/meta-data/" },
                },
                Templates = [new EmailNotificationTemplate { LanguageCode = null, Subject = "subject", Body = "body" }],
            };
        }
    }
}
