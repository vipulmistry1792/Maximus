using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Maximus.AI;
using Maximus.AI.Agent;
using Maximus.ConfigUI.Controllers;
using Maximus.ConfigUI.Services;
using Maximus.Core.Domain.Entities;
using Maximus.Core.Security;
using Maximus.Infrastructure.Security;
using Maximus.Infrastructure.Sql.Context;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Maximus.Reporting.Tests;

public sealed class StageDConfigUiAgentTests
{
    private static (ServiceProvider Sp, SqliteConnection Conn) CreateTestServices()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();

        var services = new ServiceCollection();
        services.AddDbContext<CcsDbContext>(o => o.UseSqlite(conn));
        services.AddScoped<EnergyAnalyticsService>();
        services.AddScoped<MappingValidator>();

        var sp = services.BuildServiceProvider();
        using (var scope = sp.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CcsDbContext>();
            db.Database.EnsureCreated();

            db.ServerConfiguration.Add(new ServerConfiguration
            {
                ServerId = "OPC-MAIN",
                Name = "Main OPC Server",
                Protocol = "Ua",
                EndpointUrl = "opc.tcp://10.0.0.10:4840;Password=PlantSecret123!",
                Enabled = true
            });
            db.TagMaster.Add(new TagMaster
            {
                TagKey = "BLENDER_SPEED",
                DeviceKey = "BLENDER-01",
                NodeId = "ns=2;s=Blender.Speed",
                Name = "Main impeller speed",
                Units = "RPM",
                Enabled = true
            });
            db.AlarmHistory.Add(new AlarmHistory
            {
                TagName = "BATCH_SYNC_FAULT",
                Machine = "LINE-01",
                State = 900,
                Message = "Write failed to Batch_Summary",
                RaisedUtc = DateTimeOffset.UtcNow
            });
            db.ReportTemplate.Add(new ReportTemplate
            {
                TemplateKey = "CCS-STD",
                Name = "Maximus Standard",
                RecipeType = "Production",
                Revision = 1,
                IsActive = true
            });
            db.SaveChanges();
        }

        return (sp, conn);
    }

    private static AgentController BuildController(
        AutonomousAiAgentService agent,
        AgentToolRegistry reg,
        RbacAuthorizationService authz,
        string user,
        string role)
    {
        var identity = new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.Name, user),
            new Claim(ClaimTypes.NameIdentifier, user),
            new Claim(ClaimTypes.Role, role)
        }, "TestAuth");

        return new AgentController(agent, reg, authz)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
            }
        };
    }

    [Fact]
    public async Task ConfigUiAgent_Enforces_Rbac_Redacts_Secrets_And_Requires_Confirm_For_Mutations()
    {
        var (sp, conn) = CreateTestServices();
        try
        {
            var authz = new RbacAuthorizationService();
            var secrets = new SecretProtectionService();
            var reg = new AgentToolRegistry();
            ConfigUiAgentToolFactory.RegisterConfigUiTools(reg, sp.GetRequiredService<IServiceScopeFactory>(), secrets);

            reg.GetAllDefinitions().Should().HaveCount(10);

            var agent = new AutonomousAiAgentService(
                reg,
                new AiProviderConfig { ProviderKind = AiProviderKind.LocalOffline },
                authorizationService: authz);

            var viewerCtrl = BuildController(agent, reg, authz, "viewer_ui", CcsRoles.Viewer);
            var engCtrl = BuildController(agent, reg, authz, "eng_ui", CcsRoles.Engineer);

            // Viewer gets 8 read/verify/analytics capabilities; mutating actions excluded
            var vCaps = viewerCtrl.Capabilities().Should().BeOfType<JsonResult>().Subject;
            var vJson = System.Text.Json.JsonSerializer.Serialize(vCaps.Value);
            vJson.Should().Contain("config.list_servers");
            vJson.Should().NotContain("config.acknowledge_write_failure");
            vJson.Should().NotContain("config.toggle_tag_enabled");

            // Viewer lists servers cleanly with secrets redacted
            var srvRes = (await viewerCtrl.Chat(new AgentController.ChatPayload { Instruction = "list configured servers" }, CancellationToken.None))
                .Should().BeOfType<JsonResult>().Subject;
            var srvRun = srvRes.Value.Should().BeOfType<AgentRunResult>().Subject;
            srvRun.Status.Should().Be(AgentExecutionStatus.Completed);
            var srvSerialized = System.Text.Json.JsonSerializer.Serialize(srvRun);
            srvSerialized.Should().Contain("OPC-MAIN");
            srvSerialized.Should().NotContain("PlantSecret123!");

            // Engineer diagnoses write failures, then confirms acknowledging Alarm #1
            var wfRes = (await engCtrl.Chat(new AgentController.ChatPayload { Instruction = "diagnose write failures" }, CancellationToken.None))
                .Should().BeOfType<JsonResult>().Subject;
            wfRes.Value.Should().BeOfType<AgentRunResult>().Subject.Message.Should().Contain("1 open fault");

            var pendingAck = (await engCtrl.Chat(new AgentController.ChatPayload
            {
                Instruction = "acknowledge write failure alarmId=1 reason=RecoveredManually"
            }, CancellationToken.None)).Should().BeOfType<JsonResult>().Subject.Value.Should().BeOfType<AgentRunResult>().Subject;

            pendingAck.Status.Should().Be(AgentExecutionStatus.AwaitingConfirmation);

            var confirmedAck = (await engCtrl.Confirm(new AgentController.ConfirmPayload
            {
                ConfirmationToken = pendingAck.PendingConfirmation!.Token
            }, CancellationToken.None)).Should().BeOfType<JsonResult>().Subject.Value.Should().BeOfType<AgentRunResult>().Subject;

            confirmedAck.Status.Should().Be(AgentExecutionStatus.Completed);
            confirmedAck.Message.Should().Contain("Acknowledged and cleared alarm #1");

            // Verify real SQLite DB mutation + audit EventHistory persisted
            using (var scope = sp.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<CcsDbContext>();
                var alarm = await db.AlarmHistory.FindAsync(1L);
                alarm!.ClearedUtc.Should().NotBeNull();
                alarm.AckedBy.Should().Be("eng_ui");

                var evt = await db.EventHistory.FirstOrDefaultAsync(e => e.EventType == "WriteFailureAcknowledged");
                evt.Should().NotBeNull();
                evt!.CreatedBy.Should().Be("eng_ui");
            }

            // Engineer confirms toggling tag BLENDER_SPEED to false
            var pendingTag = (await engCtrl.Chat(new AgentController.ChatPayload
            {
                Instruction = "toggle tag enabled tagKey=BLENDER_SPEED enabled=false"
            }, CancellationToken.None)).Should().BeOfType<JsonResult>().Subject.Value.Should().BeOfType<AgentRunResult>().Subject;

            pendingTag.Status.Should().Be(AgentExecutionStatus.AwaitingConfirmation);
            var confirmedTag = (await engCtrl.Confirm(new AgentController.ConfirmPayload
            {
                ConfirmationToken = pendingTag.PendingConfirmation!.Token
            }, CancellationToken.None)).Should().BeOfType<JsonResult>().Subject.Value.Should().BeOfType<AgentRunResult>().Subject;

            confirmedTag.Status.Should().Be(AgentExecutionStatus.Completed);

            using (var scope = sp.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<CcsDbContext>();
                var tag = await db.TagMaster.FirstAsync(t => t.TagKey == "BLENDER_SPEED");
                tag.Enabled.Should().BeFalse();
            }
        }
        finally
        {
            sp.Dispose();
            conn.Dispose();
        }
    }
}
