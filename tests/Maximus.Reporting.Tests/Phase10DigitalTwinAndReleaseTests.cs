using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using FluentAssertions;
using Maximus.DigitalTwin;
using Xunit;

namespace Maximus.Reporting.Tests;

public sealed class Phase10DigitalTwinAndReleaseTests
{
    [Fact]
    public void DigitalTwinService_BuildsHierarchy_DetectsStaleAndOutOfSpec_AndIsStrictlyReadOnly()
    {
        var twin = new DigitalTwinService();
        twin.RegisterNode(new TwinNodeDefinition { TwinKey = "PLANT-1", DisplayName = "OSD Facility", NodeType = TwinNodeType.Plant });
        twin.RegisterNode(new TwinNodeDefinition { TwinKey = "LINE-A", ParentTwinKey = "PLANT-1", DisplayName = "Granulation Line", NodeType = TwinNodeType.Line });
        twin.RegisterNode(new TwinNodeDefinition
        {
            TwinKey = "CCS-720",
            ParentTwinKey = "LINE-A",
            EquipmentCode = "CCS-720",
            DisplayName = "Roller Compactor 720",
            NodeType = TwinNodeType.Machine,
            StaleThresholdSeconds = 60,
            TagBindings = new List<TwinTagBinding>
            {
                new() { PropertyKey = "RollForce", Units = "kN/cm", LowLimit = 5, HighLimit = 20, StaleThresholdSeconds = 60 },
                new() { PropertyKey = "RollSpeed", Units = "RPM", LowLimit = 1, HighLimit = 30, StaleThresholdSeconds = 60 }
            }
        });

        var tree = twin.GetHierarchyTree();
        tree.Should().ContainSingle(r => r.Node.TwinKey == "PLANT-1");
        tree[0].Children.Should().ContainSingle(l => l.Node.TwinKey == "LINE-A");
        tree[0].Children[0].Children.Should().ContainSingle(m => m.Node.TwinKey == "CCS-720");

        var t0 = DateTimeOffset.UtcNow;
        twin.RecordObservedTelemetry(new TwinTelemetrySample
        {
            TwinKey = "CCS-720",
            PropertyKey = "RollForce",
            Value = 24.5, // Out of spec > 20
            TimestampUtc = t0.AddSeconds(-10)
        });
        twin.RecordObservedTelemetry(new TwinTelemetrySample
        {
            TwinKey = "CCS-720",
            PropertyKey = "RollSpeed",
            Value = 12.0,
            TimestampUtc = t0.AddSeconds(-180) // Stale > 60s
        });
        twin.UpdateAuxiliaryState("CCS-720", activeAlarms: 0, currentKw: 18.4, energyKwhToday: 142.0);

        var live = twin.GetLiveSnapshot("CCS-720", t0);
        live.IsReadOnly.Should().BeTrue();
        live.HasStaleData.Should().BeTrue();
        live.CurrentKw.Should().Be(18.4);
        live.HealthState.Should().Be("OutOfSpec");
        live.Tags.Should().Contain(t => t.PropertyKey == "RollForce" && t.IsOutOfSpec && t.EffectiveQuality == TwinDataQuality.Good);
        live.Tags.Should().Contain(t => t.PropertyKey == "RollSpeed" && t.EffectiveQuality == TwinDataQuality.Stale);

        // Strictly read-only: no PLC write method on DigitalTwinService
        typeof(DigitalTwinService).GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Any(m => m.Name.Contains("WritePlc", StringComparison.OrdinalIgnoreCase) ||
                      m.Name.Contains("WriteTag", StringComparison.OrdinalIgnoreCase))
            .Should().BeFalse();
    }

    [Fact]
    public void DigitalTwinService_ProducesChronologicalHistoricalPlayback()
    {
        var twin = new DigitalTwinService();
        twin.RegisterNode(new TwinNodeDefinition
        {
            TwinKey = "BLD-01",
            DisplayName = "Bin Blender",
            TagBindings = new List<TwinTagBinding> { new() { PropertyKey = "RPM", LowLimit = 0, HighLimit = 25 } }
        });

        var t0 = DateTimeOffset.UtcNow.AddMinutes(-10);
        twin.RecordObservedTelemetry(new TwinTelemetrySample { TwinKey = "BLD-01", PropertyKey = "RPM", Value = 10, TimestampUtc = t0 });
        twin.RecordObservedTelemetry(new TwinTelemetrySample { TwinKey = "BLD-01", PropertyKey = "RPM", Value = 15, TimestampUtc = t0.AddMinutes(5) });

        var frames = twin.BuildHistoricalPlayback("BLD-01", t0.AddMinutes(-1), t0.AddMinutes(10));
        frames.Should().HaveCount(2);
        frames[0].State.Tags[0].Value.Should().Be(10);
        frames[1].State.Tags[0].Value.Should().Be(15);
    }

    [Fact]
    public void AllTwelveVersionedMigrations_ExistOnDisk()
    {
        var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        var migrationsDir = Path.Combine(repoRoot, "db", "migrations");
        var expected = new[]
        {
            "013_multi_report_and_datasource_schema.sql",
            "014_organization_multisite_schema.sql",
            "015_security_and_compliance_schema.sql",
            "016_workflow_and_signature_schema.sql",
            "017_scheduler_schema.sql",
            "018_energy_oee_schema.sql",
            "019_document_management_schema.sql",
            "020_digital_twin_schema.sql",
            "021_ai_and_predictive_schema.sql",
            "022_mobile_and_notification_schema.sql",
            "023_backup_package_schema.sql",
            "024_indexes_and_performance.sql"
        };

        foreach (var file in expected)
            File.Exists(Path.Combine(migrationsDir, file)).Should().BeTrue($"missing migration {file}");
    }
}
