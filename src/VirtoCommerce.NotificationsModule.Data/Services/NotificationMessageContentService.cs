using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using VirtoCommerce.NotificationsModule.Core;
using VirtoCommerce.NotificationsModule.Core.Extensions;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Core.Services;
using VirtoCommerce.NotificationsModule.Data.Model;
using VirtoCommerce.NotificationsModule.Data.Repositories;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.Settings;
using ContentSettings = VirtoCommerce.NotificationsModule.Core.ModuleConstants.Settings.Content;

namespace VirtoCommerce.NotificationsModule.Data.Services;

/// <summary>
/// Default <see cref="INotificationMessageContentService"/>. Works for every message kind that overrides
/// <see cref="NotificationMessage.GetRenderedContent"/> and <see cref="NotificationMessage.SetRenderedContent"/>.
/// </summary>
public class NotificationMessageContentService(
    Func<INotificationMessageContentRepository> repositoryFactory,
    NotificationContentProtector protector,
    ISettingsManager settingsManager,
    ILogger<NotificationMessageContentService> logger)
    : INotificationMessageContentService
{
    public virtual Task StoreAsync(NotificationMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        return StoreInternalAsync(message);
    }

    private async Task StoreInternalAsync(NotificationMessage message)
    {
        var content = message.GetRenderedContent();
        if (string.IsNullOrEmpty(content) || IsAlreadyRedacted(message, content))
        {
            // Nothing rendered (the validator reports it), a kind without content, or already moved to the store.
            return;
        }

        if (string.IsNullOrEmpty(message.Id))
        {
            throw new InvalidOperationException("The message must have an Id before its content is stored.");
        }

        var now = DateTime.UtcNow;
        var expiresAt = now + await GetRetentionAsync(message.NotificationType);

        using (var repository = repositoryFactory())
        {
            var entity = await repository.GetByMessageIdAsync(message.Id);
            if (entity == null)
            {
                entity = AbstractTypeFactory<NotificationMessageContentEntity>.TryCreateInstance();
                entity.MessageId = message.Id;
                repository.Add(entity);
            }

            entity.Kind = message.Kind;
            entity.ProtectedContent = protector.Protect(content, expiresAt);
            entity.ExpiresAt = expiresAt;
            entity.CreatedDate = now;

            await repository.UnitOfWork.CommitAsync();
        }

        message.SetContentReference();
    }

    /// <summary>
    /// Only the exact marker values count as redacted. Rendered content that merely starts with the marker
    /// (a template can print it) is still real content and is moved to the store.
    /// </summary>
    private static bool IsAlreadyRedacted(NotificationMessage message, string content)
    {
        return content == ModuleConstants.MessageContent.RedactedMarker ||
               (!string.IsNullOrEmpty(message.Id) && content == ModuleConstants.MessageContent.CreateReference(message.Id));
    }

    public virtual Task<bool> TryRestoreAsync(NotificationMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        return TryRestoreInternalAsync(message);
    }

    private async Task<bool> TryRestoreInternalAsync(NotificationMessage message)
    {
        if (!message.IsContentRedacted)
        {
            // The content never went through the protected store (the message was saved directly): it is already here.
            return true;
        }

        if (!message.HasContentReference())
        {
            // Plain marker: the content was redacted by the upgrade migration and is gone.
            return false;
        }

        NotificationMessageContentEntity entity;
        using (var repository = repositoryFactory())
        {
            entity = await repository.GetByMessageIdAsync(message.Id);
        }

        if (entity == null || entity.ExpiresAt <= DateTime.UtcNow)
        {
            return false;
        }

        if (!protector.TryUnprotect(entity.ProtectedContent, out var content))
        {
            logger.LogWarning("Content of notification message {MessageId} can't be decrypted: it has expired or the Data Protection key ring isn't shared by all instances.", message.Id);
            return false;
        }

        message.SetRenderedContent(content);

        return true;
    }

    public virtual Task<bool> CopyAsync(string sourceMessageId, string targetMessageId)
    {
        ArgumentNullException.ThrowIfNull(sourceMessageId);
        ArgumentNullException.ThrowIfNull(targetMessageId);

        return CopyInternalAsync(sourceMessageId, targetMessageId);
    }

    private async Task<bool> CopyInternalAsync(string sourceMessageId, string targetMessageId)
    {
        using var repository = repositoryFactory();

        var source = await repository.GetByMessageIdAsync(sourceMessageId);
        if (source == null || source.ExpiresAt <= DateTime.UtcNow)
        {
            return false;
        }

        // The payload is bound to the purpose, not to the message, so it can be copied as is; the expiry stays the same.
        var target = AbstractTypeFactory<NotificationMessageContentEntity>.TryCreateInstance();
        target.MessageId = targetMessageId;
        target.Kind = source.Kind;
        target.ProtectedContent = source.ProtectedContent;
        target.ExpiresAt = source.ExpiresAt;
        target.CreatedDate = DateTime.UtcNow;
        repository.Add(target);

        await repository.UnitOfWork.CommitAsync();

        return true;
    }

    public virtual Task DeleteAsync(IList<string> messageIds)
    {
        ArgumentNullException.ThrowIfNull(messageIds);

        return DeleteInternalAsync(messageIds);
    }

    private async Task DeleteInternalAsync(IList<string> messageIds)
    {
        using var repository = repositoryFactory();
        await repository.DeleteByMessageIdsAsync(messageIds);
    }

    public virtual Task<int> PurgeExpiredAsync(int batchSize, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(batchSize);

        return PurgeExpiredInternalAsync(batchSize, cancellationToken);
    }

    private async Task<int> PurgeExpiredInternalAsync(int batchSize, CancellationToken cancellationToken)
    {
        var total = 0;

        using var repository = repositoryFactory();

        while (!cancellationToken.IsCancellationRequested)
        {
            var deleted = await repository.DeleteExpiredAsync(DateTime.UtcNow, batchSize, cancellationToken);
            total += deleted;

            if (deleted < batchSize)
            {
                break;
            }
        }

        return total;
    }

    protected virtual async Task<TimeSpan> GetRetentionAsync(string notificationType)
    {
        var minutes = await IsSensitiveAsync(notificationType)
            ? await settingsManager.GetValueAsync<int>(ContentSettings.SensitiveRetention)
            : await settingsManager.GetValueAsync<int>(ContentSettings.Retention);

        return TimeSpan.FromMinutes(minutes);
    }

    /// <summary>
    /// A type is sensitive when its class (or a base class) has <see cref="SensitiveNotificationAttribute"/>,
    /// or when it is listed in the <c>Notifications.Content.SensitiveTypes</c> setting.
    /// </summary>
    protected virtual async Task<bool> IsSensitiveAsync(string notificationType)
    {
        if (string.IsNullOrEmpty(notificationType))
        {
            return false;
        }

        var notificationClass = AbstractTypeFactory<Notification>.FindTypeInfoByName(notificationType)?.Type;
        if (notificationClass?.GetCustomAttribute<SensitiveNotificationAttribute>(inherit: true) != null)
        {
            return true;
        }

        var sensitiveTypes = await settingsManager.GetObjectSettingAsync(ContentSettings.SensitiveTypes.Name);

        return sensitiveTypes?.AllowedValues?
            .Select(x => x?.ToString())
            .Contains(notificationType, StringComparer.OrdinalIgnoreCase) == true;
    }
}
