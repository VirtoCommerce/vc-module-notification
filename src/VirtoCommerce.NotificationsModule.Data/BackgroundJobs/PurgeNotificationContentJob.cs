using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using VirtoCommerce.NotificationsModule.Core.Services;
using VirtoCommerce.Platform.Core.Jobs;

namespace VirtoCommerce.NotificationsModule.Data.BackgroundJobs;

public class PurgeNotificationContentPayload
{
    public int BatchSize { get; set; } = 1000;
}

/// <summary>
/// Recurring job that deletes stored message content past its expiry. Journal rows are never deleted.
/// </summary>
public class PurgeNotificationContentJob(
    INotificationMessageContentService contentService,
    ILogger<PurgeNotificationContentJob> logger)
    : IBackgroundJobHandler<PurgeNotificationContentPayload>
{
    public virtual async Task Execute(PurgeNotificationContentPayload payload, IJobExecutionContext context, CancellationToken cancellationToken = default)
    {
        var batchSize = payload?.BatchSize > 0 ? payload.BatchSize : 1000;
        var deleted = await contentService.PurgeExpiredAsync(batchSize, cancellationToken);

        if (deleted > 0)
        {
            logger.LogInformation("Deleted expired content of {Count} notification messages.", deleted);
        }
    }
}
