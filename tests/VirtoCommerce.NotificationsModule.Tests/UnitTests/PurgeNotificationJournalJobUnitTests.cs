using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using VirtoCommerce.NotificationsModule.Core;
using VirtoCommerce.NotificationsModule.Data.BackgroundJobs;
using VirtoCommerce.NotificationsModule.Tests.Common;
using Xunit;

namespace VirtoCommerce.NotificationsModule.Tests.UnitTests;

public class PurgeNotificationJournalJobUnitTests
{
    private readonly InMemoryNotificationMessageContentRepository _repository = new();

    public PurgeNotificationJournalJobUnitTests()
    {
        _repository.JournalEntries["older-than-13-months"] = DateTime.UtcNow.AddDays(-400);
        _repository.JournalEntries["one-year-old"] = DateTime.UtcNow.AddDays(-365);
        _repository.JournalEntries["today"] = DateTime.UtcNow;
    }

    [Fact]
    public async Task Execute_ByDefault_DeletesEntriesOlderThan13Months()
    {
        await CreateJob().Execute(new PurgeNotificationJournalPayload(), context: null, TestContext.Current.CancellationToken);

        Assert.Equal(["one-year-old", "today"], _repository.JournalEntries.Keys);
    }

    [Fact]
    public async Task Execute_UsesConfiguredRetention()
    {
        await CreateJob(new Dictionary<string, object> { [ModuleConstants.Settings.Journal.Retention.Name] = 30 })
            .Execute(new PurgeNotificationJournalPayload(), context: null, TestContext.Current.CancellationToken);

        Assert.Equal(["today"], _repository.JournalEntries.Keys);
    }

    [Fact]
    public async Task Execute_RetentionDisabled_KeepsEverything()
    {
        await CreateJob(new Dictionary<string, object> { [ModuleConstants.Settings.Journal.RetentionEnabled.Name] = false })
            .Execute(new PurgeNotificationJournalPayload(), context: null, TestContext.Current.CancellationToken);

        Assert.Equal(3, _repository.JournalEntries.Count);
    }

    [Fact]
    public void Defaults_RetentionIsOn_AndAbout13Months()
    {
        Assert.Equal(true, ModuleConstants.Settings.Journal.RetentionEnabled.DefaultValue);
        Assert.Equal(396, ModuleConstants.Settings.Journal.Retention.DefaultValue);
    }

    private PurgeNotificationJournalJob CreateJob(IDictionary<string, object> settingsOverrides = null)
    {
        return new PurgeNotificationJournalJob(
            () => _repository,
            TestSettings.CreateSettingsManager(settingsOverrides).Object,
            NullLogger<PurgeNotificationJournalJob>.Instance);
    }
}
