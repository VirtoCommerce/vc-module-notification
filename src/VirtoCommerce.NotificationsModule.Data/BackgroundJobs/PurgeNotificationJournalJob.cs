using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using VirtoCommerce.NotificationsModule.Data.Repositories;
using VirtoCommerce.Platform.Core.Jobs;
using VirtoCommerce.Platform.Core.Settings;
using JournalSettings = VirtoCommerce.NotificationsModule.Core.ModuleConstants.Settings.Journal;

namespace VirtoCommerce.NotificationsModule.Data.BackgroundJobs;

public class PurgeNotificationJournalPayload
{
    public int BatchSize { get; set; } = 1000;
}

/// <summary>
/// Recurring job that deletes journal entries older than <c>Notifications.Journal.Retention</c> days (about 13 months
/// by default). Runs on the <c>Notifications.Journal.PurgeCron</c> schedule while <c>Notifications.Journal.RetentionEnabled</c> is on.
/// </summary>
public class PurgeNotificationJournalJob(
    Func<INotificationMessageContentRepository> repositoryFactory,
    ISettingsManager settingsManager,
    ILogger<PurgeNotificationJournalJob> logger)
    : IBackgroundJobHandler<PurgeNotificationJournalPayload>
{
    public virtual async Task Execute(PurgeNotificationJournalPayload payload, IJobExecutionContext context, CancellationToken cancellationToken = default)
    {
        if (!await settingsManager.GetValueAsync<bool>(JournalSettings.RetentionEnabled))
        {
            return;
        }

        var retentionDays = await settingsManager.GetValueAsync<int>(JournalSettings.Retention);
        var createdBefore = DateTime.UtcNow.AddDays(-retentionDays);
        var batchSize = payload?.BatchSize > 0 ? payload.BatchSize : 1000;
        var total = 0;

        using (var repository = repositoryFactory())
        {
            int deleted;
            do
            {
                cancellationToken.ThrowIfCancellationRequested();
                deleted = await repository.DeleteJournalEntriesAsync(createdBefore, batchSize, cancellationToken);
                total += deleted;
            }
            while (deleted > 0);
        }

        if (total > 0)
        {
            logger.LogInformation("Deleted {Count} notification journal entries older than {Days} days.", total, retentionDays);
        }
    }
}
