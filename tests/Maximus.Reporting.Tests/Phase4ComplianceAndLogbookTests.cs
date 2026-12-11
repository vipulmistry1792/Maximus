using System;
using System.Collections.Generic;
using System.Data;
using System.Text;
using FluentAssertions;
using Maximus.Reporting.Engine.Compliance;
using Maximus.Reporting.Engine.Configuration;
using Maximus.Reporting.Engine.Logbooks;
using Maximus.Reporting.Engine.Models;
using Maximus.Reporting.Engine.Reports;
using Xunit;

namespace Maximus.Reporting.Tests;

public sealed class Phase4ComplianceAndLogbookTests
{
    [Fact]
    public void AuditChainService_DetectsTamperingAndValidatesIntactChain()
    {
        var t0 = DateTimeOffset.UtcNow.AddMinutes(-5);
        var r1 = new AuditChainRecord
        {
            Id = 1,
            UserName = "operator1",
            Action = "StartBatch",
            NewValue = "B-100",
            ElectronicSignature = "Batch Execution",
            TimestampUtc = t0,
            PreviousHash = null
        };
        r1.SignatureHash = AuditChainService.ComputeHash(r1);

        var r2 = new AuditChainRecord
        {
            Id = 2,
            UserName = "supervisor1",
            Action = "CheckBatch",
            OldValue = "Pending",
            NewValue = "Checked",
            Reason = "Routine review",
            ElectronicSignature = "Review & Verification",
            TimestampUtc = t0.AddMinutes(2),
            PreviousHash = r1.SignatureHash
        };
        r2.SignatureHash = AuditChainService.ComputeHash(r2);

        AuditChainService.VerifyChain(new[] { r1, r2 }).IsValid.Should().BeTrue();

        // Simulate tampering on record 1
        r1.NewValue = "B-999";
        var tampered = AuditChainService.VerifyChain(new[] { r1, r2 });
        tampered.IsValid.Should().BeFalse();
        tampered.FirstBrokenRecordId.Should().Be(1);
    }

    [Fact]
    public void SignatureAndSnapshotService_EnforcesOrder_SeparationOfDuties_AndImmutability()
    {
        var svc = new SignatureAndSnapshotService();

        // Out-of-order step 2 rejected
        Assert.Throws<InvalidOperationException>(() => svc.ApplySignature(new SignatureRequest
        {
            ReportKey = "BATCH_BMR",
            ScopeKey = "B-500|L-1",
            TemplateKey = "CCS-STD",
            StepNumber = 2,
            RoleName = "QAManager",
            SignedByUser = "qa1",
            SignatureMeaning = "QA Release",
            ReasonForSigning = "Batch review"
        }, totalSteps: 2));

        // Step 1 succeeds
        var s1 = svc.ApplySignature(new SignatureRequest
        {
            ReportKey = "BATCH_BMR",
            ScopeKey = "B-500|L-1",
            TemplateKey = "CCS-STD",
            StepNumber = 1,
            RoleName = "Supervisor",
            SignedByUser = "sup1",
            SignatureMeaning = "Production Review",
            ReasonForSigning = "All parameters in spec"
        }, totalSteps: 2);
        s1.StepNumber.Should().Be(1);

        // Same user cannot sign Step 2 (separation of duties)
        Assert.Throws<InvalidOperationException>(() => svc.ApplySignature(new SignatureRequest
        {
            ReportKey = "BATCH_BMR",
            ScopeKey = "B-500|L-1",
            TemplateKey = "CCS-STD",
            StepNumber = 2,
            RoleName = "QAManager",
            SignedByUser = "sup1",
            SignatureMeaning = "QA Release",
            ReasonForSigning = "Self approval"
        }, totalSteps: 2));

        // Independent QA signs Step 2 -> Approved & Locked
        var s2 = svc.ApplySignature(new SignatureRequest
        {
            ReportKey = "BATCH_BMR",
            ScopeKey = "B-500|L-1",
            TemplateKey = "CCS-STD",
            StepNumber = 2,
            RoleName = "QAManager",
            SignedByUser = "qa1",
            SignatureMeaning = "QA Release",
            ReasonForSigning = "Approved for release"
        }, totalSteps: 2);
        s2.PreviousHash.Should().Be(s1.SignatureHash);

        var state = svc.GetOrCreateState("BATCH_BMR", "B-500|L-1", "CCS-STD", 1, 2);
        state.Status.Should().Be("Approved");
        state.IsLocked.Should().BeTrue();

        // Cannot re-sign once approved & immutable
        Assert.Throws<InvalidOperationException>(() => svc.ApplySignature(new SignatureRequest
        {
            ReportKey = "BATCH_BMR",
            ScopeKey = "B-500|L-1",
            TemplateKey = "CCS-STD",
            StepNumber = 2,
            RoleName = "QAManager",
            SignedByUser = "qa2",
            SignatureMeaning = "Re-sign",
            ReasonForSigning = "Attempt overwrite"
        }, totalSteps: 2));

        // Lock immutable PDF/A snapshot
        var doc = new UniversalReportFactory(new UnifiedReportingConfig()).CreateReport(new UniversalReportPayload
        {
            ReportKey = "BATCH_BMR",
            DisplayTitle = "Approved Batch Report",
            BatchId = "B-500",
            ApprovedBy = "qa1"
        });

        var snap = svc.LockApprovedSnapshot("BATCH_BMR", "B-500|L-1", "CCS-STD", 1, doc, "qa1", "QA Release");
        Encoding.ASCII.GetString(snap.ContentBytes, 0, 5).Should().Be("%PDF-");
        SignatureAndSnapshotService.VerifySnapshotIntegrity(snap).Should().BeTrue();

        // Re-locking same scope throws
        Assert.Throws<InvalidOperationException>(() =>
            svc.LockApprovedSnapshot("BATCH_BMR", "B-500|L-1", "CCS-STD", 1, doc, "qa1", "Overwrite"));
    }

