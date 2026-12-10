using Maximus.Application.Security;
using Maximus.Configuration;
using Maximus.Core.Enums;
using Maximus.Core.Security;
using Maximus.Infrastructure.Security;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace Maximus.SecurityTests;

public class RbacAndWriteGatewaySecurityTests
{
    private static IOptionsMonitor<CcsSecurityOptions> MonitorOf(CcsSecurityOptions opts)
    {
        var m = new Mock<IOptionsMonitor<CcsSecurityOptions>>();
        m.Setup(x => x.CurrentValue).Returns(opts);
        return m.Object;
    }

    [Fact]
    public void Rbac_DenyByDefault_EnforcesLeastPrivilegeAndDeviceBoundaries()
    {
        var rbac = new RbacAuthorizationService();

        // Anonymous is denied everywhere
        foreach (var perm in CcsPermissions.All)
        {
            rbac.Authorize(SecurityPrincipal.Anonymous, perm).Allowed.Should().BeFalse();
        }

        var viewer = new SecurityPrincipal("u1", "viewer1", new[] { CcsRoles.Viewer }, IsAuthenticated: true);
        rbac.Authorize(viewer, CcsPermissions.DevicesView).Allowed.Should().BeTrue();
        rbac.Authorize(viewer, CcsPermissions.TagsWrite).Allowed.Should().BeFalse();
        rbac.Authorize(viewer, CcsPermissions.PlcWrite).Allowed.Should().BeFalse();
        rbac.Authorize(viewer, CcsPermissions.UsersCreate).Allowed.Should().BeFalse();

        // Separation of duties: SecurityAdmin can manage users, NOT write to PLCs
        var secAdmin = new SecurityPrincipal("u2", "sec1", new[] { CcsRoles.SecurityAdmin }, IsAuthenticated: true);
        rbac.Authorize(secAdmin, CcsPermissions.SecurityManage).Allowed.Should().BeTrue();
        rbac.Authorize(secAdmin, CcsPermissions.PlcWrite).Allowed.Should().BeFalse();

        // Device-scoped operator cannot write to unauthorized PLC device
        var scopedOp = new SecurityPrincipal("u3", "op1", new[] { CcsRoles.Operator }, IsAuthenticated: true,
            AllowedDevices: new[] { "DEV-BLENDER-01" });
        rbac.Authorize(scopedOp, CcsPermissions.PlcWrite, "DEV-BLENDER-01").Allowed.Should().BeTrue();
        rbac.Authorize(scopedOp, CcsPermissions.PlcWrite, "DEV-REACTOR-09").Allowed.Should().BeFalse();
    }

