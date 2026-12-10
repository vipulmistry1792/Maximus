using System;
using System.Threading;
using System.Threading.Tasks;
using Maximus.Auth.Core.Models;

namespace Maximus.Auth.Infrastructure;

public interface ISecuritySettingsService
{
    Task<SecuritySettings> GetSettingsAsync(CancellationToken ct = default);
    Task<OperationResult> SaveSettingsAsync(SecuritySettings settings, string updatedBy, string? station = null, CancellationToken ct = default);
}

public sealed class SecuritySettingsService : ISecuritySettingsService
{
    private readonly IAuthRepository _repository;

    public SecuritySettingsService(IAuthRepository repository)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
    }

    public async Task<SecuritySettings> GetSettingsAsync(CancellationToken ct = default)
    {
        return await _repository.GetSecuritySettingsAsync(ct).ConfigureAwait(false);
    }

    public async Task<OperationResult> SaveSettingsAsync(
        SecuritySettings settings,
        string updatedBy,
        string? station = null,
        CancellationToken ct = default)
    {
        if (settings == null)
            throw new ArgumentNullException(nameof(settings));

        if (settings.MinPasswordLength < 4)
            return OperationResult.Fail("Minimum password length cannot be less than 4.");
        if (settings.MaxPasswordLength > 0 && settings.MaxPasswordLength < settings.MinPasswordLength)
            return OperationResult.Fail("Maximum password length cannot be less than minimum password length.");
        if (settings.PasswordExpiryDays < 0)
            return OperationResult.Fail("Password expiry days cannot be negative.");
        if (settings.FailedLoginAttempts < 1)
            return OperationResult.Fail("Failed login attempts threshold must be at least 1.");
        if (settings.LockoutDurationMinutes < 1)
            return OperationResult.Fail("Lockout duration must be at least 1 minute.");

        settings.LastUpdated = DateTime.Now;
        await _repository.UpdateSecuritySettingsAsync(settings, updatedBy, ct).ConfigureAwait(false);

        await _repository.LogAuditAsync(
            updatedBy,
            "SecuritySettingsChanged",
            $"Policy updated: MinLen={settings.MinPasswordLength}, MaxLen={settings.MaxPasswordLength}, Expiry={settings.PasswordExpiryDays}d, Lockout={settings.FailedLoginAttempts}att/{settings.LockoutDurationMinutes}m, History={settings.PasswordHistoryCount}",
            null,
            null,
            "Security Policy Configuration",
            "SUCCESS",
            "SecuritySettings",
            station,
            ct).ConfigureAwait(false);

        return OperationResult.Ok("Security settings saved successfully.");
    }
}