    [Fact]
    public void LogbookService_And_Presets_BuildChainedEntries_And_RenderPdf()
    {
        var e1 = LogbookService.BuildChainedEntry(new LogbookEntryInput
        {
            LogbookKey = "LOGBOOK_CLEANING",
            EquipmentCode = "BLENDER-01",
            ActivityType = "Type A Cleaning",
            Status = "Completed",
            EnteredBy = "op1",
            Remarks = "Swab test passed"
        }, previousHash: null, id: 1);

        var e2 = LogbookService.BuildChainedEntry(new LogbookEntryInput
        {
            LogbookKey = "LOGBOOK_CLEANING",
            EquipmentCode = "BLENDER-01",
            ActivityType = "Sanitization",
            Status = "Completed",
            EnteredBy = "op2"
        }, previousHash: e1.SignatureHash, id: 2);

        LogbookService.VerifyChain(new[] { e1, e2 }).IsValid.Should().BeTrue();

        var dt = new DataTable("Entries");
        dt.Columns.Add("EntryTimestampUtc", typeof(DateTimeOffset));
        dt.Columns.Add("EquipmentCode", typeof(string));
        dt.Columns.Add("BatchId", typeof(string));
        dt.Columns.Add("ProductName", typeof(string));
        dt.Columns.Add("ActivityType", typeof(string));
        dt.Columns.Add("Status", typeof(string));
        dt.Columns.Add("EnteredBy", typeof(string));
        dt.Columns.Add("VerifiedBy", typeof(string));
        dt.Rows.Add(e1.EntryTimestampUtc, e1.EquipmentCode, "B-1", "Prod-A", e1.ActivityType, e1.Status, e1.EnteredBy, "qa1");

        var tpl = LogbookPresetCatalog.CreateTemplateFor("LOGBOOK_CLEANING");
        var doc = new UniversalReportFactory(new UnifiedReportingConfig()).CreateReport(new UniversalReportPayload
        {
            ReportKey = "LOGBOOK_CLEANING",
            DisplayTitle = tpl.Name,
            Template = tpl,
            ApprovedBy = "qa1",
            DynamicTables = new Dictionary<string, DataTable>(StringComparer.OrdinalIgnoreCase) { ["Entries"] = dt }
        });

        var pdf = UniversalReportFactory.Export(doc, "pdf");
        Encoding.ASCII.GetString(pdf.Bytes, 0, 5).Should().Be("%PDF-");
    }
}
