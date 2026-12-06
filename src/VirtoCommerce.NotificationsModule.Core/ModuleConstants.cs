using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using VirtoCommerce.Platform.Core.Settings;

namespace VirtoCommerce.NotificationsModule.Core
{
    [ExcludeFromCodeCoverage]
    public static class ModuleConstants
    {
        public static int DefaultLiquidRendererLoopLimit { get; } = 2000;

        public static class Security
        {
            public static class Permissions
            {
                public const string Read = "notifications:read";
                public const string Create = "notifications:create";
                public const string Access = "notifications:access";
                public const string Update = "notifications:update";
                public const string Delete = "notifications:delete";
                public const string Export = "notifications:export";
                public const string Import = "notifications:import";
                public const string ReadTemplates = "notifications:templates:read";
                public const string CreateTemplate = "notifications:template:create";

                public static string[] AllPermissions = new[] { Read, Create, Access, Update, Delete, Export, Import, ReadTemplates, CreateTemplate };
            }
        }

        public static class MessageContent
        {
            /// <summary>
            /// Prefix of every value that replaces rendered content in the notification journal.
            /// </summary>
            public const string RedactedMarker = "[REDACTED]";

            /// <summary>
            /// Prefix of the reference written into <c>Body</c> / <c>Message</c> while the content is kept for delivery.
            /// </summary>
            public const string ReferencePrefix = RedactedMarker + " content-ref:";

            /// <summary>
            /// Data Protection purpose string that isolates notification content from other protected payloads.
            /// </summary>
            public const string ProtectorPurpose = "VirtoCommerce.Notifications.MessageContent.v1";

            /// <summary>
            /// Maximum length of <c>LastSendError</c>; longer exception texts are truncated.
            /// </summary>
            public const int MaxSendErrorLength = 2000;

            public static string CreateReference(string messageId) => ReferencePrefix + messageId;
        }

        public static class Settings
        {
            public static class General
            {
                public static IEnumerable<SettingDescriptor> AllSettings
                {
                    get
                    {
                        yield break;
                    }
                }
            }

            public static class Content
            {
                public const int DefaultRetentionMinutes = 1440;
                public const int DefaultSensitiveRetentionMinutes = 60;

                public static SettingDescriptor Retention { get; } = new()
                {
                    Name = "Notifications.Content.Retention",
                    GroupName = "Notifications|Content",
                    ValueType = SettingValueType.PositiveInteger,
                    DefaultValue = DefaultRetentionMinutes,
                };

                public static SettingDescriptor SensitiveRetention { get; } = new()
                {
                    Name = "Notifications.Content.SensitiveRetention",
                    GroupName = "Notifications|Content",
                    ValueType = SettingValueType.PositiveInteger,
                    DefaultValue = DefaultSensitiveRetentionMinutes,
                };

                public static SettingDescriptor SensitiveTypes { get; } = new()
                {
                    Name = "Notifications.Content.SensitiveTypes",
                    GroupName = "Notifications|Content",
                    ValueType = SettingValueType.ShortText,
                    IsDictionary = true,
                    // Additional list only. Types marked [SensitiveNotification] (the reset, two-factor, phone-change,
                    // confirmation and invitation types of this module, and every type derived from them, such as the
                    // Customer module's invitations) are sensitive without being listed. These defaults cover types from
                    // modules that don't use the attribute yet; administrators add their own here.
                    AllowedValues =
                    [
                        "MfaSignInEmailNotification",
                        "SellerForgotPasswordEmailNotification",
                        "SellerInvitationEmailNotification",
                        "SellerUserInvitationEmailNotification",
                    ],
                };

                public static SettingDescriptor PurgeEnabled { get; } = new()
                {
                    Name = "Notifications.Content.PurgeEnabled",
                    GroupName = "Notifications|Content",
                    ValueType = SettingValueType.Boolean,
                    DefaultValue = true,
                };

                public static SettingDescriptor PurgeCron { get; } = new()
                {
                    Name = "Notifications.Content.PurgeCron",
                    GroupName = "Notifications|Content",
                    ValueType = SettingValueType.Cron,
                    DefaultValue = "0 * * * *",
                };

                /// <summary>
                /// Set by the redaction job once no journal entry written before content isolation holds content any more.
                /// </summary>
                public static SettingDescriptor JournalRedacted { get; } = new()
                {
                    Name = "Notifications.Content.JournalRedacted",
                    GroupName = "Notifications|Content",
                    ValueType = SettingValueType.Boolean,
                    DefaultValue = false,
                    IsHidden = true,
                };

                /// <summary>
                /// Position (creation date and id) up to which the redaction job has processed e-mail journal entries.
                /// </summary>
                public static SettingDescriptor JournalRedactionEmailCursor { get; } = new()
                {
                    Name = "Notifications.Content.JournalRedactionEmailCursor",
                    GroupName = "Notifications|Content",
                    ValueType = SettingValueType.ShortText,
                    DefaultValue = string.Empty,
                    IsHidden = true,
                };

                /// <summary>
                /// Position (creation date and id) up to which the redaction job has processed SMS journal entries.
                /// </summary>
                public static SettingDescriptor JournalRedactionSmsCursor { get; } = new()
                {
                    Name = "Notifications.Content.JournalRedactionSmsCursor",
                    GroupName = "Notifications|Content",
                    ValueType = SettingValueType.ShortText,
                    DefaultValue = string.Empty,
                    IsHidden = true,
                };

                public static IEnumerable<SettingDescriptor> ContentSettings
                {
                    get
                    {
                        yield return Retention;
                        yield return SensitiveRetention;
                        yield return SensitiveTypes;
                        yield return PurgeEnabled;
                        yield return PurgeCron;
                        yield return JournalRedacted;
                        yield return JournalRedactionEmailCursor;
                        yield return JournalRedactionSmsCursor;
                    }
                }
            }

            public static class Journal
            {
                /// <summary>
                /// About 13 months: enough for yearly disputes and audits.
                /// </summary>
                public const int DefaultRetentionDays = 396;

                public static SettingDescriptor RetentionEnabled { get; } = new()
                {
                    Name = "Notifications.Journal.RetentionEnabled",
                    GroupName = "Notifications|Journal",
                    ValueType = SettingValueType.Boolean,
                    DefaultValue = true,
                };

                /// <summary>
                /// Days a journal entry is kept. The default, 396 days, is about 13 months: enough for yearly disputes and audits.
                /// </summary>
                public static SettingDescriptor Retention { get; } = new()
                {
                    Name = "Notifications.Journal.Retention",
                    GroupName = "Notifications|Journal",
                    ValueType = SettingValueType.PositiveInteger,
                    DefaultValue = DefaultRetentionDays,
                };

                public static SettingDescriptor PurgeCron { get; } = new()
                {
                    Name = "Notifications.Journal.PurgeCron",
                    GroupName = "Notifications|Journal",
                    ValueType = SettingValueType.Cron,
                    DefaultValue = "0 3 * * *",
                };

                public static IEnumerable<SettingDescriptor> JournalSettings
                {
                    get
                    {
                        yield return RetentionEnabled;
                        yield return Retention;
                        yield return PurgeCron;
                    }
                }
            }

            public static IEnumerable<SettingDescriptor> AllSettings
            {
                get
                {
                    return General.AllSettings.Concat(Content.ContentSettings).Concat(Journal.JournalSettings);
                }
            }
        }

    }
}
