using Maximus.Licensing;
using Maximus.Notifications;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Maximus.UnitTests;

public class LicenseServiceTests
{
    [Fact]
    public void MachineIdentity_Generates_CID_Prefix()
    {
        var cid = MachineIdentity.Current;
        cid.Should().NotBeNullOrWhiteSpace();
        cid.Should().StartWith("CID-");
    }

    [Fact]
    public void When_Enforce_Is_False_Service_Is_Always_Valid()
    {
        var opts = new LicensingOptions
        {
            Enforce = false,
            Machine = "TEST_MACHINE"
        };
        var hub = new NotificationHub();
        var svc = new LicenseService(opts, hub, new NullLicenseAuditSink(), NullLogger<LicenseService>.Instance);

        var result = svc.Refresh();

        result.IsValid.Should().BeTrue();
        result.Status.Should().Be(LicenseStatus.Valid);
        result.License?.Edition.Should().Be("Unenforced");
        svc.IsFeatureLicensed("AuditReports").Should().BeTrue();

        // EnsureValid should not throw
        var act = () => svc.EnsureValid();
        act.Should().NotThrow();
    }

    [Fact]
    public void When_Enforce_Is_True_And_File_Missing_EnsureValid_Throws()
    {
        var opts = new LicensingOptions
        {
            Enforce = true,
            Machine = "NON_EXISTENT_MACHINE",
            LicensePath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".lic")
        };
        var hub = new NotificationHub();
        Notification? received = null;
        hub.Published += n => received = n;

        var svc = new LicenseService(opts, hub, new NullLicenseAuditSink(), NullLogger<LicenseService>.Instance);

        var result = svc.Refresh();

        result.IsValid.Should().BeFalse();
        result.Status.Should().Be(LicenseStatus.Missing);
        received.Should().NotBeNull();
        received!.Severity.Should().Be(NotificationSeverity.Error);

        var act = () => svc.EnsureValid();
        act.Should().Throw<LicenseException>()
            .Where(e => e.Status == LicenseStatus.Missing);
    }

    [Fact]
    public void LicenseIssuer_WithVendorKey_ValidatesEndToEnd_AndDetectsTampering()
    {
        var privPath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "tools", "license", "keys", "ccs_license_private.pem"));
        if (!File.Exists(privPath)) return;

        var now = DateTimeOffset.UtcNow;
        var info = new LicenseInfo
        {
            MachineName = "MAXIMUS-TEST",
            MachineId = MachineIdentity.Current,
            Edition = "Enterprise",
            IssuedUtc = now,
            ExpiresUtc = now.AddDays(365),
            IssuedTo = "Maximus Test Customer",
            Features = new List<string> { "collection", "batch", "reporting", "energy" }
        };

        var licJson = LicenseIssuer.IssueSignedLicenseJson(info, File.ReadAllText(privPath));

        var valid = LicenseValidator.Validate(licJson, MachineIdentity.Current, now);
        valid.IsValid.Should().BeTrue();
        valid.License!.Edition.Should().Be("Enterprise");

        var wrongMachine = LicenseValidator.Validate(licJson, "CID-OTHER-00000000", now);
        wrongMachine.Status.Should().Be(LicenseStatus.WrongMachine);

        var expired = LicenseValidator.Validate(licJson, MachineIdentity.Current, now.AddDays(400));
        expired.Status.Should().Be(LicenseStatus.Expired);

        var tamperedJson = licJson.Replace("\"signature\": \"", "\"signature\": \"AAAA");
        var tampered = LicenseValidator.Validate(tamperedJson, MachineIdentity.Current, now);
        tampered.Status.Should().Be(LicenseStatus.Tampered);
    }

    [Fact]
    public void AttackerGeneratedKey_AlgorithmDowngrade_AndClockRollback_AreAllBlocked()
    {
        // 1. An attacker generates their own RSA-2048 key pair and tries to issue a license
        var (roguePriv, _) = LicenseIssuer.GenerateKeyPair();
        var now = DateTimeOffset.UtcNow;
        var rogueInfo = new LicenseInfo
        {
            MachineName = "ROGUE-PC",
            MachineId = MachineIdentity.Current,
            Edition = "Lifetime",
            IssuedUtc = now,
            ExpiresUtc = null,
            IssuedTo = "Unauthorized",
            KeyId = PublicKey.KeyId
        };
        var forgedLic = LicenseIssuer.IssueSignedLicenseJson(rogueInfo, roguePriv);
        var rogueRes = LicenseValidator.Validate(forgedLic, MachineIdentity.Current, now);
        rogueRes.IsValid.Should().BeFalse();
        rogueRes.Status.Should().Be(LicenseStatus.Tampered);

        // 2. Algorithm confusion attack
        var algAttack = forgedLic.Replace("\"RSA-SHA256\"", "\"none\"");
        var algRes = LicenseValidator.Validate(algAttack, MachineIdentity.Current, now);
        algRes.IsValid.Should().BeFalse();
        algRes.Status.Should().Be(LicenseStatus.Tampered);

        // 3. Monotonic clock rollback detection in LicenseService
        var privPath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "tools", "license", "keys", "ccs_license_private.pem"));
        if (!File.Exists(privPath)) return;

        var tempDir = Path.Combine(Path.GetTempPath(), "max_lic_test_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var licPath = Path.Combine(tempDir, "test.lic");
            var validLic = LicenseIssuer.IssueSignedLicenseJson(new LicenseInfo
            {
                MachineName = "TEST",
                MachineId = MachineIdentity.Current,
                Edition = "Trial",
                IssuedUtc = now,
                ExpiresUtc = now.AddDays(30)
            }, File.ReadAllText(privPath));
            File.WriteAllText(licPath, validLic);

            // Seed watermark 10 days into the future (simulating PC clock later rolled back by 10 days)
            var futureTicks = now.AddDays(10).UtcTicks.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var hmacKey = System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(PublicKey.Pem + "|" + MachineIdentity.Current));
            var hwmSig = Convert.ToHexString(
                System.Security.Cryptography.HMACSHA256.HashData(
                    hmacKey, System.Text.Encoding.UTF8.GetBytes(futureTicks)));
            File.WriteAllText(licPath + ".hwm", $"{futureTicks}:{hwmSig}");

            var svc = new LicenseService(
                new LicensingOptions { Enforce = true, Machine = "TEST", LicensePath = licPath },
                new NotificationHub(),
                new NullLicenseAuditSink(),
                NullLogger<LicenseService>.Instance);

            var rollbackResult = svc.Refresh();
            rollbackResult.IsValid.Should().BeFalse();
            rollbackResult.Status.Should().Be(LicenseStatus.Expired);
            rollbackResult.Reason.Should().Contain("rollback");
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }
}
