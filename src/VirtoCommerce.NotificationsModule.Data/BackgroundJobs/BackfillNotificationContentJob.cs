using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using VirtoCommerce.NotificationsModule.Core;
using VirtoCommerce.NotificationsModule.Data.Repositories;
using VirtoCommerce.Platform.Core.Jobs;
using VirtoCommerce.Platform.Core.Settings;

namespace VirtoCommerce.NotificationsModule.Data.BackgroundJobs;

public class BackfillNotificationContentPayload
{
    public int BatchSize { get; set; } = 500;
}

/// <summary>
/// One-time job after the upgrade: replaces rendered content of finished messages created before the protected
/// store existed with the "[REDACTED]" marker. Pending messages are left to deliver. Rows are never deleted.
/// Covers the email and SMS kinds; a module with its own message entity overrides
/// <see cref="INotificationMessageContentRepository.RedactLegacyContentAsync"/> to include it.
/// </summary>
public class BackfillNotificationContentJob(
    Func<INotificationMessageContentRepository> repositoryFactory,
    ISettingsManager settingsManager,
    ILogger<BackfillNotificationContentJob> logger)
    : IBackgroundJobHandler<BackfillNotificationContentPayload>
{
    public virtual async Task Execute(BackfillNotificationContentPayload payload, IJobExecutionContext context, CancellationToken cancellationToken = default)
    {
        if (await settingsManager.GetValueAsync<bool>(ModuleConstants.Settings.Content.BackfillCompleted))
        {
            return;
        }

        var batchSize = payload?.BatchSize > 0 ? payload.BatchSize : 500;
        var total = 0;

        using (var repository = repositoryFactory())
        {
            int updated;
            do
            {
                cancellationToken.ThrowIfCancellationRequested();
                updated = await repository.RedactLegacyContentAsync(ModuleConstants.MessageContent.RedactedMarker, batchSize, cancellationToken);
                total += updated;
            }
            while (updated > 0);
        }

        await settingsManager.SetValueAsync(ModuleConstants.Settings.Content.BackfillCompleted.Name, true);

        logger.LogInformation("Redacted stored content of {Count} notification messages created before content isolation.", total);
    }
}
