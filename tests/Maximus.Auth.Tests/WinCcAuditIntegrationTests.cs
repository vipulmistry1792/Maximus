using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Maximus.Auth.Core.Models;
using Maximus.Auth.Infrastructure;
using Xunit;

namespace Maximus.Auth.Tests;

public class WinCcAuditIntegrationTests
{
    private class MockWinCcAuditTrailRepository : IWinCcAuditTrailRepository
    {
        public int CallCount { get; private set; }
        public string? LastUsername { get; private set; }
        public string? LastAction { get; private set; }
        public string? LastDetails { get; private set; }

        public Task WriteAuditTrailEntryAsync(
            string username,
            string action,
            string? details = null,
            string? oldValue = null,
            string? newValue = null,
            string? reason = null,
            string? result = null,
            string? screen = null,
            string? station = null,
            CancellationToken ct = default)
        {
            CallCount++;
            LastUsername = username;
            LastAction = action;
            LastDetails = details;
            return Task.CompletedTask;
        }
    }

    [Fact]
    public void WinCcAuditOptions_DefaultValues_AreCorrect()
    {
        var options = new WinCcAuditOptions();
        Assert.True(options.Enabled);
        Assert.Equal("CL_TRAILDATA", options.TableName);
        Assert.Equal("SqlServer", options.Provider);
        Assert.Equal("CF88CFB9-B13F-47E7-84AE-79BA0ACA02C1", options.ProjectId);
        Assert.Equal("CCS720", options.ProjectName);
        Assert.Equal(330, options.TimeZoneOffsetMinutes);
    }

    [Fact]
    public async Task WinCcAuditTrailRepository_WhenDisabled_DoesNotThrow()
    {
        var options = new WinCcAuditOptions { Enabled = false, ConnectionString = "" };
        var repo = new WinCcAuditTrailRepository(options);

        // Should return cleanly without throwing
        await repo.WriteAuditTrailEntryAsync("admin", "LOGIN_SUCCESS", "Operator logged in");
    }

    [Fact]
    public async Task MockWinCcAuditTrailRepository_ReceivesAuditCalls()
    {
        var mock = new MockWinCcAuditTrailRepository();
        await mock.WriteAuditTrailEntryAsync("operator1", "PASSWORD_CHANGED", "Password changed for user operator1");

        Assert.Equal(1, mock.CallCount);
        Assert.Equal("operator1", mock.LastUsername);
        Assert.Equal("PASSWORD_CHANGED", mock.LastAction);
        Assert.Equal("Password changed for user operator1", mock.LastDetails);
    }
}

