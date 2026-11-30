using System.Collections.Generic;
using System.Linq;
using Moq;
using VirtoCommerce.NotificationsModule.Core;
using VirtoCommerce.Platform.Core.Settings;

namespace VirtoCommerce.NotificationsModule.Tests.Common;

public static class TestSettings
{
    /// <summary>
    /// Settings manager that returns the module's registered settings with their defaults, plus the given overrides.
    /// </summary>
    public static Mock<ISettingsManager> CreateSettingsManager(IDictionary<string, object> overrides = null)
    {
        var descriptors = ModuleConstants.Settings.AllSettings.ToDictionary(x => x.Name);
        var settingsManager = new Mock<ISettingsManager>();

        settingsManager
            .Setup(x => x.GetObjectSettingAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync((string name, string _, string _) =>
            {
                var entry = new ObjectSettingEntry(descriptors[name]);
                if (overrides != null && overrides.TryGetValue(name, out var value))
                {
                    // Dictionary settings keep their editable values in AllowedValues.
                    if (entry.IsDictionary && value is object[] values)
                    {
                        entry.AllowedValues = values;
                    }
                    else
                    {
                        entry.Value = value;
                    }
                }

                return entry;
            });

        return settingsManager;
    }
}
