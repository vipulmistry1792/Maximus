using System;
using System.Threading;
using System.Threading.Tasks;
using Maximus.Auth.Core.Models;
using Maximus.Auth.Core.Services;
using Maximus.Auth.Infrastructure;
using FluentAssertions;
using Moq;
using Xunit;

namespace Maximus.Auth.Tests;

public class AuthenticationServiceTests
{
    private readonly Mock<IAuthRepository> _repoMock = new();
    private readonly IPasswordHasher _hasher = new PasswordHasher();
    private readonly IPasswordPolicyValidator _policyValidator = new PasswordPolicyValidator();
    private readonly IPasswordExpiryService _expiryService = new PasswordExpiryService();
    private readonly IAccountLockoutService _lockoutService = new AccountLockoutService();
    private readonly AuthenticationService _authService;

    public AuthenticationServiceTests()
    {
        _authService = new AuthenticationService(
            _repoMock.Object,
            _hasher,
            _policyValidator,
            _expiryService,
            _lockoutService);
    }

    [Fact]
    public async Task Authenticate_ValidCredentials_ReturnsStatus1Success()
    {
        var password = "ValidPassword#123";
        var hash = _hasher.HashPassword(password, out var salt);
        var user = new UserAccount
        {
            UserId = 1,
            Username = "Operator1",
            PasswordHash = hash,
            PasswordSalt = salt,
            Is_Active = 0, // Active
            IsBlocked = 0,
            IsNew = 0,
            PasswordExpiryDate = DateTime.Now.AddDays(30)
        };

        _repoMock.Setup(r => r.GetSecuritySettingsAsync(It.IsAny<CancellationToken>()))
                 .ReturnsAsync(new SecuritySettings());
        _repoMock.Setup(r => r.GetUserForAuthAsync("Operator1", It.IsAny<CancellationToken>()))
                 .ReturnsAsync(user);

        var result = await _authService.AuthenticateAsync("Operator1", password);

        result.StatusCode.Should().Be(1);
        result.IsSuccess.Should().BeTrue();
        result.User.Should().NotBeNull();
    }

    [Fact]
    public async Task Authenticate_UnknownUsername_ReturnsStatus4Invalid()
    {
        _repoMock.Setup(r => r.GetSecuritySettingsAsync(It.IsAny<CancellationToken>()))
                 .ReturnsAsync(new SecuritySettings());
        _repoMock.Setup(r => r.GetUserForAuthAsync("NonExistent", It.IsAny<CancellationToken>()))
                 .ReturnsAsync((UserAccount?)null);

        var result = await _authService.AuthenticateAsync("NonExistent", "Pass#123");

        result.StatusCode.Should().Be(4);
        result.IsInvalid.Should().BeTrue();
    }

    [Fact]
    public async Task Authenticate_InactiveUser_ReturnsStatus4Invalid()
    {
        var user = new UserAccount
        {
            UserId = 2,
            Username = "InactiveUser",
            Is_Active = 1 // Inactive
        };

        _repoMock.Setup(r => r.GetSecuritySettingsAsync(It.IsAny<CancellationToken>()))
                 .ReturnsAsync(new SecuritySettings());
        _repoMock.Setup(r => r.GetUserForAuthAsync("InactiveUser", It.IsAny<CancellationToken>()))
                 .ReturnsAsync(user);

        var result = await _authService.AuthenticateAsync("InactiveUser", "Pass#123");

        result.StatusCode.Should().Be(4);
        result.IsInvalid.Should().BeTrue();
    }

    [Fact]
    public async Task Authenticate_BlockedUser_ReturnsStatus3AccountLocked()
    {
        var user = new UserAccount
        {
            UserId = 3,
            Username = "BlockedUser",
            Is_Active = 0,
            IsBlocked = 1 // Blocked
        };

        _repoMock.Setup(r => r.GetSecuritySettingsAsync(It.IsAny<CancellationToken>()))
                 .ReturnsAsync(new SecuritySettings());
        _repoMock.Setup(r => r.GetUserForAuthAsync("BlockedUser", It.IsAny<CancellationToken>()))
                 .ReturnsAsync(user);

        var result = await _authService.AuthenticateAsync("BlockedUser", "Pass#123");

        result.StatusCode.Should().Be(3);
        result.IsLocked.Should().BeTrue();
    }

