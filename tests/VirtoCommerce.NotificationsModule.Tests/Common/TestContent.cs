using System.Collections.Generic;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Core.Services;
using VirtoCommerce.NotificationsModule.Data.Services;

namespace VirtoCommerce.NotificationsModule.Tests.Common;

/// <summary>
/// Content-isolation helpers shared by this test project and the sample module's tests.
/// </summary>
public static class TestContent
{
    /// <summary>
    /// The real content service over an in-memory store. Pass another <paramref name="dataProtectionProvider"/>
    /// to simulate an instance with a different key ring.
    /// </summary>
    public static NotificationMessageContentService CreateContentService(
        InMemoryNotificationMessageContentRepository repository,
        IDataProtectionProvider dataProtectionProvider = null,
        IDictionary<string, object> settingsOverrides = null)
    {
        return new NotificationMessageContentService(
            () => repository,
            new NotificationContentProtector(dataProtectionProvider ?? new EphemeralDataProtectionProvider()),
            TestSettings.CreateSettingsManager(settingsOverrides).Object,
            NullLogger<NotificationMessageContentService>.Instance);
    }

    /// <summary>
    /// A content service that leaves content on the message, for tests about something other than isolation.
    /// </summary>
    public static Mock<INotificationMessageContentService> CreatePassThroughContentService()
    {
        var contentService = new Mock<INotificationMessageContentService>();
        contentService
            .Setup(x => x.RestoreAsync(It.IsAny<NotificationMessage>()))
            .ReturnsAsync(NotificationContentRestoreResult.Restored);

        return contentService;
    }
}
