using System;
using System.Collections.Generic;
using FluentAssertions;
using Maximus.Reporting.Desktop.Configuration;
using Maximus.Reporting.Desktop.Data;
using Maximus.Reporting.Desktop.Reports;
using Xunit;

namespace Maximus.UnitTests;

public class AlarmAndAuditReportDocumentTests
{
    [Fact]
    public void AlarmReportDocument_BuildsAndBinds_WithFromAndToDates()
    {
        // Arrange
        var opts = new ReportingOptions
        {
            SiteName = "Test Site",
            EquipmentId = "EQ-100",
            MachineModel = "RC-500",
            SerialNumber = "SN-9999",
            DateTimeFormat = "dd.MM.yyyy HH:mm:ss"
        };

        var doc = new AlarmReportDocument(opts);

        var fromDate = new DateTime(2026, 11, 1, 8, 30, 0);
        var toDate = new DateTime(2026, 11, 5, 17, 45, 0);

        var model = new AlarmReportModel
        {
            FromLocal = fromDate,
            ToLocal = toDate,
            BatchId = "B-001",
            Lotno = "LOT-123",
            PrintedBy = "Operator1"
        };

        var ds = new BatchReportDataSet();

        // Act
        var act = () =>
        {
            doc.Bind(ds, model);
            doc.CreateDocument();
        };

        // Assert
        act.Should().NotThrow();
        doc.DisplayName.Should().Be("Alarm Report");
        doc.Bands["IdentityHeader"].Should().NotBeNull();
    }

    [Fact]
    public void AuditReportDocument_BuildsAndBinds_WithFromAndToDates()
    {
        // Arrange
        var opts = new ReportingOptions
        {
            SiteName = "Test Site",
            EquipmentId = "EQ-100",
            MachineModel = "RC-500",
            SerialNumber = "SN-9999",
            SystemName = "CCS System",
            DateTimeFormat = "dd.MM.yyyy HH:mm:ss"
        };

        var doc = new AuditReportDocument(opts);

        var fromDate = new DateTime(2026, 11, 1, 9, 0, 0);
        var toDate = new DateTime(2026, 11, 6, 18, 0, 0);

        var model = new AuditReportModel
        {
            FromLocal = fromDate,
            ToLocal = toDate,
            PrintedBy = "Auditor1",
            Rows = new List<AuditRow>
            {
                new AuditRow
                {
                    DateText = "01.11.2026",
                    TimeText = "10:00:00",
                    Event = "Parameter Changed",
                    OldValue = "10",
                    NewValue = "20",
                    UserName = "Admin"
                }
            }
        };

        // Act
        var act = () =>
        {
            doc.Bind(model);
            doc.CreateDocument();
        };

        // Assert
        act.Should().NotThrow();
        doc.DisplayName.Should().Be("Audit Trail Report");
        doc.Bands["IdentityHeader"].Should().NotBeNull();
    }

    [Fact]
    public void AlarmReportDocument_ReportPrintTool_DoesNotThrow()
    {
        var opts = new ReportingOptions();
        var doc = new AlarmReportDocument(opts);
        var ds = new BatchReportDataSet();
        var model = new AlarmReportModel();
        doc.Bind(ds, model);
        using var tool = new DevExpress.XtraReports.UI.ReportPrintTool(doc);
        var ps = tool.PrintingSystem;
        ps.Should().NotBeNull();
        ps.SetCommandVisibility(new[] { DevExpress.XtraPrinting.PrintingSystemCommand.Open }, DevExpress.XtraPrinting.CommandVisibility.None);
        var form = tool.PreviewRibbonForm;
    }
}

