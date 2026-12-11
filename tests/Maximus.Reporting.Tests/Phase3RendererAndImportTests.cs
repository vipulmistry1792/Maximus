using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading.Tasks;
using DevExpress.XtraReports.UI;
using FluentAssertions;
using Maximus.Reporting.Engine.Abstractions;
using Maximus.Reporting.Engine.Configuration;
using Maximus.Reporting.Engine.Data.Providers;
using Maximus.Reporting.Engine.Import;
using Maximus.Reporting.Engine.Models;
using Maximus.Reporting.Engine.Reports;
using Xunit;

namespace Maximus.Reporting.Tests;

public sealed class Phase3RendererAndImportTests
{
    [Fact]
    public void TokenResolver_And_FormulaEvaluator_BehaveCorrectly()
    {
        var cfg = new UnifiedReportingConfig { CompanyName = "Maximus Pharma", MachineCode = "CCS-720" };
        var payload = new UniversalReportPayload
        {
            ReportKey = "BATCH_BMR",
            BatchId = "B-2026-01",
            Raw = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
            {
                ["Product_Name"] = "Ibuprofen 400mg"
            }
        };

        TokenResolver.Resolve("Product: {Header.Product_Name} on {INI.MachineCode}", payload, cfg)
            .Should().Be("Product: Ibuprofen 400mg on CCS-720");
        TokenResolver.Resolve("Const:WO-74", payload, cfg).Should().Be("WO-74");

        FormulaAndRuleEvaluator.IsOutOfSpec(0.84, "< 0.90").Should().BeTrue();
        FormulaAndRuleEvaluator.IsOutOfSpec(0.95, "< 0.90").Should().BeFalse();
        FormulaAndRuleEvaluator.IsOutOfSpec(55.0, "BETWEEN 10 AND 50").Should().BeTrue();
        FormulaAndRuleEvaluator.IsOutOfSpec(25.0, "BETWEEN 10 AND 50").Should().BeFalse();
        FormulaAndRuleEvaluator.IsOutOfSpec("FAIL", "== FAIL").Should().BeTrue();

        var dt = new DataTable();
        dt.Columns.Add("Kwh", typeof(double));
        dt.Rows.Add(10.0);
        dt.Rows.Add(20.0);
        dt.Rows.Add(30.0);

        FormulaAndRuleEvaluator.ComputeAggregationText(dt, "Kwh", "Sum", "0.0").Should().Be("60.0");
        FormulaAndRuleEvaluator.ComputeAggregationText(dt, "Kwh", "Average", "0.0").Should().Be("20.0");
        FormulaAndRuleEvaluator.ComputeAggregationText(dt, "Kwh", "Min", "0.0").Should().Be("10.0");
        FormulaAndRuleEvaluator.ComputeAggregationText(dt, "Kwh", "Max", "0.0").Should().Be("30.0");
    }