    [Fact]
    public async Task Authenticate_FirstLogin_ReturnsStatus2PasswordChangeRequired()
    {
        var password = "TempPassword#1";
        var hash = _hasher.HashPassword(password, out var salt);
        var user = new UserAccount
        {
            UserId = 4,
            Username = "NewOperator",
            PasswordHash = hash,
            PasswordSalt = salt,
            Is_Active = 0,
            IsBlocked = 0,
            IsNew = 1 // First login flag
        };

        _repoMock.Setup(r => r.GetSecuritySettingsAsync(It.IsAny<CancellationToken>()))
                 .ReturnsAsync(new SecuritySettings());
        _repoMock.Setup(r => r.GetUserForAuthAsync("NewOperator", It.IsAny<CancellationToken>()))
                 .ReturnsAsync(user);

        var result = await _authService.AuthenticateAsync("NewOperator", password);

        result.StatusCode.Should().Be(2);
        result.RequiresPasswordChange.Should().BeTrue();
    }

    [Fact]
    public async Task Authenticate_ExpiredPassword_ReturnsStatus2PasswordChangeRequired()
    {
        var password = "OldPassword#1";
        var hash = _hasher.HashPassword(password, out var salt);
        var user = new UserAccount
        {
            UserId = 5,
            Username = "ExpiredOperator",
            PasswordHash = hash,
            PasswordSalt = salt,
            Is_Active = 0,
            IsBlocked = 0,
            IsNew = 0,
            PasswordExpiryDate = DateTime.Now.AddDays(-5) // Expired 5 days ago
        };

        _repoMock.Setup(r => r.GetSecuritySettingsAsync(It.IsAny<CancellationToken>()))
                 .ReturnsAsync(new SecuritySettings { PasswordExpiryDays = 90 });
        _repoMock.Setup(r => r.GetUserForAuthAsync("ExpiredOperator", It.IsAny<CancellationToken>()))
                 .ReturnsAsync(user);

        var result = await _authService.AuthenticateAsync("ExpiredOperator", password);

        result.StatusCode.Should().Be(2);
        result.RequiresPasswordChange.Should().BeTrue();
    }

    [Fact]
    public async Task Authenticate_LegacySha1_UpgradesHashTransparentlyToPbkdf2()
    {
        var plain = "LegacyOperator#1";
        using var sha1 = System.Security.Cryptography.SHA1.Create();
        var sha1Bytes = sha1.ComputeHash(System.Text.Encoding.UTF8.GetBytes(plain));
        var sha1Hex = BitConverter.ToString(sha1Bytes).Replace("-", "");

        var user = new UserAccount
        {
            UserId = 6,
            Username = "LegacyUser",
            PasswordHash = sha1Hex,
            PasswordSalt = null, // Legacy has no salt
            Is_Active = 0,
            IsBlocked = 0,
            IsNew = 0,
            PasswordExpiryDate = DateTime.Now.AddDays(30)
        };

        _repoMock.Setup(r => r.GetSecuritySettingsAsync(It.IsAny<CancellationToken>()))
                 .ReturnsAsync(new SecuritySettings());
        _repoMock.Setup(r => r.GetUserForAuthAsync("LegacyUser", It.IsAny<CancellationToken>()))
                 .ReturnsAsync(user);

        var result = await _authService.AuthenticateAsync("LegacyUser", plain);

        result.StatusCode.Should().Be(1);
        // Verify upgrade was triggered
        _repoMock.Verify(r => r.UpgradePasswordHashAsync(6, It.IsNotNull<string>(), It.IsNotNull<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}

