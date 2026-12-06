using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using VirtoCommerce.NotificationsModule.Data.Repositories;
using VirtoCommerce.Platform.Core.Jobs;
using VirtoCommerce.Platform.Core.Settings;
using ContentSettings = VirtoCommerce.NotificationsModule.Core.ModuleConstants.Settings.Content;

namespace VirtoCommerce.NotificationsModule.Data.BackgroundJobs;

public class RedactJournalContentPayload
{
    public int BatchSize { get; set; } = 1000;

    /// <summary>
    /// Batches per run and message kind; the next run goes on where this one stopped.
    /// </summary>
    public int MaxBatches { get; set; } = 500;
}

/// <summary>
/// Recurring job that redacts the rendered content of journal entries sent or failed before content isolation, in small batches
/// outside the application startup. It keeps its position in hidden settings, so every run goes on where the previous one
/// stopped, and once nothing is left it records that and does nothing afterwards.
/// </summary>
public class RedactJournalContentJob(
    Func<INotificationMessageContentRepository> repositoryFactory,
    ISettingsManager settingsManager,
    ILogger<RedactJournalContentJob> logger)
    : IBackgroundJobHandler<RedactJournalContentPayload>
{
    private const char PositionSeparator = '|';

    public virtual async Task Execute(RedactJournalContentPayload payload, IJobExecutionContext context, CancellationToken cancellationToken = default)
    {
        if (await settingsManager.GetValueAsync<bool>(ContentSettings.JournalRedacted))
        {
            return;
        }

        var batchSize = payload?.BatchSize > 0 ? payload.BatchSize : 1000;
        var maxBatches = payload?.MaxBatches > 0 ? payload.MaxBatches : 500;

        using var repository = repositoryFactory();

        var (emails, emailsDone) = await RedactAsync(repository.RedactEmailJournalContentAsync, ContentSettings.JournalRedactionEmailCursor, batchSize, maxBatches, cancellationToken);
        var (sms, smsDone) = await RedactAsync(repository.RedactSmsJournalContentAsync, ContentSettings.JournalRedactionSmsCursor, batchSize, maxBatches, cancellationToken);

        if (emails + sms > 0)
        {
            logger.LogInformation("Redacted the content of {Count} notification journal entries created before content isolation.", emails + sms);
        }

        if (emailsDone && smsDone)
        {
            await settingsManager.SetValueAsync(ContentSettings.JournalRedacted.Name, true);
        }
    }

    protected virtual async Task<(int Count, bool Done)> RedactAsync(
        Func<JournalRedactionPosition, int, CancellationToken, Task<JournalRedactionBatch>> redactBatchAsync,
        SettingDescriptor cursorSetting,
        int batchSize,
        int maxBatches,
        CancellationToken cancellationToken)
    {
        var total = 0;
        var done = false;
        var start = await GetPositionAsync(cursorSetting);
        var position = start;

        for (var i = 0; i < maxBatches && !cancellationToken.IsCancellationRequested; i++)
        {
            var batch = await redactBatchAsync(position, batchSize, cancellationToken);
            if (batch.Scanned == 0)
            {
                done = true;
                break;
            }

            total += batch.Redacted;
            position = batch.Last;
        }

        if (position != null && position != start)
        {
            await settingsManager.SetValueAsync(cursorSetting.Name, FormatPosition(position));
        }

        return (total, done);
    }

    private async Task<JournalRedactionPosition> GetPositionAsync(SettingDescriptor cursorSetting)
    {
        var value = await settingsManager.GetValueAsync<string>(cursorSetting);
        var separator = value?.IndexOf(PositionSeparator) ?? -1;

        if (separator > 0 &&
            DateTime.TryParse(value[..separator], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var createdDate))
        {
            return new JournalRedactionPosition(createdDate, value[(separator + 1)..]);
        }

        return null;
    }

    private static string FormatPosition(JournalRedactionPosition position)
    {
        return position.CreatedDate.ToString("O", CultureInfo.InvariantCulture) + PositionSeparator + position.Id;
    }
}
