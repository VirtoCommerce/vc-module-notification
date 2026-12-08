using System.Collections.Generic;

namespace VirtoCommerce.NotificationsModule.MicrosoftGraph;

public class MicrosoftGraphSenderOptions
{
    public string ApplicationId { get; set; }

    public string TenantId { get; set; }

    public string SecretValue { get; set; }

    /// <summary>
    /// Mailboxes, besides <c>Notifications:DefaultSender</c>, that a notification may send from.
    /// A message from any other address is sent from the default sender mailbox.
    /// </summary>
    public IList<string> AllowedSenders { get; set; } = [];
}
