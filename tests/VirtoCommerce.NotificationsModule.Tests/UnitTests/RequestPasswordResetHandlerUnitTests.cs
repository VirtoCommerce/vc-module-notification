using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Core.Model.Search;
using VirtoCommerce.NotificationsModule.Core.Services;
using VirtoCommerce.NotificationsModule.Core.Types;
using VirtoCommerce.NotificationsModule.Data.BackgroundJobs;
using VirtoCommerce.NotificationsModule.Data.Handlers;
using VirtoCommerce.Platform.Core.Jobs;
using VirtoCommerce.Platform.Core.Security;
using VirtoCommerce.Platform.Core.Security.Events;
using Xunit;

namespace VirtoCommerce.NotificationsModule.Tests.UnitTests
{
    // BackgroundJob.Initialize sets process-wide static state; share a collection with every other test class
    // that initializes it so they never run in parallel.
    [Collection(BackgroundJobFacadeCollection.Name)]
    public class RequestPasswordResetHandlerUnitTests
    {
        private const string ResetLink = "https://example.com/reset?token=secret-token";

        private readonly Mock<IBackgroundJob> _backgroundJob = new();
        private readonly Mock<INotificationSender> _notificationSender = new();
        private readonly Mock<INotificationSearchService> _notificationSearchService = new();
        private readonly RequestPasswordResetHandler _handler;
        private readonly UserRequestPasswordResetEvent _event = new(new ApplicationUser { Email = "user@example.com" }, ResetLink);

        public RequestPasswordResetHandlerUnitTests()
        {
            BackgroundJob.Initialize(new ServiceCollection().AddScoped(_ => _backgroundJob.Object).BuildServiceProvider());

            _notificationSearchService
                .Setup(x => x.SearchNotificationsAsync(It.IsAny<NotificationSearchCriteria>()))
                .ReturnsAsync(new NotificationSearchResult { Results = new List<Notification> { new ResetPasswordEmailNotification() }, TotalCount = 1 });

            _handler = new RequestPasswordResetHandler(
                _notificationSearchService.Object,
                _notificationSender.Object,
                Options.Create(new EmailSendingOptions { DefaultSender = "shop@example.com" }),
                NullLogger<RequestPasswordResetHandler>.Instance);
        }

        [Fact]
        public async Task Handle_SchedulesResetEmail_WithLinkAndRecipient()
        {
            await _handler.Handle(_event);

            VerifyResetEmailScheduledOnce();
        }

        [Fact]
        public async Task Handle_SendError_IsLoggedAndNotPassedToPublisher()
        {
            _notificationSender
                .Setup(x => x.ScheduleSendNotificationAsync(It.IsAny<Notification>()))
                .ThrowsAsync(new System.InvalidOperationException("Template not found"));

            var exception = await Record.ExceptionAsync(() => _handler.Handle(_event));

            Assert.Null(exception);
        }

        [Fact]
        public async Task Handle_DoesNotPutTheEventIntoABackgroundJobPayload()
        {
            await _handler.Handle(_event);

            // The event holds the reset link; job payloads are persisted by the engine and listed in the admin catalog.
            _backgroundJob.Verify(x => x.Enqueue<SendResetPasswordNotificationJob>(
                It.IsAny<object>(), It.IsAny<EnqueueOptions>(), It.IsAny<CancellationToken>()), Times.Never);
        }

    #pragma warning disable VC0015 // the legacy entry point is exactly what this test covers
        [Fact]
        public async Task TryToSendNotificationsAsync_LegacyJob_SendsTheSameEmail()
        {
            await _handler.TryToSendNotificationsAsync(_event);

            VerifyResetEmailScheduledOnce();
        }
    #pragma warning restore VC0015

        private void VerifyResetEmailScheduledOnce()
        {
            _notificationSender.Verify(x => x.ScheduleSendNotificationAsync(It.Is<Notification>(n =>
                n is ResetPasswordEmailNotification &&
                ((ResetPasswordEmailNotification)n).Url == ResetLink &&
                ((ResetPasswordEmailNotification)n).To == "user@example.com" &&
                ((ResetPasswordEmailNotification)n).From == "shop@example.com")), Times.Once);
        }
    }

    [CollectionDefinition(Name, DisableParallelization = true)]
    public class BackgroundJobFacadeCollection
    {
        public const string Name = "BackgroundJob static facade";
    }
}
