using Maximus.Auth.Core.Models;
using Maximus.Auth.Core.Services;
using Maximus.Auth.Infrastructure;
using Maximus.Configuration;
using Maximus.ConfigUI.Services;
using Maximus.Core.Security;
using Maximus.Infrastructure.Security;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using System.Security.Claims;
using Xunit;

namespace Maximus.SecurityTests;

public class AuthenticationSecurityTests
{
    [Fact]
    public void PasswordHasher_DefaultConstructor_UsesPbkdf2WithSaltAndRejectsPlaintextBackdoor()
    {
        var hasher = new PasswordHasher();
        hasher.UseCapicomSha1.Should().BeFalse();
        hasher.AllowPlaintextLegacyPasswords.Should().BeFalse();

        var hash = hasher.HashPassword("StrongP@ssword#2026", out var salt);
        hash.Length.Should().Be(64);
        salt.Length.Should().Be(64);
        hasher.VerifyPassword("StrongP@ssword#2026", hash, salt).Should().BeTrue();
        hasher.IsLegacyHash(hash, salt).Should().BeFalse();

        // Plaintext stored password must NEVER authenticate by default
        hasher.VerifyPassword("PlaintextSeed123", "PlaintextSeed123", null).Should().BeFalse();
    }

    [Fact]
    public void PasswordHasher_WhenPlaintextOptedInOnlyForMigration_CanMatchSeededPlaintext()
    {
        var hasher = new PasswordHasher(useCapicomSha1: false) { AllowPlaintextLegacyPasswords = true };
        hasher.VerifyPassword("InitialSeed", "InitialSeed", null).Should().BeTrue();
        hasher.IsLegacyHash("InitialSeed", null).Should().BeTrue();
    }