    [Fact]
    public void UniversalDynamicReportDocument_ExportsPdfAndXlsx_FromCrossSectionTemplate()
    {
        var dt = new DataTable("EnergyShift");
        dt.Columns.Add("ShiftCode", typeof(string));
        dt.Columns.Add("MeterCode", typeof(string));
        dt.Columns.Add("ConsumptionKwh", typeof(double));
        dt.Columns.Add("AvgPf", typeof(double));
        dt.Rows.Add("S1", "MTR-01", 120.5, 0.96);
        dt.Rows.Add("S1", "MTR-02", 85.0, 0.82); // Out-of-spec PF < 0.90

        var template = new ReportTemplateModel
        {
            TemplateKey = "EMS-TEST",
            Name = "Shift Energy Report",
            PageSize = "A4",
            Orientation = "Landscape",
            RequireSignOff = true,
            Sections = new List<ReportTemplateSectionModel>
            {
                new() { SectionKey = "Cover", Title = "SHIFT ENERGY REPORT", SectionType = "CoverPage", SortOrder = 1 },
                new()
                {
                    SectionKey = "Summary",
                    Title = "KEY METRICS",
                    SectionType = "KeyValueGrid",
                    SortOrder = 2,
                    Fields = new List<ReportTemplateFieldModel>
                    {
                        new() { SourceField = "BatchId", Label = "Batch / Run", SortOrder = 1 },
                        new() { SourceField = "Const:Plant-A", Label = "Facility", SortOrder = 2 }
                    }
                },
                new()
                {
                    SectionKey = "EnergyShift",
                    TableSource = "EnergyShift",
                    Title = "SHIFT CONSUMPTION",
                    SectionType = "GroupTable",
                    SectionConfigJson = "{\"GroupBy\":\"ShiftCode\"}",
                    SortOrder = 3,
                    Fields = new List<ReportTemplateFieldModel>
                    {
                        new() { SourceField = "MeterCode", Label = "Meter", SortOrder = 1, WidthPercentage = 30 },
                        new() { SourceField = "ConsumptionKwh", Label = "Energy", Units = "kWh", SortOrder = 2, WidthPercentage = 35, Alignment = "Right", FormatString = "0.0", AggregationType = "Sum" },
                        new() { SourceField = "AvgPf", Label = "Power Factor", SortOrder = 3, WidthPercentage = 35, Alignment = "Right", FormatString = "0.00", AggregationType = "Average", OutOfSpecRule = "< 0.90" }
                    }
                },
                new()
                {
                    SectionKey = "Charts",
                    TableSource = "EnergyShift",
                    Title = "ENERGY CHART",
                    SectionType = "TrendCharts",
                    SortOrder = 4,
                    Charts = new List<ReportTemplateChartModel>
                    {
                        new()
                        {
                            Title = "kWh by Meter",
                            TableSource = "EnergyShift",
                            ArgumentField = "MeterCode",
                            Series = new List<ReportTemplateChartSeriesModel>
                            {
                                new() { SourceTag = "ConsumptionKwh", Title = "kWh", SeriesType = "Bar", ColorHex = "#2563EB" }
                            }
                        }
                    }
                },
                new() { SectionKey = "Signatures", Title = "SIGN-OFF", SectionType = "Signatures", SortOrder = 5 }
            }
        };

        var payload = new UniversalReportPayload
        {
            ReportKey = "EMS_SHIFT",
            DisplayTitle = "Shift Energy Report",
            BatchId = "RUN-2026-12-10",
            Machine = "FEEDER-MAIN",
            Template = template,
            DynamicTables = new Dictionary<string, DataTable>(StringComparer.OrdinalIgnoreCase)
            {
                ["EnergyShift"] = dt
            }
        };

        var factory = new UniversalReportFactory(new UnifiedReportingConfig());
        var report = factory.CreateReport(payload);

        var pdf = UniversalReportFactory.Export(report, "pdf");
        pdf.Bytes.Length.Should().BeGreaterThan(1000);
        Encoding.ASCII.GetString(pdf.Bytes, 0, 5).Should().Be("%PDF-");
        pdf.Sha256Hex.Should().HaveLength(64);

        var xlsx = UniversalReportFactory.Export(report, "xlsx");
        xlsx.Bytes.Length.Should().BeGreaterThan(500);
        xlsx.Bytes[0].Should().Be((byte)'P');
        xlsx.Bytes[1].Should().Be((byte)'K');
    }

