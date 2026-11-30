using System;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using VirtoCommerce.NotificationsModule.Core;

namespace VirtoCommerce.NotificationsModule.Data.Services;

/// <summary>
/// Encrypts notification content with a time-limited Data Protection payload. Uses the platform's key ring, so every
/// instance that shares the ring (Redis "VirtoCommerce-Keys" in multi-instance setups) can decrypt.
/// </summary>
public class NotificationContentProtector
{
    private readonly ITimeLimitedDataProtector _protector;

    public NotificationContentProtector(IDataProtectionProvider dataProtectionProvider)
    {
        ArgumentNullException.ThrowIfNull(dataProtectionProvider);

        _protector = dataProtectionProvider
            .CreateProtector(ModuleConstants.MessageContent.ProtectorPurpose)
            .ToTimeLimitedDataProtector();
    }

    /// <summary>
    /// Protects <paramref name="content"/> so it can't be unprotected after <paramref name="expiresAtUtc"/>.
    /// </summary>
    public virtual string Protect(string content, DateTime expiresAtUtc)
    {
        var expiration = new DateTimeOffset(DateTime.SpecifyKind(expiresAtUtc, DateTimeKind.Utc));

        return _protector.Protect(content, expiration);
    }

    /// <summary>
    /// Returns <c>false</c> when the payload has expired, was protected with a key this instance doesn't have,
    /// or isn't a valid payload.
    /// </summary>
    public virtual bool TryUnprotect(string payload, out string content)
    {
        try
        {
            content = _protector.Unprotect(payload, out _);
            return true;
        }
        catch (CryptographicException)
        {
            content = null;
            return false;
        }
    }
}
