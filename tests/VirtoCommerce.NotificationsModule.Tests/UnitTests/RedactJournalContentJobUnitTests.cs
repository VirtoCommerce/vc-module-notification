using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VirtoCommerce.NotificationsModule.Data.BackgroundJobs;
using VirtoCommerce.NotificationsModule.Data.Repositories;
using VirtoCommerce.Platform.Core.Settings;
using Xunit;
using ContentSettings = VirtoCommerce.NotificationsModule.Core.ModuleConstants.Settings.Content;

namespace VirtoCommerce.NotificationsModule.Tests.UnitTests;

public class RedactJournalContentJobUnitTests
{
    private static readonly JournalRedactionPosition _position = new(new DateTime(2026, 2, 3, 4, 5, 6, DateTimeKind.Utc), "message-42");

    private readonly Mock<INotificationMessageContentRepository> _repositoryMock = new();
    private readonly Mock<ISettingsManager> _settingsManagerMock = new();
    private readonly Dictionary<string, object> _settings = new()
    {
        [ContentSettings.JournalRedacted.Name] = false,
        [ContentSettings.JournalRedactionEmailCursor.Name] = string.Empty,
        [ContentSettings.JournalRedactionSmsCursor.Name] = string.Empty,
    };

    public RedactJournalContentJobUnitTests()
    {
        _settingsManagerMock
            .Setup(x => x.GetObjectSettingAsync(It.IsAny<string>(), null, null))
            .ReturnsAsync((string name, string _, string _) => new ObjectSettingEntry { Name = name, Value = _settings[name] });
        _settingsManagerMock
            .Setup(x => x.SaveObjectSettingsAsync(It.IsAny<IEnumerable<ObjectSettingEntry>>()))
            .Callback((IEnumerable<ObjectSettingEntry> entries) =>
            {
                foreach (var entry in entries)
                {
                    _settings[entry.Name] = entry.Value;
                }
            })
            .Returns(Task.CompletedTask);
        _repositoryMock
            .Setup(x => x.RedactSmsJournalContentAsync(It.IsAny<JournalRedactionPosition>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((JournalRedactionPosition after, int _, CancellationToken _) => new JournalRedactionBatch(0, 0, after));
    }

    [Fact]
    public async Task Execute_AlreadyRedacted_DoesNothing()
    {
        _settings[ContentSettings.JournalRedacted.Name] = true;

        await CreateJob().Execute(new RedactJournalContentPayload(), null, CancellationToken.None);

        _repositoryMock.Verify(x => x.RedactEmailJournalContentAsync(It.IsAny<JournalRedactionPosition>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Execute_WalksUntilNothingLeft_ThenRecordsCompletion()
    {
        _repositoryMock
            .SetupSequence(x => x.RedactEmailJournalContentAsync(It.IsAny<JournalRedactionPosition>(), 10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new JournalRedactionBatch(10, 7, _position))
            .ReturnsAsync(new JournalRedactionBatch(0, 0, _position));

        await CreateJob().Execute(new RedactJournalContentPayload { BatchSize = 10 }, null, CancellationToken.None);

        _repositoryMock.Verify(x => x.RedactEmailJournalContentAsync(null, 10, It.IsAny<CancellationToken>()), Times.Once);
        _repositoryMock.Verify(x => x.RedactEmailJournalContentAsync(_position, 10, It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(true, _settings[ContentSettings.JournalRedacted.Name]);
    }

    [Fact]
    public async Task Execute_MoreThanMaxBatches_StopsAndNextRunGoesOnFromSavedPosition()
    {
        _repositoryMock
            .Setup(x => x.RedactEmailJournalContentAsync(It.IsAny<JournalRedactionPosition>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new JournalRedactionBatch(10, 10, _position));

        await CreateJob().Execute(new RedactJournalContentPayload { BatchSize = 10, MaxBatches = 3 }, null, CancellationToken.None);

        _repositoryMock.Verify(x => x.RedactEmailJournalContentAsync(It.IsAny<JournalRedactionPosition>(), 10, It.IsAny<CancellationToken>()), Times.Exactly(3));
        Assert.Equal(false, _settings[ContentSettings.JournalRedacted.Name]);

        _repositoryMock.Invocations.Clear();
        await CreateJob().Execute(new RedactJournalContentPayload { BatchSize = 10, MaxBatches = 1 }, null, CancellationToken.None);

        _repositoryMock.Verify(x => x.RedactEmailJournalContentAsync(_position, 10, It.IsAny<CancellationToken>()), Times.Once);
        _repositoryMock.Verify(x => x.RedactEmailJournalContentAsync(null, It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private RedactJournalContentJob CreateJob()
    {
        return new RedactJournalContentJob(() => _repositoryMock.Object, _settingsManagerMock.Object, NullLogger<RedactJournalContentJob>.Instance);
    }
}
