# Notification Module

[![CI status](https://github.com/VirtoCommerce/vc-module-notification/workflows/Module%20CI/badge.svg?branch=dev)](https://github.com/VirtoCommerce/vc-module-notification/actions?query=workflow%3A"Module+CI") [![Quality gate](https://sonarcloud.io/api/project_badges/measure?project=VirtoCommerce_vc-module-notification&metric=alert_status&branch=dev)](https://sonarcloud.io/dashboard?id=VirtoCommerce_vc-module-notification) [![Reliability rating](https://sonarcloud.io/api/project_badges/measure?project=VirtoCommerce_vc-module-notification&metric=reliability_rating&branch=dev)](https://sonarcloud.io/dashboard?id=VirtoCommerce_vc-module-notification) [![Security rating](https://sonarcloud.io/api/project_badges/measure?project=VirtoCommerce_vc-module-notification&metric=security_rating&branch=dev)](https://sonarcloud.io/dashboard?id=VirtoCommerce_vc-module-notification) [![Sqale rating](https://sonarcloud.io/api/project_badges/measure?project=VirtoCommerce_vc-module-notification&metric=sqale_rating&branch=dev)](https://sonarcloud.io/dashboard?id=VirtoCommerce_vc-module-notification)

The Notification module provides a comprehensive infrastructure for managing and delivering notifications within the Virto Commerce platform. It encompasses the following key components:

* **Notification list**: This feature allows administrators and users to view and manage a list of notifications. The notification list provides an overview of all active and past notifications, allowing for easy tracking and monitoring.
* **Notification templates and layouts**: The module includes a flexible system for creating and managing notification templates and layouts. It leverages the power of Scriban (with Liquid support enabled) to enable dynamic content generation, making it easy to customize and personalize notifications.
* **Notification activity feed**: The activity feed feature provides a centralized hub where users can access and review all notification-related activities. It offers a comprehensive view of the notification history, including delivery status and recipient interactions.

![Notifications module](docs/media/screen-notifications-module.png)

The Notification module empowers businesses to effectively manage and deliver notifications, enabling personalized and timely communication with customers and stakeholders. With its versatile features and robust infrastructure, it ensures a seamless and engaging user experience.

## Key features

### Core Features
* **Email templates with Scriban/Liquid**: The module supports email templates using the powerful Scriban templating language, with Liquid support enabled. This allows for dynamic content generation and customization of email notifications, ensuring personalized and engaging communication with recipients.
* **Extendable model**: The notifications module offers an extendable model, allowing developers to add custom fields and attributes to notifications as per their specific business requirements. This flexibility enables seamless integration with existing systems and workflows.
* **Notification layouts**: Create reusable layout templates with common elements (header, footer, etc.) to maintain consistent branding across all notification templates.
* **Multi-language support**: Templates can be created for multiple languages to support international customers.
* **Template preview and testing**: Preview rendered templates with sample data and send test emails before going live.
* **CC and BCC support**: Send copies and blind copies of notifications to additional recipients.
* **Email attachments**: Support for adding file attachments to email notifications (API only). 

> **Important Note:** While the module supports email attachments through the API, we strongly recommend **not using attachments** for the following reasons:
> - **Size limitations**: Most SMTP servers impose strict email size limits (typically 10-25 MB), which can cause delivery failures
> - **Security concerns**: Email attachments are frequently blocked by corporate firewalls and email security filters
> - **Deliverability issues**: Emails with attachments have higher spam scores and lower delivery rates
> - **Better alternative**: Instead of attachments, include secure download links to files in your email body. This approach offers better security, no size restrictions, and improved deliverability

### Email Delivery Options
* **SMTP support**: Send emails via any SMTP server with SSL/TLS support and custom headers.
* **SendGrid support**: Integrate with SendGrid for reliable cloud-based email delivery.
* **Microsoft Graph support**: Send emails through Microsoft 365 using Microsoft Graph API.

### SMS Delivery Options
* **Twilio support**: Send SMS notifications via Twilio gateway.

### Advanced Features
* **Async delivery with retry policy**: Delivery runs through the Background Jobs module (Hangfire or RabbitMQ engine) with a Polly retry policy. Job payloads carry the message id only.
* **Notification activity logs**: The journal records every message: type, recipient, delivery status, send attempts, and a short error message. It keeps the fact that a message was sent, not its content.
* **Message content isolation**: Rendered content (reset links, sign-in codes, invitations, order emails) is kept out of the journal, encrypted with a time-limited key, and only until it is delivered. See [Message content isolation](#message-content-isolation).
* **File system template loader**: Load notification templates from the file system for easier version control and deployment.
* **Export/Import support**: Export and import notification configurations for backup and migration purposes.

### Database Support
* **SQL Server**: Primary database provider (default)
* **PostgreSQL**: Full support for PostgreSQL 18 or later (case-insensitive search uses a nondeterministic collation, which needs PostgreSQL 18)
* **MySQL**: Full support for MySQL databases

## Setup and Configuration

This section provides step-by-step guidance for configuring email and SMS notification delivery in your Virto Commerce application.

### Prerequisites

1. Virto Commerce Platform
2. Notification module installed
3. Background Jobs module installed (it runs delivery and cleanup jobs)
4. **Several platform instances: Redis is required.** All instances must share one Data Protection key ring, which the platform keeps in Redis when `ConnectionStrings:RedisConnectionString` is set. Without it, a message rendered on one instance can't be delivered by another.
5. Access to `appsettings.json` or environment configuration

### Email Configuration

The Notification module supports three email delivery gateways: SMTP, SendGrid, and Microsoft Graph. Choose the one that best fits your requirements.

#### Option 1: SMTP Configuration

SMTP is suitable for using your own email server or third-party SMTP services like Gmail, Outlook, or custom mail servers.

Add the following configuration to your `appsettings.json`:

```json
{
  "Notifications": {
    "Gateway": "Smtp",
    "DefaultSender": "noreply@yourdomain.com",
    "DefaultReplyTo": "support@yourdomain.com",
    "Smtp": {
      "SmtpServer": "smtp.yourdomain.com",
      "Port": 587,
      "Login": "your-smtp-username",
      "Password": "your-smtp-password",
      "ForceSslTls": false,
      "AllowInsecureConnection": false,
      "CustomHeaders": {
        "X-Custom-Header": "value"
      }
    }
  }
}
```

**SMTP Configuration Parameters:**

| Parameter | Required | Description |
|-----------|----------|-------------|
| `SmtpServer` | Yes | SMTP server hostname (e.g., smtp.gmail.com) |
| `Port` | Yes | SMTP server port (common: 25, 587, 465) |
| `Login` | Yes | SMTP authentication username |
| `Password` | Yes | SMTP authentication password |
| `ForceSslTls` | No | Force SSL/TLS connection (false by default). Enable if server doesn't support STARTTLS |
| `AllowInsecureConnection` | No | Allow an unencrypted connection when the server doesn't offer STARTTLS (false by default). Without it the connection must be encrypted (implicit TLS or STARTTLS), so credentials and messages are never sent in clear text. Enable only for a local development server, such as smtp4dev or MailHog |
| `CustomHeaders` | No | Dictionary of custom email headers |

**Example configurations for popular email providers:**

**Gmail:**
```json
{
  "Notifications": {
    "Gateway": "Smtp",
    "DefaultSender": "your-email@gmail.com",
    "Smtp": {
      "SmtpServer": "smtp.gmail.com",
      "Port": 587,
      "Login": "your-email@gmail.com",
      "Password": "your-app-specific-password"
    }
  }
}
```

> **Note:** For Gmail, you must use an [App Password](https://support.google.com/accounts/answer/185833) instead of your regular password. Enable 2-step verification first.

**Microsoft 365/Outlook:**
```json
{
  "Notifications": {
    "Gateway": "Smtp",
    "DefaultSender": "your-email@outlook.com",
    "Smtp": {
      "SmtpServer": "smtp-mail.outlook.com",
      "Port": 587,
      "Login": "your-email@outlook.com",
      "Password": "your-password"
    }
  }
}
```

**AWS SES:**
```json
{
  "Notifications": {
    "Gateway": "Smtp",
    "DefaultSender": "noreply@yourdomain.com",
    "Smtp": {
      "SmtpServer": "email-smtp.us-east-1.amazonaws.com",
      "Port": 587,
      "Login": "your-smtp-username",
      "Password": "your-smtp-password"
    }
  }
}
```

#### Option 2: SendGrid Configuration

SendGrid is a cloud-based email delivery platform that offers high deliverability and scalability.

1. **Get your SendGrid API Key:**
   - Sign up at [SendGrid](https://sendgrid.com/)
   - Navigate to Settings → API Keys
   - Create a new API key with "Mail Send" permissions
   - Copy the generated API key

2. **Add the configuration to your `appsettings.json`:**

```json
{
  "Notifications": {
    "Gateway": "SendGrid",
    "DefaultSender": "noreply@yourdomain.com",
    "DefaultReplyTo": "support@yourdomain.com",
    "SendGrid": {
      "ApiKey": "SG.your-api-key-here"
    }
  }
}
```

**SendGrid Configuration Parameters:**

| Parameter | Required | Description |
|-----------|----------|-------------|
| `ApiKey` | Yes | SendGrid API key with Mail Send permissions |

> **Important:** Never commit API keys to source control. Use environment variables or secure configuration providers in production.

#### Option 3: Microsoft Graph Configuration

Microsoft Graph allows sending emails through Microsoft 365 accounts using Azure AD application authentication.

1. **Register an Azure AD Application:**
   - Go to [Azure Portal](https://portal.azure.com/)
   - Navigate to Azure Active Directory → App registrations
   - Click "New registration"
   - Provide a name and register the application
   - Note the **Application (client) ID** and **Directory (tenant) ID**

2. **Create a Client Secret:**
   - In your app registration, go to Certificates & secrets
   - Create a new client secret
   - Copy the secret value immediately (it won't be shown again)

3. **Grant API Permissions:**
   - In your app registration, go to API permissions
   - Add permission → Microsoft Graph → Application permissions
   - Add: `Mail.Send`
   - Click "Grant admin consent"

4. **Add the configuration to your `appsettings.json`:**

```json
{
  "Notifications": {
    "Gateway": "MicrosoftGraph",
    "DefaultSender": "noreply@yourdomain.com",
    "MicrosoftGraph": {
      "ApplicationId": "your-application-id",
      "TenantId": "your-tenant-id",
      "SecretValue": "your-client-secret",
      "AllowedSenders": [ "sales@yourdomain.com" ]
    }
  }
}
```

**Microsoft Graph Configuration Parameters:**

| Parameter | Required | Description |
|-----------|----------|-------------|
| `ApplicationId` | Yes | Azure AD application (client) ID |
| `TenantId` | Yes | Azure AD directory (tenant) ID |
| `SecretValue` | Yes | Client secret value |
| `AllowedSenders` | No | Mailboxes, besides `DefaultSender`, that notifications may send from. The application sends as the mailbox in the message's `From`; any other address is replaced with `DefaultSender` |

Also restrict the application's `Mail.Send` permission to the sender mailboxes with an Exchange Online [application access policy](https://learn.microsoft.com/en-us/graph/auth-limit-mailbox-access) (or RBAC for Applications), so the app registration itself can't send as other mailboxes in the tenant.

### SMS Configuration

The Notification module supports SMS delivery via Twilio.

#### Twilio SMS Configuration

1. **Get your Twilio credentials:**
   - Sign up at [Twilio](https://www.twilio.com/)
   - Get a phone number capable of sending SMS
   - From your Twilio Console, copy your Account SID and Auth Token

2. **Add the configuration to your `appsettings.json`:**

```json
{
  "Notifications": {
    "SmsGateway": "Twilio",
    "SmsDefaultSender": "+1234567890",
    "Twilio": {
      "AccountId": "your-account-sid",
      "AccountPassword": "your-auth-token"
    }
  }
}
```

**Twilio Configuration Parameters:**

| Parameter | Required | Description |
|-----------|----------|-------------|
| `AccountId` | Yes | Twilio Account SID |
| `AccountPassword` | Yes | Twilio Auth Token |
| `SmsDefaultSender` | Yes | Default sender phone number in E.164 format |

### Advanced Configuration

#### Template Loading from File System

Load notification templates from the file system for easier version control:

```json
{
  "Notifications": {
    "Templates": {
      "DiscoveryPath": "App_Data/NotificationTemplates",
      "FallbackDiscoveryPath": "App_Data/NotificationTemplatesDefault"
    }
  }
}
```

Templates should follow this naming convention:
- Subject: `NotificationName_subject.lang.txt`
- Body: `NotificationName_body.lang.html`
- Sample: `NotificationName_sample.lang.json`

Example: `OrderConfirmation_body.en-US.html`

#### Liquid Renderer Options

Configure the Liquid template renderer:

```json
{
  "Notifications": {
    "LiquidRenderOptions": {
      "LoopLimit": 1000,
      "TemplateLanguage": "Liquid",
      "RenderTimeout": "00:00:30",
      "MaxOutputLength": 10485760
    }
  }
}
```

| Parameter | Default | Description |
|-----------|---------|-------------|
| `LoopLimit` | 2000 | Maximum number of iterations of a loop |
| `TemplateLanguage` | `Liquid` | Language of templates and layouts |
| `RenderTimeout` | `00:00:30` | Maximum time to render one template; `00:00:00` turns the limit off |
| `MaxOutputLength` | 10485760 | Maximum length of a rendered template in characters; 0 turns the limit off |

The `translate` filter looks up a key such as `'order.subject'` (dotted, with optional `$.` prefix, `['name']` or `[0]`) in the translations of the language. A key with JSONPath filters, wildcards or a deep scan (`?`, `(`, `)`, `=`, `~`, `*`, `@`, `|`, `&`, `!`, `<`, `>`, `..`) is not evaluated and is rendered as written.

#### Attachment Options

```json
{
  "Notifications": {
    "Attachments": {
      "MaxSize": 20971520,
      "AllowedLocalPaths": [ "App_Data/Attachments" ],
      "AllowedInternalHosts": [ "files.internal" ]
    }
  }
}
```

| Option | Default | Description |
|--------|---------|-------------|
| `MaxSize` | `20971520` | Maximum size of one e-mail attachment in bytes (20 MB); 0 turns the limit off. A message with a larger attachment fails to send. |
| `AllowedLocalPaths` | empty | Folders that local file attachments may be read from; a relative folder is relative to the platform's current directory. Empty: local files are not attached. Network (UNC) paths are never read. |
| `AllowedInternalHosts` | empty | Internal hosts (host names or IP addresses, IPv6 with or without brackets) that attachments may be downloaded from. Any other host must resolve to a public address. Downloads do not go through a system proxy. |

Where an attachment is read from:

* an address in the platform's asset storage (the configured blob storage) is read from the storage, not downloaded;
* any other `http` or `https` address is downloaded, from a public host or an allowed internal host;
* anything else is a local file, read only from an allowed folder.

A message that has an attachment that is not allowed fails to send. This also applies to messages resent from the notification feed. `IEmailAttachmentService.GetStreamAsync` returns a forward-only stream.

Attachments are added by server-side code only. The `api/notifications/send`, `api/notifications/schedule` and `api/notifications/{type}/templates/{language}/sharepreview` endpoints ignore attachments in the request.

#### Message Content Isolation

Rendered notifications often carry secrets: password-reset and email-verification links, sign-in and OTP codes, invitation links. The module keeps that content out of the notification journal.

**How it works**

1. When a notification is rendered, its content goes to the `NotificationMessageContent` table, encrypted with ASP.NET Core Data Protection (`ITimeLimitedDataProtector`, purpose `VirtoCommerce.Notifications.MessageContent.v1`). The payload can't be decrypted after its expiry. Encryption is always on and can't be turned off.
2. Before the message is saved, its `Body` (email) or `Message` (SMS) is replaced with a marker: `[REDACTED] content-ref:{messageId}`. The journal API, the admin journal, search, change events, webhooks, the event bus and the audit log only ever see this marker.
3. The delivery job decrypts the content in memory, passes it to the sender, and deletes the content row after a successful send.
4. After a failed send, the content is kept until it expires so it can be retried or resent. A recurring job deletes expired content.
5. Journal entries keep the record that a message was sent (type, recipient, status, dates, error) for the journal retention period, about 13 months by default.

**Content settings** (*Settings > Notifications > Content*)

| Setting | Default | Description |
|---|---|---|
| `Notifications.Content.Retention` | 1440 min | How long content is kept after a failed send, for retries and resend |
| `Notifications.Content.SensitiveRetention` | 60 min | Retention for secret-bearing types; keep it no longer than the tokens are valid |
| `Notifications.Content.SensitiveTypes` | 4 types (MFA sign-in, seller password reset and invitations) | Additional list of secret-bearing types. Types marked `[SensitiveNotification]` — this module's reset, two-factor, phone-change, confirmation and invitation types and everything derived from them — don't need to be listed |
| `Notifications.Content.PurgeEnabled` | On | Runs the recurring job that deletes expired content |
| `Notifications.Content.PurgeCron` | `0 * * * *` | Schedule of that job (hourly) |

**Journal settings** (*Settings > Notifications > Journal*)

| Setting | Default | Description |
|---|---|---|
| `Notifications.Journal.RetentionEnabled` | On | Runs the recurring job that deletes old journal entries |
| `Notifications.Journal.Retention` | 396 days | How long journal entries are kept; about 13 months, enough for yearly disputes and audits |
| `Notifications.Journal.PurgeCron` | `0 3 * * *` | Schedule of that job (daily at 03:00 UTC) |

**Several platform instances: Redis is required**

The encryption keys are never passed between instances. Every instance reads one Data Protection key ring, which the platform persists to Redis (`VirtoCommerce-Keys`, application name `VirtoCommerce.Platform`) when Redis is configured. ASP.NET Identity password-reset tokens and auth cookies already depend on the same key ring. Without Redis, a message rendered on one instance can't be delivered by another and fails with "Content unavailable". Enable Redis persistence too: if Redis loses the keys, content that hasn't been delivered yet becomes unreadable.

**Extending: custom message kinds**

A module that adds its own channel opts into isolation by overriding two methods on its message class:

```csharp
public class PushNotificationMessage : NotificationMessage
{
    public override string Kind => nameof(PushNotification);

    public string Payload { get; set; }

    public override string GetRenderedContent() => Payload;

    public override void SetRenderedContent(string content) => Payload = content;
}
```

A kind that doesn't override them has no content to isolate and is stored as is. See `TwitterNotificationMessage` in the sample module.

**Extending: secret-bearing notification types**

Mark a notification type whose content carries a secret, so its content is kept only for the sensitive retention period. The attribute is inherited by derived and overriding types:

```csharp
[SensitiveNotification]
public class LoyaltyOtpEmailNotification : EmailNotification
{
    public LoyaltyOtpEmailNotification() : base(nameof(LoyaltyOtpEmailNotification)) { }

    public string Code { get; set; }
}
```

Administrators can also add any type to the `Notifications.Content.SensitiveTypes` setting. See `CustomerInvitationNotification` in the sample module.

**Upgrading**

After the update, all new messages follow these rules; there is no setting to go back to the previous behavior.

* Multi-instance installations must use Redis for the shared key ring before upgrading.
* Journal entries older than 396 days are deleted by the daily journal cleanup job. Turn off `Notifications.Journal.RetentionEnabled` or raise `Notifications.Journal.Retention` before upgrading if you need them longer.
* The journal returns the marker in `Body` and `Message`. Both properties are marked `[Obsolete]` (`VC0016`). Senders still receive the real content during delivery.
* `NotificationMessageSearchCriteria.SearchInBody` is ignored and marked `[Obsolete]` (`VC0016`).
* Resend works while the content is still kept. After that, `POST api/notifications/scheduleresend` returns `409 Conflict`: trigger the original action again, for example request a new password reset.
* Journal entries written before the upgrade keep their content until you run the redaction scripts once after the update: see [Redacting journal entries written before content isolation](docs/journal-redaction.md).
* `NotificationSender` takes an `INotificationMessageContentService` constructor argument. Classes derived from it need to pass it on.
* `SendResetPasswordNotificationJob` and `RequestPasswordResetHandler.TryToSendNotificationsAsync` are marked `[Obsolete]` (`VC0016`). They only drain reset-password jobs queued by earlier versions and will be removed in the next release.
* `LastSendError` holds the exception type and message, up to 2,000 characters, without the stack trace.

**Security hardening**

* Sending a test e-mail (`api/notifications/{type}/templates/{language}/sharepreview`) requires `notifications:update`, like the other send endpoints. The test e-mail goes from the default sender to the address entered in the dialog only: sender, reply-to, CC, BCC and attachments of the request are ignored.
* Creating a layout (`POST api/notification-layouts`) only adds a new layout: an `id` in the request is ignored, a name that already exists (including predefined layouts) returns `409 Conflict`, and making the new layout the default requires `notifications:update`.
* Rendered content is moved to the protected store also when a message is saved directly through `INotificationMessageService`.
* SMTP requires an encrypted connection unless `AllowInsecureConnection` is set; Microsoft Graph sends only from `DefaultSender` or `AllowedSenders`.
* Template previews in the back office are shown in sandboxed frames; layouts are edited in a source editor without an HTML preview, SMS templates in a plain text field.
* `POST api/notifications` returns at most 1,000 notifications per page.

#### Database Provider Configuration

Choose your database provider in `appsettings.json`:

```json
{
  "DatabaseProvider": "SqlServer",
  "ConnectionStrings": {
    "VirtoCommerce": "Data Source=(local);Initial Catalog=VirtoCommerce3;..."
  }
}
```

Supported values for `DatabaseProvider`:
- `SqlServer` (default)
- `PostgreSql`
- `MySql`

### Environment Variables Configuration

For production environments, use environment variables instead of hardcoding sensitive data:

**Linux/macOS:**
```bash
export Notifications__Gateway="SendGrid"
export Notifications__SendGrid__ApiKey="your-api-key"
export Notifications__DefaultSender="noreply@yourdomain.com"
```

**Windows PowerShell:**
```powershell
$env:Notifications__Gateway="SendGrid"
$env:Notifications__SendGrid__ApiKey="your-api-key"
$env:Notifications__DefaultSender="noreply@yourdomain.com"
```

**Docker:**
```yaml
environment:
  - Notifications__Gateway=SendGrid
  - Notifications__SendGrid__ApiKey=your-api-key
  - Notifications__DefaultSender=noreply@yourdomain.com
```

### Verifying Configuration

After configuration, verify your setup:

1. Start your Virto Commerce application
2. Navigate to the Notifications module in the admin panel
3. Create or select a notification template
4. Use the "Preview" button to render the template
5. Use the "Share" button to send a test email to verify delivery

Check the notification logs in the "Send log" section for delivery status and error messages if issues occur.

### Troubleshooting

**Email not sending:**
- Verify your gateway configuration parameters
- Check firewall rules for SMTP ports (587, 465, 25)
- Review notification logs for specific error messages
- Ensure DefaultSender email is valid and authorized
- For SMTP: Test credentials with a mail client first
- For SendGrid: Verify API key has Mail Send permissions
- For Microsoft Graph: Confirm API permissions are granted

**Templates not rendering:**
- Check template syntax for Liquid/Scriban errors
- Verify sample data JSON is valid
- Review application logs for rendering errors

**Message failed with "Content unavailable":**
- The content expired before delivery: check that the Background Jobs module is installed and its workers are running
- The instance that ran the job couldn't decrypt the content: make sure all instances share the Data Protection key ring (Redis) and that Redis persists data
- Ask the user to repeat the action, for example request a new password reset; resending the old message isn't possible once its content is gone

**SMS not sending:**
- Verify Twilio credentials
- Ensure sender phone number is verified in Twilio
- Check recipient phone number format (must be E.164)
- Review Twilio console for delivery status


## Documentation

* [Notification module user documentation](https://docs.virtocommerce.org/platform/user-guide/notifications/overview/)
* [Notification module developer guide](https://docs.virtocommerce.org/platform/developer-guide/Fundamentals/Notifications/overview/)
* [REST API](https://virtostart-demo-admin.govirto.com/docs/index.html?urls.primaryName=VirtoCommerce.Notifications)  
* [View on GitHub](https://github.com/VirtoCommerce/vc-module-notification/)
* [Liquid as Primary Template Language](https://community.virtocommerce.com/t/liquid-as-primary-template-language/78)
* [Creating Email templates](https://docs.virtocommerce.org/platform/user-guide/notifications/notification-templates/)

## References

* [Deployment](https://docs.virtocommerce.org/platform/developer-guide/Tutorials-and-How-tos/Tutorials/deploy-module-from-source-code/)
* [Installation](https://docs.virtocommerce.org/platform/user-guide/modules-installation/)
* [Home](https://virtocommerce.com)
* [Community](https://www.virtocommerce.org)
* [Download latest release](https://github.com/VirtoCommerce/vc-module-notification/releases/latest)

## License

Copyright (c) Virto Solutions LTD.  All rights reserved.

Licensed under the Virto Commerce Open Software License (the "License"); you
may not use this file except in compliance with the License. You may
obtain a copy of the License at http://virtocommerce.com/opensourcelicense.

Unless required by the applicable law or agreed to in written form, the software
provided under the License is distributed on an "AS IS" BASIS,
WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or
implied.
