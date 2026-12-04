using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using VirtoCommerce.NotificationsModule.Core;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Core.Services;
using VirtoCommerce.NotificationsModule.Core.Types;
using VirtoCommerce.NotificationsModule.Data.Services;
using VirtoCommerce.NotificationsModule.Tests.Common;
using VirtoCommerce.Platform.Core.Common;
using Xunit;

namespace VirtoCommerce.NotificationsModule.Tests.UnitTests;

public class NotificationMessageContentServiceUnitTests
{
    private const string Secret = "https://shop.example/reset?userId=42&token=CfDJ8-secret-token";

    private readonly InMemoryNotificationMessageContentRepository _repository = new();
    private readonly IDataProtectionProvider _dataProtectionProvider = new EphemeralDataProtectionProvider();

    public NotificationMessageContentServiceUnitTests()
    {
        // The registrar does this at startup; sensitivity of core types comes from [SensitiveNotification] on the registered class.
        if (!AbstractTypeFactory<Notification>.AllTypeInfos.Any(x => x.Type == typeof(ResetPasswordEmailNotification)))
        {
            AbstractTypeFactory<Notification>.RegisterType<ResetPasswordEmailNotification>();
        }
    }

    [Fact]
    public async Task StoreAsync_ProtectsContent_AndLeavesOnlyReferenceOnMessage()
    {
        var service = CreateService();
        var message = CreateEmailMessage("ResetPasswordEmailNotification", $"<a href=\"{Secret}\">reset</a>");

        await service.StoreAsync(message);

        Assert.Equal(ModuleConstants.MessageContent.CreateReference(message.Id), message.Body);
        var stored = _repository.Store[message.Id];
        Assert.DoesNotContain("token=", stored.ProtectedContent);
        Assert.Equal(nameof(EmailNotification), stored.Kind);
    }

    [Fact]
    public async Task StoreAsync_SensitiveType_ExpiresSooner()
    {
        var service = CreateService();
        var sensitive = CreateEmailMessage("ResetPasswordEmailNotification", "reset");
        var ordinary = CreateEmailMessage("OrderPaidEmailNotification", "paid");

        await service.StoreAsync(sensitive);
        await service.StoreAsync(ordinary);

        AssertExpiresIn(TimeSpan.FromMinutes(60), _repository.Store[sensitive.Id].ExpiresAt);
        AssertExpiresIn(TimeSpan.FromMinutes(1440), _repository.Store[ordinary.Id].ExpiresAt);
    }

    [Fact]
    public async Task StoreAsync_EmptyContent_LeavesMessageUnchanged()
    {
        var service = CreateService();
        var message = CreateEmailMessage("OrderPaidEmailNotification", null);

        await service.StoreAsync(message);

        Assert.Null(message.Body);
        Assert.Empty(_repository.Store);
    }

    [Theory]
    [InlineData("[REDACTED]" + Secret)]
    [InlineData("[REDACTED] content-ref:other-message " + Secret)]
    public async Task StoreAsync_RenderedContentStartsWithMarker_IsStillProtected(string renderedContent)
    {
        var service = CreateService();
        var message = CreateEmailMessage("ResetPasswordEmailNotification", renderedContent);

        await service.StoreAsync(message);

        Assert.Equal(ModuleConstants.MessageContent.CreateReference(message.Id), message.Body);
        Assert.True(_repository.Store.ContainsKey(message.Id));
    }

    [Fact]
    public async Task StoreAsync_OwnReference_IsNotStoredAgain()
    {
        var service = CreateService();
        var message = CreateEmailMessage("ResetPasswordEmailNotification", Secret);
        await service.StoreAsync(message);
        var stored = _repository.Store[message.Id].ProtectedContent;

        await service.StoreAsync(message);

        Assert.Equal(stored, _repository.Store[message.Id].ProtectedContent);
        Assert.Equal(ModuleConstants.MessageContent.CreateReference(message.Id), message.Body);
    }

    [Fact]
    public async Task RestoreAsync_ReturnsOriginalContent_ForReference()
    {
        var service = CreateService();
        var message = CreateEmailMessage("ResetPasswordEmailNotification", Secret);
        await service.StoreAsync(message);

        var result = await service.TryRestoreAsync(message);

        Assert.True(result);
        Assert.Equal(Secret, message.Body);
    }

    [Fact]
    public async Task RestoreAsync_SmsMessage_RestoresMessageText()
    {
        var service = CreateService();
        var message = new SmsNotificationMessage { Id = Guid.NewGuid().ToString(), NotificationType = "TwoFactorSmsNotification", Message = "Code 123456" };
        await service.StoreAsync(message);
        Assert.StartsWith(ModuleConstants.MessageContent.ReferencePrefix, message.Message);

        var result = await service.TryRestoreAsync(message);

        Assert.True(result);
        Assert.Equal("Code 123456", message.Message);
    }