    [Fact]
    public async Task TemplateImportService_ParsesExcelSample_AutoMapsColumns_AndSavesValidRepx()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "maximus_import_test_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        try
        {
            // Seed a target CSV schema file so SchemaAutoMapper can discover columns
            File.WriteAllText(Path.Combine(tempDir, "DataLog.csv"), "Date_DT,ROLLS_FORCE,ROLLS_SPEED\n");

            var reg = new DataSourceRegistry();
            reg.Register(new DataSourceDefinition
            {
                DataSourceKey = "LOCAL_CSV",
                ProviderType = DataSourceProviderType.CsvFolder,
                ConnectionString = tempDir
            });

            using var xlsxStream = BuildSampleExcelStream();
            var importer = new TemplateImportService(reg);

            var repxDir = Path.Combine(tempDir, "Templates");
            var res = await importer.ImportSampleAsync(
                xlsxStream,
                "Customer_BMR_Format.xlsx",
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                targetDataSourceKey: "LOCAL_CSV",
                targetTableName: "DataLog.csv",
                saveRepxDirectory: repxDir);

            res.Blueprint.Title.Should().Be("CUSTOMER BATCH REPORT");
            res.Blueprint.Orientation.Should().Be("Landscape");
            res.Blueprint.HeaderFields.Should().Contain(h => h.Label == "Batch No" && h.SampleValue == "B-77");
            res.Blueprint.Tables.Should().ContainSingle();
            var cols = res.Blueprint.Tables[0].Columns;
            cols.Should().HaveCount(3);
            cols[1].HeaderText.Should().Be("Roll Force");
            cols[1].Units.Should().Be("kN/cm");
            cols[1].MappedColumn.Should().Be("ROLLS_FORCE");
            cols[1].AggregationType.Should().Be("Average");

            res.DraftTemplate.Status.Should().Be("Draft");
            res.SavedRepxPath.Should().NotBeNullOrEmpty();
            File.Exists(res.SavedRepxPath!).Should().BeTrue();

            var loadedRepx = XtraReport.FromFile(res.SavedRepxPath!, true);
            loadedRepx.Should().NotBeNull();
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    private static MemoryStream BuildSampleExcelStream()
    {
        var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            AddEntry(zip, "[Content_Types].xml", @"<?xml version=""1.0"" encoding=""UTF-8""?>
<Types xmlns=""http://schemas.openxmlformats.org/package/2006/content-types"">
  <Default Extension=""rels"" ContentType=""application/vnd.openxmlformats-package.relationships+xml""/>
  <Default Extension=""xml"" ContentType=""application/xml""/>
  <Override PartName=""/xl/workbook.xml"" ContentType=""application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml""/>
  <Override PartName=""/xl/worksheets/sheet1.xml"" ContentType=""application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml""/>
</Types>");

            AddEntry(zip, "xl/workbook.xml", @"<?xml version=""1.0"" encoding=""UTF-8""?>
<workbook xmlns=""http://schemas.openxmlformats.org/spreadsheetml/2006/main"" xmlns:r=""http://schemas.openxmlformats.org/officeDocument/2006/relationships"">
  <sheets><sheet name=""Report"" sheetId=""1"" r:id=""rId1""/></sheets>
</workbook>");

            AddEntry(zip, "xl/_rels/workbook.xml.rels", @"<?xml version=""1.0"" encoding=""UTF-8""?>
<Relationships xmlns=""http://schemas.openxmlformats.org/package/2006/relationships"">
  <Relationship Id=""rId1"" Type=""http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet"" Target=""worksheets/sheet1.xml""/>
</Relationships>");

            AddEntry(zip, "xl/worksheets/sheet1.xml", @"<?xml version=""1.0"" encoding=""UTF-8""?>
<worksheet xmlns=""http://schemas.openxmlformats.org/spreadsheetml/2006/main"">
  <cols>
    <col min=""1"" max=""1"" width=""16""/>
    <col min=""2"" max=""2"" width=""18""/>
    <col min=""3"" max=""3"" width=""14""/>
  </cols>
  <sheetData>
    <row r=""1"">
      <c r=""A1"" t=""inlineStr""><is><t>CUSTOMER BATCH REPORT</t></is></c>
    </row>
    <row r=""2"">
      <c r=""A2"" t=""inlineStr""><is><t>Batch No:</t></is></c>
      <c r=""B2"" t=""inlineStr""><is><t>B-77</t></is></c>
    </row>
    <row r=""4"">
      <c r=""A4"" t=""inlineStr""><is><t>Date</t></is></c>
      <c r=""B4"" t=""inlineStr""><is><t>Roll Force (kN/cm)</t></is></c>
      <c r=""C4"" t=""inlineStr""><is><t>Speed (RPM)</t></is></c>
    </row>
    <row r=""5"">
      <c r=""A5"" t=""inlineStr""><is><t>2026-12-10</t></is></c>
      <c r=""B5""><v>12.5</v></c>
      <c r=""C5""><v>40</v></c>
    </row>
    <row r=""6"">
      <c r=""A6"" t=""inlineStr""><is><t>Average</t></is></c>
      <c r=""B6""><f>AVERAGE(B5:B5)</f></c>
      <c r=""C6""><f>SUM(C5:C5)</f></c>
    </row>
    <row r=""8"">
      <c r=""A8"" t=""inlineStr""><is><t>Checked By</t></is></c>
    </row>
  </sheetData>
  <pageSetup paperSize=""9"" orientation=""landscape""/>
</worksheet>");
        }
        ms.Position = 0;
        return ms;
    }

    private static void AddEntry(ZipArchive zip, string path, string content)
    {
        var entry = zip.CreateEntry(path);
        using var sw = new StreamWriter(entry.Open(), Encoding.UTF8);
        sw.Write(content);
    }
}
