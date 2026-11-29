using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using VirtoCommerce.NotificationsModule.Core;
using VirtoCommerce.NotificationsModule.Core.Extensions;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Core.Services;
using VirtoCommerce.NotificationsModule.Core.Types;
using VirtoCommerce.NotificationsModule.Tests.Common;
using VirtoCommerce.Platform.Core.Common;
using Xunit;

namespace VirtoCommerce.NotificationsModule.Tests.UnitTests;

/// <summary>
/// Content isolation must work for message kinds and notification types defined in other modules.
/// </summary>
public class NotificationContentExtensibilityUnitTests
{
    private readonly InMemoryNotificationMessageContentRepository _repository = new();

    public NotificationContentExtensibilityUnitTests()
    {
        RegisterNotificationType<LoyaltyOtpEmailNotification>();
        RegisterNotificationType<ExtendedResetPasswordEmailNotification>();
    }

    [Fact]
    public async Task CustomMessageKind_WithOverrides_IsIsolatedAndRestored()
    {
        var service = TestContent.CreateContentService(_repository);
        var message = new PushNotificationMessage
        {
            Id = Guid.NewGuid().ToString(),
            NotificationType = "OrderShippedPushNotification",
            Payload = "{\"title\":\"Shipped\",\"deepLink\":\"app://orders/42?token=abc\"}",
        };

        await service.StoreAsync(message);

        Assert.Equal(ModuleConstants.MessageContent.CreateReference(message.Id), message.Payload);
        Assert.Equal("PushNotification", _repository.Store[message.Id].Kind);
        Assert.True(message.HasContentReference());

        var result = await service.RestoreAsync(message);

        Assert.Equal(NotificationContentRestoreResult.Restored, result);
        Assert.Contains("token=abc", message.Payload);
    }

    [Fact]
    public async Task CustomMessageKind_WithoutOverrides_IsLeftAsIs()
    {
        var service = TestContent.CreateContentService(_repository);
        var message = new KindWithoutContentMessage { Id = Guid.NewGuid().ToString(), NotificationType = "Webhook", Url = "https://hooks.example/1" };

        await service.StoreAsync(message);
        var result = await service.RestoreAsync(message);

        Assert.Empty(_repository.Store);
        Assert.Equal("https://hooks.example/1", message.Url);
        Assert.Equal(NotificationContentRestoreResult.Restored, result);
    }

    [Fact]
    public async Task SensitiveAttribute_OnCustomNotificationType_UsesSensitiveRetention()
    {
        var service = TestContent.CreateContentService(_repository);
        var message = CreateEmailMessage(nameof(LoyaltyOtpEmailNotification));

        await service.StoreAsync(message);

        AssertExpiresIn(TimeSpan.FromMinutes(60), _repository.Store[message.Id].ExpiresAt);
    }

    [Fact]
    public async Task SensitiveAttribute_IsInherited_ByTypesThatExtendCoreTypes()
    {
        var service = TestContent.CreateContentService(_repository);
        var message = CreateEmailMessage(nameof(ExtendedResetPasswordEmailNotification));

        await service.StoreAsync(message);

        AssertExpiresIn(TimeSpan.FromMinutes(60), _repository.Store[message.Id].ExpiresAt);
    }

    [Fact]
    public async Task UnmarkedCustomType_CanBeMadeSensitive_ThroughTheSetting()
    {
        var defaults = TestContent.CreateContentService(_repository);
        var unlisted = CreateEmailMessage("PartnerMagicLinkEmailNotification");
        await defaults.StoreAsync(unlisted);

        var withListedType = TestContent.CreateContentService(_repository, settingsOverrides: new Dictionary<string, object>
        {
            [ModuleConstants.Settings.Content.SensitiveTypes.Name] = new object[] { "PartnerMagicLinkEmailNotification" },
        });
        var listed = CreateEmailMessage("PartnerMagicLinkEmailNotification");
        await withListedType.StoreAsync(listed);

        AssertExpiresIn(TimeSpan.FromMinutes(1440), _repository.Store[unlisted.Id].ExpiresAt);
        AssertExpiresIn(TimeSpan.FromMinutes(60), _repository.Store[listed.Id].ExpiresAt);
    }

    [Fact]
    public void CoreSecretBearingTypes_AreMarkedSensitive()
    {
        Type[] secretBearing =
        [
            typeof(ResetPasswordEmailNotification),
            typeof(ResetPasswordSmsNotification),
            typeof(Notifications.Core.Types.TwoFactorEmailNotification),
            typeof(TwoFactorSmsNotification),
            typeof(ChangePhoneNumberSmsNotification),
            typeof(ConfirmationEmailNotification),
            typeof(RegistrationInvitationEmailNotification),
            typeof(RegistrationInvitationCustomerEmailNotification),
        ];

        Assert.All(secretBearing, type =>
            Assert.True(Attribute.IsDefined(type, typeof(SensitiveNotificationAttribute), inherit: true), type.Name));
        Assert.False(Attribute.IsDefined(typeof(RegistrationEmailNotification), typeof(SensitiveNotificationAttribute), inherit: true));
    }

    private static void RegisterNotificationType<T>() where T : Notification
    {
        if (!AbstractTypeFactory<Notification>.AllTypeInfos.Any(x => x.Type == typeof(T)))
        {
            AbstractTypeFactory<Notification>.RegisterType<T>();
        }
    }

    private static EmailNotificationMessage CreateEmailMessage(string notificationType)
    {
        return new EmailNotificationMessage
        {
            Id = Guid.NewGuid().ToString(),
            NotificationType = notificationType,
            To = "customer@example.com",
            Subject = "Subject",
            Body = "Your code is 123456",
        };
    }

    private static void AssertExpiresIn(TimeSpan expected, DateTime expiresAt)
    {
        Assert.InRange(expiresAt - DateTime.UtcNow, expected - TimeSpan.FromMinutes(1), expected);
    }

    /// <summary>A channel defined by another module: one payload field, exposed through the content overrides.</summary>
    private sealed class PushNotificationMessage : NotificationMessage
    {
        public override string Kind => "PushNotification";

        public string Payload { get; set; }

        public override string GetRenderedContent() => Payload;

        public override void SetRenderedContent(string content) => Payload = content;
    }

    /// <summary>A kind that keeps the defaults: nothing to isolate.</summary>
    private sealed class KindWithoutContentMessage : NotificationMessage
    {
        public override string Kind => "Webhook";

        public string Url { get; set; }
    }

    [SensitiveNotification]
    private sealed class LoyaltyOtpEmailNotification() : EmailNotification(nameof(LoyaltyOtpEmailNotification))
    {
        public string Code { get; set; }
    }

    private sealed class ExtendedResetPasswordEmailNotification() : ResetPasswordEmailNotification(nameof(ExtendedResetPasswordEmailNotification))
    {
        public string StoreName { get; set; }
    }
}