    [Fact]
    public async Task RestoreAsync_ContentNotStored_IsLeftOnTheMessage()
    {
        var service = CreateService();
        var message = CreateEmailMessage("OrderPaidEmailNotification", "body of a message saved directly");

        var result = await service.TryRestoreAsync(message);

        Assert.True(result);
        Assert.Equal("body of a message saved directly", message.Body);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task PurgeExpiredAsync_NonPositiveBatchSize_Throws(int batchSize)
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => CreateService().PurgeExpiredAsync(batchSize, CancellationToken.None));
    }

    [Fact]
    public async Task RestoreAsync_ExpiredContent_IsUnavailable()
    {
        var service = CreateService();
        var message = CreateEmailMessage("ResetPasswordEmailNotification", Secret);
        await service.StoreAsync(message);
        _repository.Store[message.Id].ExpiresAt = DateTime.UtcNow.AddSeconds(-1);

        var result = await service.TryRestoreAsync(message);

        Assert.False(result);
        Assert.DoesNotContain("token=", message.Body);
    }

    [Fact]
    public async Task RestoreAsync_KeyRingNotShared_IsUnavailable()
    {
        var message = CreateEmailMessage("ResetPasswordEmailNotification", Secret);
        await CreateService().StoreAsync(message);

        // Another instance with its own key ring can't decrypt.
        var otherInstance = CreateService(new EphemeralDataProtectionProvider());
        var result = await otherInstance.TryRestoreAsync(message);

        Assert.False(result);
    }

    [Fact]
    public async Task RestoreAsync_RedactedWithoutReference_IsUnavailable()
    {
        var service = CreateService();
        var message = CreateEmailMessage("OrderPaidEmailNotification", ModuleConstants.MessageContent.RedactedMarker);

        var result = await service.TryRestoreAsync(message);

        Assert.False(result);
    }

    [Fact]
    public async Task Encryption_IsAlwaysOn_NoSettingCanTurnItOff()
    {
        var service = CreateService();
        var message = CreateEmailMessage("OrderPaidEmailNotification", "plain body");

        await service.StoreAsync(message);

        Assert.NotEqual("plain body", _repository.Store[message.Id].ProtectedContent);
        Assert.DoesNotContain(ModuleConstants.Settings.AllSettings, x => x.Name.Contains("Protection", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task CopyAsync_CopiesLiveContent_KeepsExpiry()
    {
        var service = CreateService();
        var message = CreateEmailMessage("ResetPasswordEmailNotification", Secret);
        await service.StoreAsync(message);
        var targetId = Guid.NewGuid().ToString();

        var copied = await service.CopyAsync(message.Id, targetId);

        Assert.True(copied);
        Assert.Equal(_repository.Store[message.Id].ExpiresAt, _repository.Store[targetId].ExpiresAt);
        var clone = CreateEmailMessage("ResetPasswordEmailNotification", ModuleConstants.MessageContent.CreateReference(targetId));
        clone.Id = targetId;
        Assert.True(await service.TryRestoreAsync(clone));
        Assert.Equal(Secret, clone.Body);
    }

    [Fact]
    public async Task CopyAsync_ExpiredOrMissingContent_ReturnsFalse()
    {
        var service = CreateService();
        var message = CreateEmailMessage("ResetPasswordEmailNotification", Secret);
        await service.StoreAsync(message);
        _repository.Store[message.Id].ExpiresAt = DateTime.UtcNow.AddMinutes(-1);

        Assert.False(await service.CopyAsync(message.Id, Guid.NewGuid().ToString()));
        Assert.False(await service.CopyAsync("missing", Guid.NewGuid().ToString()));
    }

    [Fact]
    public async Task PurgeExpiredAsync_DeletesOnlyExpiredRows()
    {
        var service = CreateService();
        var live = CreateEmailMessage("OrderPaidEmailNotification", "live");
        var expired = CreateEmailMessage("OrderPaidEmailNotification", "expired");
        await service.StoreAsync(live);
        await service.StoreAsync(expired);
        _repository.Store[expired.Id].ExpiresAt = DateTime.UtcNow.AddMinutes(-1);

        var deleted = await service.PurgeExpiredAsync(100, CancellationToken.None);

        Assert.Equal(1, deleted);
        Assert.True(_repository.Store.ContainsKey(live.Id));
        Assert.False(_repository.Store.ContainsKey(expired.Id));
    }

    [Fact]
    public void Protector_ExpiredPayload_CantBeUnprotected()
    {
        var protector = new NotificationContentProtector(_dataProtectionProvider);
        var payload = protector.Protect(Secret, DateTime.UtcNow.AddSeconds(-1));

        Assert.False(protector.TryUnprotect(payload, out var content));
        Assert.Null(content);
    }

    private NotificationMessageContentService CreateService(IDataProtectionProvider dataProtectionProvider = null, IDictionary<string, object> settingsOverrides = null)
    {
        return new NotificationMessageContentService(
            () => _repository,
            new NotificationContentProtector(dataProtectionProvider ?? _dataProtectionProvider),
            TestSettings.CreateSettingsManager(settingsOverrides).Object,
            NullLogger<NotificationMessageContentService>.Instance);
    }

    private static EmailNotificationMessage CreateEmailMessage(string notificationType, string body)
    {
        return new EmailNotificationMessage
        {
            Id = Guid.NewGuid().ToString(),
            NotificationType = notificationType,
            From = "from@example.com",
            To = "to@example.com",
            Subject = "Subject",
            Body = body,
        };
    }

    private static void AssertExpiresIn(TimeSpan expected, DateTime expiresAt)
    {
        var actual = expiresAt - DateTime.UtcNow;
        Assert.InRange(actual, expected - TimeSpan.FromMinutes(1), expected);
    }
}
