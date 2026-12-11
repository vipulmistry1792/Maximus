using System.Collections.Generic;
using Maximus.Reporting.Engine.Configuration;
using Maximus.Reporting.Engine.Models;

namespace Maximus.Reporting.Engine.Logbooks
{
    /// <summary>
    /// Built-in pharmaceutical GMP Logbook definitions and dynamic templates:
    /// Equipment Usage, Cleaning & Sanitization (Type A/B), Calibration/Maintenance, and Reason-for-Change.
    /// </summary>
    public static class LogbookPresetCatalog
    {
        public static IReadOnlyList<ReportCatalogEntry> GetCatalogEntries() => new[]
        {
            new ReportCatalogEntry
            {
                ReportKey = "LOGBOOK_EQUIP",
                DisplayName = "Equipment Usage Logbook",
                Category = "Logbook",
                ScopeMode = ReportScopeMode.LogbookInteractive,
                ListDataSourceKey = "Maximus_Primary",
                ListQuerySql = @"
SELECT Id, EquipmentCode, EntryTimestampUtc, BatchId, LotNo, ProductName, ActivityType, Status, Remarks, EnteredBy, VerifiedBy
FROM dbo.LogbookEntries
WHERE LogbookKey = 'LOGBOOK_EQUIP'
  AND (@machine IS NULL OR EquipmentCode = @machine)
  AND (@from IS NULL OR EntryTimestampUtc >= @from)
  AND (@to IS NULL OR EntryTimestampUtc <= @to)
ORDER BY EntryTimestampUtc DESC",
                DefaultTemplateKey = "TPL-LOGBOOK-EQUIP",
                RequireESignature = true,
                SortOrder = 20
            },
            new ReportCatalogEntry
            {
                ReportKey = "LOGBOOK_CLEANING",
                DisplayName = "Cleaning & Sanitization Logbook",
                Category = "Logbook",
                ScopeMode = ReportScopeMode.LogbookInteractive,
                ListDataSourceKey = "Maximus_Primary",
                ListQuerySql = @"
SELECT Id, EquipmentCode, EntryTimestampUtc, ProductName, ActivityType, Status, Remarks, EnteredBy, VerifiedBy
FROM dbo.LogbookEntries
WHERE LogbookKey = 'LOGBOOK_CLEANING'
  AND (@machine IS NULL OR EquipmentCode = @machine)
  AND (@from IS NULL OR EntryTimestampUtc >= @from)
  AND (@to IS NULL OR EntryTimestampUtc <= @to)
ORDER BY EntryTimestampUtc DESC",
                DefaultTemplateKey = "TPL-LOGBOOK-CLEANING",
                RequireESignature = true,
                SortOrder = 21
            },
            new ReportCatalogEntry
            {
                ReportKey = "LOGBOOK_CALIBRATION",
                DisplayName = "Calibration & Maintenance Logbook",
                Category = "Logbook",
                ScopeMode = ReportScopeMode.LogbookInteractive,
                ListDataSourceKey = "Maximus_Primary",
                ListQuerySql = @"
SELECT Id, EquipmentCode, EntryTimestampUtc, ActivityType, Status, Remarks, EnteredBy, VerifiedBy
FROM dbo.LogbookEntries
WHERE LogbookKey = 'LOGBOOK_CALIBRATION'
  AND (@machine IS NULL OR EquipmentCode = @machine)
ORDER BY EntryTimestampUtc DESC",
                DefaultTemplateKey = "TPL-LOGBOOK-CALIBRATION",
                RequireESignature = true,
                SortOrder = 22
            },
            new ReportCatalogEntry
            {
                ReportKey = "LOGBOOK_AUDIT_RFC",
                DisplayName = "Operator & Reason-for-Change Logbook",
                Category = "Logbook",
                ScopeMode = ReportScopeMode.TimeRangeScoped,
                ListDataSourceKey = "Maximus_Primary",
                ListQuerySql = @"
SELECT Id, UserName, Action, Reason, OldValue, NewValue, ElectronicSignature, TimestampUtc
FROM dbo.AuditHistory
WHERE (@from IS NULL OR TimestampUtc >= @from)
  AND (@to IS NULL OR TimestampUtc <= @to)
ORDER BY TimestampUtc DESC",
                DefaultTemplateKey = "TPL-LOGBOOK-RFC",
                RequireESignature = false,
                SortOrder = 23
            }
        };

        public static ReportTemplateModel CreateTemplateFor(string logbookKey)
        {
            var title = logbookKey.ToUpperInvariant() switch
            {
                "LOGBOOK_CLEANING" => "EQUIPMENT CLEANING & SANITIZATION LOGBOOK",
                "LOGBOOK_CALIBRATION" => "CALIBRATION & PREVENTIVE MAINTENANCE LOGBOOK",
                "LOGBOOK_AUDIT_RFC" => "OPERATOR & REASON FOR CHANGE LOGBOOK",
                _ => "EQUIPMENT USAGE LOGBOOK"
            };

            return new ReportTemplateModel
            {
                TemplateKey = $"TPL-{logbookKey}",
                Name = title,
                RecipeType = "Logbook",
                PageSize = "A4",
                Orientation = "Landscape",
                RequireSignOff = true,
                ShowEmptySections = true,
                Sections = new List<ReportTemplateSectionModel>
                {
                    new() { SectionKey = "Cover", Title = title, SectionType = "CoverPage", SortOrder = 1 },
                    new()
                    {
                        SectionKey = "Entries",
                        TableSource = "Entries",
                        Title = title,
                        SectionType = "DataTable",
                        SortOrder = 2,
                        Fields = new List<ReportTemplateFieldModel>
                        {
                            new() { SourceField = "EntryTimestampUtc", Label = "Date / Time (UTC)", SortOrder = 1, WidthPercentage = 16, FormatString = "dd-MMM-yyyy HH:mm" },
                            new() { SourceField = "EquipmentCode", Label = "Equipment", SortOrder = 2, WidthPercentage = 12 },
                            new() { SourceField = "BatchId", Label = "Batch / Ref", SortOrder = 3, WidthPercentage = 12 },
                            new() { SourceField = "ProductName", Label = "Product", SortOrder = 4, WidthPercentage = 14 },
                            new() { SourceField = "ActivityType", Label = "Activity", SortOrder = 5, WidthPercentage = 14 },
                            new() { SourceField = "Status", Label = "Status", SortOrder = 6, WidthPercentage = 10, OutOfSpecRule = "== FAILED" },
                            new() { SourceField = "EnteredBy", Label = "Performed By", SortOrder = 7, WidthPercentage = 11 },
                            new() { SourceField = "VerifiedBy", Label = "Verified By", SortOrder = 8, WidthPercentage = 11 }
                        }
                    },
                    new() { SectionKey = "Signatures", Title = "LOGBOOK REVIEW SIGNATURES", SectionType = "Signatures", SortOrder = 3 }
                }
            };
        }
    }
}
