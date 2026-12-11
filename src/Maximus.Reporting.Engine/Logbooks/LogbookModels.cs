using System;

namespace Maximus.Reporting.Engine.Logbooks
{
    public sealed class LogbookEntryInput
    {
        public string LogbookKey { get; set; } = "LOGBOOK_EQUIP";
        public string? EquipmentCode { get; set; }
        public string? BatchId { get; set; }
        public string? LotNo { get; set; }
        public string? ProductName { get; set; }
        public string ActivityType { get; set; } = string.Empty;
        public string Status { get; set; } = "Completed";
        public string? DetailsJson { get; set; }
        public string? Remarks { get; set; }
        public string EnteredBy { get; set; } = string.Empty;
        public string EnteredMeaning { get; set; } = "Executed & Logged";
    }

    public sealed class LogbookEntryRecord
    {
        public long Id { get; set; }
        public string LogbookKey { get; set; } = string.Empty;
        public string? EquipmentCode { get; set; }
        public DateTimeOffset EntryTimestampUtc { get; set; } = DateTimeOffset.UtcNow;
        public string? BatchId { get; set; }
        public string? LotNo { get; set; }
        public string? ProductName { get; set; }
        public string ActivityType { get; set; } = string.Empty;
        public string Status { get; set; } = "Completed";
        public string? DetailsJson { get; set; }
        public string? Remarks { get; set; }
        public string EnteredBy { get; set; } = string.Empty;
        public string? EnteredMeaning { get; set; }
        public string? VerifiedBy { get; set; }
        public DateTimeOffset? VerifiedAtUtc { get; set; }
        public string SignatureHash { get; set; } = string.Empty;
        public string? PreviousHash { get; set; }
    }
}