    [Fact]
    public async Task AuthenticationService_ExcessiveFailuresInWindow_TriggersThrottledLockout()
    {
        var repo = new Mock<IAuthRepository>();
        repo.Setup(r => r.GetSecuritySettingsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SecuritySettings { FailedLoginAttempts = 100, LockoutDurationMinutes = 15 });
        repo.Setup(r => r.GetUserForAuthAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((UserAccount?)null);

        var hasher = new PasswordHasher();
        var auth = new AuthenticationService(
            repo.Object,
            hasher,
            new PasswordPolicyValidator(),
            new PasswordExpiryService(),
            new AccountLockoutService());

        // Unique username per test run avoids cross-test static window leakage
        string targetUser = $"throttle_probe_{Guid.NewGuid():N}";
        AuthenticationResult? last = null;
        for (int i = 0; i < 16; i++)
        {
            // When user is returned, verify failure increments window
            repo.Setup(r => r.GetUserForAuthAsync(targetUser, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new UserAccount
                {
                    UserId = 99,
                    Username = targetUser,
                    PasswordHash = hasher.HashPassword("RealPass#2026!", out var s),
                    PasswordSalt = s,
                    Is_Active = 0,
                    IsBlocked = 0
                });
            last = await auth.AuthenticateAsync(targetUser, "WrongPassword#1", "STN-01");
        }

        last.Should().NotBeNull();
        last!.IsLocked.Should().BeTrue("excessive rapid login failures must trigger rate throttling lockout");
        last.Message.Should().Contain("Too many authentication attempts");
    }

    [Fact]
    public async Task UserManagementService_PreventsSelfDestructiveAndSystemAccountModifications()
    {
        var repo = new Mock<IAuthRepository>();
        var adminUser = new UserAccount { UserId = 1, Username = "secadmin", Is_Active = 0, IsBlocked = 0 };
        var systemUser = new UserAccount { UserId = 2, Username = "SYSTEM_SVC", Is_Active = 0, IsBlocked = 3 };

        repo.Setup(r => r.GetUsersAsync("secadmin", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { adminUser });
        repo.Setup(r => r.GetUsersAsync("SYSTEM_SVC", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { systemUser });

        var svc = new UserManagementService(repo.Object, new PasswordHasher(), new PasswordPolicyValidator());

        (await svc.DeleteUserAsync(1, "secadmin", "secadmin")).Success.Should().BeFalse();
        (await svc.ToggleBlockUserAsync(1, "secadmin", true, "secadmin")).Success.Should().BeFalse();
        (await svc.ToggleActiveUserAsync(1, "secadmin", false, "secadmin")).Success.Should().BeFalse();

        // Special system accounts (IsBlocked=3) cannot be blocked, deactivated, or deleted
        (await svc.DeleteUserAsync(2, "SYSTEM_SVC", "secadmin")).Success.Should().BeFalse();
        (await svc.ToggleBlockUserAsync(2, "SYSTEM_SVC", true, "secadmin")).Success.Should().BeFalse();
        (await svc.ToggleActiveUserAsync(2, "SYSTEM_SVC", false, "secadmin")).Success.Should().BeFalse();
    }

    [Fact]
    public async Task ConfigUiAuthService_BootstrapAndLogin_UsesDpapiAndEnforcesStrongPasswordPolicy()
    {
        string tempStore = Path.Combine(Path.GetTempPath(), $"ccs-sec-test-{Guid.NewGuid():N}.dpapi");
        try
        {
            var secrets = new SecretProtectionService();
            var audit = new Mock<ISecurityAuditService>();
            var options = new CcsOptions();
            options.Database.ConnectionString = ""; // Force DPAPI local store path cleanly

            var auth = new ConfigUiAuthService(
                options,
                secrets,
                secrets,
                audit.Object,
                NullLogger<ConfigUiAuthService>.Instance,
                tempStore);

            // Weak password must be rejected
            var weak = await auth.InitializeFirstAdminAsync("admin_ops", "1234", "1234", "127.0.0.1");
            weak.IsValid.Should().BeFalse();

            // Strong password succeeds & creates DPAPI-protected store
            var ok = await auth.InitializeFirstAdminAsync("admin_ops", "Strong#Admin2026!", "Strong#Admin2026!", "127.0.0.1");
            ok.IsValid.Should().BeTrue();
            File.Exists(tempStore).Should().BeTrue();
            File.ReadAllText(tempStore).Should().StartWith("dpapi:");

            // Wrong password denied
            var badLogin = await auth.AuthenticateAsync("admin_ops", "Wrong#Pass2026!", "127.0.0.1");
            badLogin.Succeeded.Should().BeFalse();

            // Valid credentials succeed and yield claims including Role & ccs:sid
            var goodLogin = await auth.AuthenticateAsync("admin_ops", "Strong#Admin2026!", "127.0.0.1");
            goodLogin.Succeeded.Should().BeTrue();
            goodLogin.Principal.Should().NotBeNull();
            goodLogin.Principal!.IsInRole(CcsRoles.SuperAdmin).Should().BeTrue();
        }
        finally
        {
            if (File.Exists(tempStore)) File.Delete(tempStore);
        }
    }

    [Fact]
    public void SessionRevocationRegistry_RevokesIndividualAndUserSessionsImmediately()
    {
        var registry = new SessionRevocationRegistry();
        var issuedTicks = DateTimeOffset.UtcNow.AddMinutes(-1).UtcTicks.ToString();

        var principal = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.Name, "alice"),
            new Claim("ccs:sid", "sid-123"),
            new Claim("ccs:iat", issuedTicks)
        }, "TestAuth"));

        registry.IsRevoked(principal).Should().BeFalse();

        registry.RevokeSession("sid-123");
        registry.IsRevoked(principal).Should().BeTrue();

        var principal2 = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.Name, "alice"),
            new Claim("ccs:sid", "sid-456"),
            new Claim("ccs:iat", issuedTicks)
        }, "TestAuth"));

        registry.IsRevoked(principal2).Should().BeFalse();
        registry.RevokeAllForUser("alice");
        registry.IsRevoked(principal2).Should().BeTrue();
    }
}
