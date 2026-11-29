using System;
using VirtoCommerce.Platform.Core.Common;

namespace VirtoCommerce.NotificationsModule.Core.Model.Search;

public class NotificationMessageSearchCriteria : SearchCriteriaBase
{
    public string NotificationType { get; set; }
    public string Status { get; set; }
    [Obsolete("Ignored: message content is not stored in the journal, so it can't be searched. Will be removed in 4.0.", DiagnosticId = "VCNOTIF002")]
    public bool SearchInBody { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
}
