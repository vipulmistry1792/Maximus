using System;
using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using Maximus.Reporting.Engine.Documents;
using Maximus.Reporting.Engine.Mobile;
using Xunit;

namespace Maximus.Reporting.Tests;

public sealed class Phase8DocumentsAndMobilePwaTests
{
    [Fact]
    public void DocumentManagementService_ManagesRevisions_SupersedesOld_VerifiesSha256_AndAuditsAccess()
    {
        var svc = new DocumentManagementService();
        var v1Bytes = Encoding.UTF8.GetBytes("SOP Rev 1 Content");
        var v2Bytes = Encoding.UTF8.GetBytes("SOP Rev 2 Updated Content");

        var d1 = svc.CreateDraftRevision(new ControlledDocumentUpload
        {
            DocumentKey = "SOP-BLD-001",
            Title = "Blender Operation SOP",
            Category = "SOP",
            EquipmentCode = "BLENDER-01",
            RetentionYears = 10,
            FileName = "SOP-BLD-001_v1.pdf",
            FileBytes = v1Bytes,
            CreatedBy = "author1"
        });
        d1.Revision.Should().Be(1);
        d1.Status.Should().Be(DocumentLifecycleStatus.Draft);

        svc.ApproveAndMakeEffective("SOP-BLD-001", 1, "qa1");
        d1.Status.Should().Be(DocumentLifecycleStatus.Effective);
        d1.RetainUntilUtc.Should().NotBeNull();

        var d2 = svc.CreateDraftRevision(new ControlledDocumentUpload
        {
            DocumentKey = "SOP-BLD-001",
            Title = "Blender Operation SOP",
            Category = "SOP",
            EquipmentCode = "BLENDER-01",
            FileName = "SOP-BLD-001_v2.pdf",
            FileBytes = v2Bytes,
            CreatedBy = "author1"
        });
        d2.Revision.Should().Be(2);

        svc.ApproveAndMakeEffective("SOP-BLD-001", 2, "qa2");
        d1.Status.Should().Be(DocumentLifecycleStatus.Superseded);
        d2.Status.Should().Be(DocumentLifecycleStatus.Effective);

        // Equipment lookup returns only Effective revision
        var equipDocs = svc.LookupByEquipment("BLENDER-01");
        equipDocs.Should().ContainSingle(d => d.Revision == 2);

        // Verified download logs access audit
        var dl = svc.AccessVerifiedDocument("SOP-BLD-001", null, "op1", "Download", "Mobile");
        dl.FileBytes.Should().Equal(v2Bytes);
        svc.GetAccessAudit("SOP-BLD-001").Should().Contain(a => a.UserName == "op1" && a.AccessChannel == "Mobile");

        // Tamper detection
        d2.FileBytes[0] ^= 0xFF;
        Assert.Throws<InvalidOperationException>(() =>
            svc.AccessVerifiedDocument("SOP-BLD-001", 2, "op1", "Download", "Web"));
    }

    [Fact]
    public void MobileSecurityService_ValidatesTotpMfa_And_EncryptsReadOnlyOfflineCache()
    {
        var secret = MobileSecurityService.GenerateMfaSecret();
        var now = DateTimeOffset.UtcNow;
        var code = MobileSecurityService.ComputeTotpCode(secret, now);

        code.Should().HaveLength(6);
        MobileSecurityService.ValidateTotpCode(secret, code, now).Should().BeTrue();
        MobileSecurityService.ValidateTotpCode(secret, code, now.AddSeconds(25)).Should().BeTrue();
        MobileSecurityService.ValidateTotpCode(secret, "000000", now.AddHours(1)).Should().BeFalse();

        var masterKey = MobileSecurityService.GenerateMfaSecret(32);
        var pdfBytes = Encoding.ASCII.GetBytes("%PDF-1.4\nSample offline report\n");
        var env = MobileSecurityService.EncryptReadOnlyOfflinePayload(
            "BATCH_BMR|B-101",
            "MOBILE-DEV-01",
            pdfBytes,
            masterKey,
            TimeSpan.FromHours(4));

        env.ReadOnly.Should().BeTrue();
        var decrypted = MobileSecurityService.DecryptReadOnlyOfflinePayload(env, masterKey, DateTimeOffset.UtcNow);
        decrypted.Should().Equal(pdfBytes);

        // Expired envelope rejected
        Assert.Throws<InvalidOperationException>(() =>
            MobileSecurityService.DecryptReadOnlyOfflinePayload(env, masterKey, DateTimeOffset.UtcNow.AddHours(5)));

        // Tampered cipher rejected
        var bytes = Convert.FromBase64String(env.CipherBase64);
        bytes[0] ^= 0x01;
        env.CipherBase64 = Convert.ToBase64String(bytes);
        Assert.Throws<CryptographicException>(() =>
            MobileSecurityService.DecryptReadOnlyOfflinePayload(env, masterKey, DateTimeOffset.UtcNow));
    }
}