    [Fact]
    public async Task WriteGateway_EnforcesAll10ControlsAndRecordsAuditTrail()
    {
        var opts = new CcsSecurityOptions
        {
            EnableWriteAuthorizationGateway = true,
            EnvironmentName = "Production",
            AllowSimulationModeInProduction = false,
            MaxWriteRatePerMinute = 3,
            BlockedWriteNodePatterns = new[] { "ns=2;s=Safety.*", "DB99.*" },
            RequireDualSignOffTags = new[] { "Critical_*" }
        };

        var auditEvents = new List<SecurityAuditEvent>();
        var auditMock = new Mock<ISecurityAuditService>();
        auditMock.Setup(a => a.RecordAsync(It.IsAny<SecurityAuditEvent>(), It.IsAny<CancellationToken>()))
            .Callback<SecurityAuditEvent, CancellationToken>((e, _) => auditEvents.Add(e))
            .Returns(Task.CompletedTask);

        var gw = new IndustrialWriteAuthorizationService(
            new RbacAuthorizationService(),
            auditMock.Object,
            MonitorOf(opts),
            NullLogger<IndustrialWriteAuthorizationService>.Instance);

        var op = new SecurityPrincipal("op1", "op1", new[] { CcsRoles.Operator }, true, AllowedDevices: new[] { "PLC-01" });
        var viewer = new SecurityPrincipal("vw1", "vw1", new[] { CcsRoles.Viewer }, true);

        // 1. Unauthenticated denied
        (await gw.AuthorizeWriteAsync(new IndustrialWriteRequest(
            SecurityPrincipal.Anonymous, "SRV1", "PLC-01", "Speed", "DB1.DBD0", 10.0, TagDataType.Float, DeviceStatus.Online, false))).Allowed
            .Should().BeFalse();

        // 2. Role without PlcWrite denied
        (await gw.AuthorizeWriteAsync(new IndustrialWriteRequest(
            viewer, "SRV1", "PLC-01", "Speed", "DB1.DBD0", 10.0, TagDataType.Float, DeviceStatus.Online, false))).Allowed
            .Should().BeFalse();

        // 3. Unauthorized device boundary denied
        (await gw.AuthorizeWriteAsync(new IndustrialWriteRequest(
            op, "SRV1", "PLC-99", "Speed", "DB1.DBD0", 10.0, TagDataType.Float, DeviceStatus.Online, false))).Allowed
            .Should().BeFalse();

        // 4a. Read-only tag denied
        (await gw.AuthorizeWriteAsync(new IndustrialWriteRequest(
            op, "SRV1", "PLC-01", "Speed", "DB1.DBD0", 10.0, TagDataType.Float, DeviceStatus.Online, false, IsReadOnlyTag: true))).Allowed
            .Should().BeFalse();

        // 4b. Blocked write node pattern denied
        (await gw.AuthorizeWriteAsync(new IndustrialWriteRequest(
            op, "SRV1", "PLC-01", "EStop", "DB99.DBX0.0", true, TagDataType.Bool, DeviceStatus.Online, false))).Allowed
            .Should().BeFalse();

        // 5. Data type mismatch denied
        (await gw.AuthorizeWriteAsync(new IndustrialWriteRequest(
            op, "SRV1", "PLC-01", "Speed", "DB1.DBD0", "not-a-float", TagDataType.Float, DeviceStatus.Online, false))).Allowed
            .Should().BeFalse();

        // 6. Engineering range violation denied
        (await gw.AuthorizeWriteAsync(new IndustrialWriteRequest(
            op, "SRV1", "PLC-01", "Speed", "DB1.DBD0", 250.0, TagDataType.Float, DeviceStatus.Online, false, MinEngineeringValue: 0, MaxEngineeringValue: 100))).Allowed
            .Should().BeFalse();

        // 7. Faulted device denied
        (await gw.AuthorizeWriteAsync(new IndustrialWriteRequest(
            op, "SRV1", "PLC-01", "Speed", "DB1.DBD0", 50.0, TagDataType.Float, DeviceStatus.Faulted, false))).Allowed
            .Should().BeFalse();

        // 8. Simulation write in Production environment denied
        (await gw.AuthorizeWriteAsync(new IndustrialWriteRequest(
            op, "SRV1", "PLC-01", "Speed", "DB1.DBD0", 50.0, TagDataType.Float, DeviceStatus.Online, IsSimulationMode: true))).Allowed
            .Should().BeFalse();

        // 10. Dual sign-off tag requires DISTINCT secondary approver
        var noSecond = await gw.AuthorizeWriteAsync(new IndustrialWriteRequest(
            op, "SRV1", "PLC-01", "Critical_Valve", "DB1.DBX0.0", true, TagDataType.Bool, DeviceStatus.Online, false));
        noSecond.Allowed.Should().BeFalse();
        noSecond.RequiresDualConfirmation.Should().BeTrue();

        var selfApprove = await gw.AuthorizeWriteAsync(new IndustrialWriteRequest(
            op, "SRV1", "PLC-01", "Critical_Valve", "DB1.DBX0.0", true, TagDataType.Bool, DeviceStatus.Online, false, SecondaryApproverUserName: "op1"));
        selfApprove.Allowed.Should().BeFalse();

        // 9 + 10. Valid writes up to rate limit (3) pass, 4th write in window denied
        for (int i = 0; i < 3; i++)
        {
            (await gw.AuthorizeWriteAsync(new IndustrialWriteRequest(
                op, "SRV1", "PLC-01", "Critical_Valve", "DB1.DBX0.0", true, TagDataType.Bool, DeviceStatus.Online, false,
                SecondaryApproverUserName: "supervisor2", Reason: "SOP-42"))).Allowed.Should().BeTrue();
        }
        (await gw.AuthorizeWriteAsync(new IndustrialWriteRequest(
            op, "SRV1", "PLC-01", "Critical_Valve", "DB1.DBX0.0", true, TagDataType.Bool, DeviceStatus.Online, false,
            SecondaryApproverUserName: "supervisor2", Reason: "SOP-42"))).Allowed.Should().BeFalse("4th write in burst exceeds MaxWriteRatePerMinute=3");

        auditEvents.Should().Contain(e => e.Action == "PLC.Write.Denied");
        auditEvents.Should().Contain(e => e.Action == "PLC.Write.Allowed");
    }
}
