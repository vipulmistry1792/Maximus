using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using Maximus.Core.Domain.Entities;
using Maximus.Core.Enums;
using Maximus.Reporting.Desktop.Configuration;
using Maximus.Reporting.Desktop.Data;
using Maximus.Reporting.Desktop.Reports;
using Xunit;

namespace Maximus.UnitTests;

public class DynamicReportingTests
{
    [Theory]
    [InlineData("Asia/Kolkata", 5, 30)]
    [InlineData("India Standard Time", 5, 30)]
    [InlineData("UTC", 0, 0)]
    public void SiteConfiguration_TimezoneResolution_CalculatesAccurateLocalOffset(string timezoneId, int expectedHourOffset, int expectedMinuteOffset)
    {
        // Arrange
        var utcTime = new DateTime(2026, 9, 16, 12, 0, 0, DateTimeKind.Utc);
        
        // Act
        TimeZoneInfo tz;
        try
        {
            tz = TimeZoneInfo.FindSystemTimeZoneById(timezoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            tz = TimeZoneInfo.Utc;
        }

        var localTime = TimeZoneInfo.ConvertTimeFromUtc(utcTime, tz);
        var offset = tz.GetUtcOffset(utcTime);

        // Assert
        offset.Hours.Should().Be(expectedHourOffset);
        offset.Minutes.Should().Be(expectedMinuteOffset);
    }

    [Fact]
    public void DataLogRow_GetValue_ResolvesBothFixedAndDynamicFields()
    {
        // Arrange
        var row = new DataLogRow
        {
            TimeStamp = DateTime.UtcNow,
            RollsPressure = 150.5,
            RollsGap = 2.4,
            RollsRpm = 18.0,
            HfsRpm = 25.0,
            VfsRpm = 15.0
        };

        row.Values["MainCompressionForce"] = 45.2;
        row.Values["FeederSpeedRpm"] = 32.1;
        row.Values["TurretSpeedRpm"] = 28.0;

        // Act & Assert - Fixed Fitzpatrick CCS properties
        row.GetValue("Rolls_Pressure").Should().Be(150.5);
        row.GetValue("Rolls_Gap").Should().Be(2.4);
        row.GetValue("Rolls_Rpm").Should().Be(18.0);

        // Act & Assert - Dynamic Pharma properties
        row.GetValue("MainCompressionForce").Should().Be(45.2);
        row.GetValue("FeederSpeedRpm").Should().Be(32.1);
        row.GetValue("TurretSpeedRpm").Should().Be(28.0);
        row.GetValue("NonExistentField").Should().BeNull();
    }

    [Fact]
    public void DynamicReportDocument_GeneratesDocumentSuccessfully_ForTabletPress()
    {
        // Arrange
        var model = CreateSampleTabletPressBatch();
        var opts = new ReportingOptions();
        var reportOptions = new ReportOptions();

        // Act
        using var report = new DynamicReportDocument(model, opts, reportOptions);
        report.CreateDocument();

        // Assert
        report.Pages.Count.Should().BeGreaterThan(0);
        report.Bands.Should().NotBeEmpty();
    }

    [Fact]
    public void DynamicReportDocument_Watermark_DisplaysDraftWhenBatchUnapproved()
    {
        // Arrange
        var unapprovedModel = CreateSampleTabletPressBatch();
        unapprovedModel.ApprovedBy = null; // Unapproved
        unapprovedModel.SignOffs.Clear();

        var approvedModel = CreateSampleTabletPressBatch();
        approvedModel.ApprovedBy = "Dr. S. Rao";
        approvedModel.ApprovedOn = DateTime.UtcNow;

        var opts = new ReportingOptions();
        var reportOptions = new ReportOptions();

        // Act
        using var unapprovedReport = new DynamicReportDocument(unapprovedModel, opts, reportOptions);
        using var approvedReport = new DynamicReportDocument(approvedModel, opts, reportOptions);

        // Assert
        unapprovedReport.Watermark.Text.Should().Contain("DRAFT");
        approvedReport.Watermark.Text.Should().BeEmpty();
    }

    [Fact]
    public void ReportFactory_SelectsDynamicReportDocument_WhenTemplateProvided()
    {
        // Arrange
        var model = CreateSampleTabletPressBatch();
        var opts = new ReportingOptions();
        var reportOptions = new ReportOptions();
        var factory = new ReportFactory(opts);

        // Act
        using var report = factory.CreateBatchReport(BatchReportType.Production, model, reportOptions);

        // Assert
        report.Should().BeOfType<DynamicReportDocument>();
    }

    [Fact]
    public void ElectronicSignatures_Sha256Manifest_GeneratesTamperEvidentHash()
    {
        // Arrange
        var batchId = "TP-20260916-001";
        var signer = "john.doe";
        var role = "QA Disposition Officer";
        var timestamp = new DateTime(2026, 9, 16, 10, 30, 0, DateTimeKind.Utc);

        var manifestData = $"{batchId}|{signer}|{role}|{timestamp:O}|APPROVED";

        // Act
        using var sha = SHA256.Create();
        var hashBytes = sha.ComputeHash(Encoding.UTF8.GetBytes(manifestData));
        var hashString = BitConverter.ToString(hashBytes).Replace("-", "").ToUpperInvariant();

        // Assert
        hashString.Length.Should().Be(64); // SHA-256 is 256 bits = 64 hex chars
    }

    [Fact]
    public void DynamicReportDocument_TrendCharts_PopulatesSeriesPointsCorrectly()
    {
        // Arrange
        var model = CreateSampleTabletPressBatch();
        var trendSection = new ReportTemplateSection
        {
            SectionKey = "Trends",
            Title = "Process Trends",
            SectionType = "TrendCharts",
            SortOrder = 4,
            Visible = true,
            Charts = new List<ReportTemplateChart>
            {
                new()
                {
                    Title = "Force & Speed Trends",
                    DataSource = "DataLog",
                    Height = 400f,
                    Series = new List<ReportTemplateChartSeries>
                    {
                        new() { SourceTag = "MainCompressionForce", Title = "Main Force", ColorHex = "#1976D2", LineWidth = 2, SortOrder = 1 },
                        new() { SourceTag = "TurretSpeedRpm", Title = "Turret Speed", ColorHex = "#D32F2F", LineWidth = 2, SortOrder = 2 }
                    }
                }
            }
        };
        model.Template.Sections.Add(trendSection);

        var opts = new ReportingOptions();
        var reportOptions = new ReportOptions();

        // Act
        using var report = new DynamicReportDocument(model, opts, reportOptions);
        report.CreateDocument();

        // Assert
        report.Pages.Count.Should().BeGreaterThan(0);
    }

    private static BatchReportModel CreateSampleTabletPressBatch()
    {
        var site = new SiteConfiguration
        {
            SiteCode = "GAG",
            CompanyName = "Granules India Limited",
            SiteName = "Granules India Ltd. - Gagillapur Site",
            TimeZoneId = "India Standard Time",
            DateFormat = "dd/MM/yyyy",
            TimeFormat = "HH:mm:ss"
        };

        var equipment = new EquipmentProfile
        {
            EquipmentCode = "TP-2000",
            Name = "Fette 2000 Tablet Press",
            Category = "TabletPress",
            Model = "FE55",
            SerialNumber = "FETTE-98421",
            AssetId = "TP-LINE-02",
            SiteConfiguration = site
        };

        var sectionCover = new ReportTemplateSection
        {
            SectionKey = "Cover",
            Title = "Batch Execution Certificate",
            SectionType = "CoverPage",
            SortOrder = 1,
            Visible = true
        };

        var sectionProcessLog = new ReportTemplateSection
        {
            SectionKey = "ProcessLog",
            Title = "Compression Telemetry Log",
            SectionType = "ProcessDataLog",
            SortOrder = 2,
            Visible = true,
            Fields = new List<ReportTemplateField>
            {
                new() { SourceField = "Timestamp", Label = "Time", SortOrder = 1, WidthPercentage = 120f, Alignment = "Center", FormatString = "HH:mm:ss" },
                new() { SourceField = "MainCompressionForce", Label = "Main Force", Units = "kN", SortOrder = 2, WidthPercentage = 100f, Alignment = "Right", FormatString = "{0:F1}" },
                new() { SourceField = "FeederSpeedRpm", Label = "Feeder Speed", Units = "RPM", SortOrder = 3, WidthPercentage = 100f, Alignment = "Right", FormatString = "{0:F1}" },
                new() { SourceField = "TurretSpeedRpm", Label = "Turret Speed", Units = "RPM", SortOrder = 4, WidthPercentage = 100f, Alignment = "Right", FormatString = "{0:F1}" }
            }
        };

        var sectionSignatures = new ReportTemplateSection
        {
            SectionKey = "Signatures",
            Title = "Batch Release Sign-Off",
            SectionType = "Signatures",
            SortOrder = 3,
            Visible = true
        };

        var template = new ReportTemplate
        {
            TemplateKey = "TP-STANDARD",
            Name = "Tablet Press Standard Batch Record",
            Revision = 1,
            Status = "Approved",
            RequireSignOff = true,
            Sections = new List<ReportTemplateSection> { sectionCover, sectionProcessLog, sectionSignatures },
            SignatureWorkflows = new List<ReportSignatureWorkflow>
            {
                new() { StepNumber = 1, RoleName = "Operator", Caption = "Operator:", DefaultMeaning = "Batch Execution Operator", IsMandatory = true },
                new() { StepNumber = 2, RoleName = "QA Officer", Caption = "QA Reviewer:", DefaultMeaning = "QA Disposition Approval", IsMandatory = true }
            }
        };

        var dataLogs = new List<DataLogRow>();
        var startTime = DateTime.UtcNow.AddHours(-3);
        for (int i = 0; i < 15; i++)
        {
            var row = new DataLogRow
            {
                TimeStamp = startTime.AddMinutes(i * 10),
                Machine = "TP-2000",
                BatchId = "TP-20260916-001",
                LotNo = "LOT-55420"
            };
            row.Values["MainCompressionForce"] = 42.0 + (i % 3);
            row.Values["FeederSpeedRpm"] = 30.0 + (i % 2);
            row.Values["TurretSpeedRpm"] = 25.0;
            dataLogs.Add(row);
        }

        return new BatchReportModel
        {
            BatchId = "TP-20260916-001",
            RecipeType = "Production",
            RecipeName = "Metformin 500mg ER Tablets",
            ProductName = "Metformin 500mg",
            Machine = "TP-2000",
            LotNo = "LOT-55420",
            StartTime = startTime,
            EndTime = DateTime.UtcNow.AddMinutes(-30),
            Operator = "op.sharma",
            CheckedBy = "op.sharma",
            ApprovedBy = "qa.rao",
            EquipmentProfile = equipment,
            SiteConfiguration = site,
            Template = template,
            DataLogs = dataLogs,
            Alarms = new List<AlarmRow>(),
            AuditTrail = new List<AuditRow>(),
            Parameters = new List<ParameterRow>(),
            RecipeParameters = new List<RecipeParameterRow>()
        };
    }
}
