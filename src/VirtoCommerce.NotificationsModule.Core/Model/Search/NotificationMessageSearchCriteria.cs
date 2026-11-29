using System;
using VirtoCommerce.Platform.Core.Common;

namespace VirtoCommerce.NotificationsModule.Core.Model.Search
{
    public class NotificationMessageSearchCriteria : SearchCriteriaBase
    {
        public string NotificationType { get; set; }
        public string Status { get; set; }
        [Obsolete("Ignored: message content is not stored in the journal, so it can't be searched.", DiagnosticId = "VC0016", UrlFormat = "https://docs.virtocommerce.org/products/products-virto3-versions")]
        public bool SearchInBody { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
    }
}
