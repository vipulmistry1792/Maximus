using Maximus.Licensing;

// Maximus License Generator (.lic) — issues RSA-SHA256 signed, machine-bound licenses
// directly compatible with Maximus.Worker and Maximus.ConfigUI.
//
// CLI usage:
//   MaximusLicenseGen machine-id
//   MaximusLicenseGen issue --machine <Name> --machine-id <CID-...> [--edition Trial|1Year|Enterprise|Lifetime]
//                           [--days <N>] [--issued-to "<Customer>"] [--features "collection,batch,reporting,energy"]
//                           [--key <private.pem>] [--out <output.lic>]
//   MaximusLicenseGen show <file.lic>
//   MaximusLicenseGen verify <file.lic> [--machine-id <CID-...>]
//   MaximusLicenseGen init-keys [--out <dir>]

if (args.Length == 0)
{
    return RunInteractiveMenu();
}

try
{
    switch (args[0].ToLowerInvariant())
    {
        case "machine-id":
        case "hostid":
            Console.WriteLine(MachineIdentity.Current);
            return 0;

        case "init-keys":
            return InitKeys(Opt(args, "--out") ?? "keys");

        case "issue":
            return IssueCli(args);

        case "show":
            if (args.Length < 2) throw new ArgumentException("Usage: MaximusLicenseGen show <file.lic>");
            return Show(args[1]);

        case "verify":
            if (args.Length < 2) throw new ArgumentException("Usage: MaximusLicenseGen verify <file.lic> [--machine-id <CID-...>]");
            return Verify(args[1], Opt(args, "--machine-id"));

        default:
            PrintHelp();
            return 1;
    }
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Error: {ex.Message}");
    return 1;
}

static string? Opt(string[] a, string name)
{
    var i = Array.IndexOf(a, name);
    return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
}

static string? FindDefaultPrivateKey()
{
    string? dir = AppContext.BaseDirectory;
    for (int i = 0; i < 8 && dir != null; i++)
    {
        var candidate = Path.Combine(dir, "tools", "license", "keys", "ccs_license_private.pem");
        if (File.Exists(candidate)) return candidate;
        var direct = Path.Combine(dir, "keys", "ccs_license_private.pem");
        if (File.Exists(direct)) return direct;
        dir = Directory.GetParent(dir)?.FullName;
    }
    var cwdCandidate = Path.Combine(Environment.CurrentDirectory, "tools", "license", "keys", "ccs_license_private.pem");
    return File.Exists(cwdCandidate) ? cwdCandidate : null;
}

static int InitKeys(string outDir)
{
    Directory.CreateDirectory(outDir);
    var privPath = Path.Combine(outDir, "ccs_license_private.pem");
    var pubPath = Path.Combine(outDir, "ccs_license_public.pem");
    if (File.Exists(privPath))
    {
        Console.Error.WriteLine($"Refusing to overwrite existing private key at {privPath}");
        return 1;
    }
    var (priv, pub) = LicenseIssuer.GenerateKeyPair();
    File.WriteAllText(privPath, priv);
    File.WriteAllText(pubPath, pub);
    Console.WriteLine($"Generated RSA-2048 key pair:\n  Private (KEEP SECRET): {Path.GetFullPath(privPath)}\n  Public (embed in Maximus.Licensing/PublicKey.cs): {Path.GetFullPath(pubPath)}");
    return 0;
}

static int IssueCli(string[] a)
{
    var machine = Opt(a, "--machine") ?? Environment.MachineName;
    var machineId = Opt(a, "--machine-id") ?? MachineIdentity.Current;
    var edition = Opt(a, "--edition") ?? "1Year";
    var daysStr = Opt(a, "--days");
    var issuedTo = Opt(a, "--issued-to") ?? "Licensed Customer";
    var featuresCsv = Opt(a, "--features") ?? "collection,batch,reporting,energy";
    var keyPath = Opt(a, "--key") ?? FindDefaultPrivateKey()
        ?? throw new ArgumentException("Private key not found. Specify --key <private.pem>.");
    var outPath = Opt(a, "--out") ?? $"{machine}.lic";

    int? days = null;
    if (!string.IsNullOrWhiteSpace(daysStr) && int.TryParse(daysStr, out var d))
        days = d;
    else
        days = edition.ToLowerInvariant() switch
        {
            "trial" => 30,
            "lifetime" => null,
            _ => 365
        };

    var now = DateTimeOffset.UtcNow;
    var info = new LicenseInfo
    {
        MachineName = machine.Trim(),
        MachineId = machineId.Trim(),
        Edition = edition.Trim(),
        IssuedUtc = now,
        ExpiresUtc = days.HasValue ? now.AddDays(days.Value) : null,
        IssuedTo = issuedTo.Trim(),
        Features = featuresCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(),
        KeyId = PublicKey.KeyId
    };

    var json = LicenseIssuer.IssueSignedLicenseJson(info, File.ReadAllText(keyPath));
    var fullOut = Path.GetFullPath(outPath);
    Directory.CreateDirectory(Path.GetDirectoryName(fullOut)!);
    File.WriteAllText(fullOut, json);

    Console.WriteLine($"License issued -> {fullOut}");
    PrintLicense(info);
    return 0;
}

static int Show(string path)
{
    var json = File.ReadAllText(path);
    if (!LicenseIssuer.TryParsePayload(json, out var info, out var err) || info is null)
    {
        Console.Error.WriteLine($"Invalid license file: {err}");
        return 1;
    }
    PrintLicense(info);
    return 0;
}

static int Verify(string path, string? machineId)
{
    var json = File.ReadAllText(path);
    var res = LicenseValidator.Validate(json, string.IsNullOrWhiteSpace(machineId) ? MachineIdentity.Current : machineId.Trim(), DateTimeOffset.UtcNow);
    if (res.License != null) PrintLicense(res.License);
    Console.WriteLine(res.IsValid
        ? $"VALIDATION PASSED ({res.Status})"
        : $"VALIDATION FAILED — {res.Status}: {res.Reason}");
    return res.IsValid ? 0 : 1;
}

static int RunInteractiveMenu()
{
    Console.WriteLine("============================================================");
    Console.WriteLine("  Maximus — Accelerating smart business decisions");
    Console.WriteLine("  License Generator (.lic)");
    Console.WriteLine("============================================================");
    Console.WriteLine($"  This PC Machine ID : {MachineIdentity.Current}");
    Console.WriteLine("  1) Issue new .lic license file");
    Console.WriteLine("  2) Inspect an existing .lic file");
    Console.WriteLine("  3) Verify a .lic file against this/target Machine ID");
    Console.WriteLine("  4) Generate fresh RSA-2048 key pair (init-keys)");
    Console.WriteLine("  0) Exit");
    Console.Write("\nSelect option [1]: ");
    var choice = (Console.ReadLine() ?? "").Trim();
    if (string.IsNullOrEmpty(choice)) choice = "1";

    try
    {
        switch (choice)
        {
            case "1":
                Console.Write($"Machine Name [{Environment.MachineName}]: ");
                var mName = Console.ReadLine()?.Trim();
                if (string.IsNullOrEmpty(mName)) mName = Environment.MachineName;

                Console.Write($"Target Machine ID [{MachineIdentity.Current}]: ");
                var mId = Console.ReadLine()?.Trim();
                if (string.IsNullOrEmpty(mId)) mId = MachineIdentity.Current;

                Console.Write("Edition (Trial / 1Year / Enterprise / Lifetime) [1Year]: ");
                var ed = Console.ReadLine()?.Trim();
                if (string.IsNullOrEmpty(ed)) ed = "1Year";

                Console.Write("Issued To [Customer Plant]: ");
                var issuedTo = Console.ReadLine()?.Trim();
                if (string.IsNullOrEmpty(issuedTo)) issuedTo = "Customer Plant";

                Console.Write("Features (comma-separated) [collection,batch,reporting,energy]: ");
                var feats = Console.ReadLine()?.Trim();
                if (string.IsNullOrEmpty(feats)) feats = "collection,batch,reporting,energy";

                var defKey = FindDefaultPrivateKey();
                Console.Write($"Private Key PEM path [{defKey ?? "private.pem"}]: ");
                var kPath = Console.ReadLine()?.Trim();
                if (string.IsNullOrEmpty(kPath)) kPath = defKey ?? "private.pem";

                var defOut = $"{mName}.lic";
                Console.Write($"Output .lic path [{defOut}]: ");
                var oPath = Console.ReadLine()?.Trim();
                if (string.IsNullOrEmpty(oPath)) oPath = defOut;

                return IssueCli(new[]
                {
                    "issue",
                    "--machine", mName,
                    "--machine-id", mId,
                    "--edition", ed,
                    "--issued-to", issuedTo,
                    "--features", feats,
                    "--key", kPath,
                    "--out", oPath
                });

            case "2":
                Console.Write("Path to .lic file: ");
                return Show(Console.ReadLine()?.Trim() ?? "");

            case "3":
                Console.Write("Path to .lic file: ");
                var vp = Console.ReadLine()?.Trim() ?? "";
                Console.Write($"Machine ID to verify [{MachineIdentity.Current}]: ");
                var vid = Console.ReadLine()?.Trim();
                return Verify(vp, vid);

            case "4":
                Console.Write("Output directory [keys]: ");
                var kdir = Console.ReadLine()?.Trim();
                return InitKeys(string.IsNullOrEmpty(kdir) ? "keys" : kdir);

            case "0":
                return 0;

            default:
                Console.WriteLine("Unknown selection.");
                return 1;
        }
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"Error: {ex.Message}");
        return 1;
    }
}

static void PrintLicense(LicenseInfo l)
{
    Console.WriteLine("  ------------------------------------------------------------");
    Console.WriteLine($"  Machine Name : {l.MachineName}");
    Console.WriteLine($"  Machine ID   : {l.MachineId}");
    Console.WriteLine($"  Edition      : {l.Edition}");
    Console.WriteLine($"  License Key  : {l.LicenseKey}");
    Console.WriteLine($"  Key ID       : {l.KeyId}");
    Console.WriteLine($"  Issued UTC   : {l.IssuedUtc:yyyy-MM-dd HH:mm:ss}Z");
    Console.WriteLine($"  Expires UTC  : {(l.ExpiresUtc.HasValue ? l.ExpiresUtc.Value.ToString("yyyy-MM-dd HH:mm:ss") + "Z" : "Never (Lifetime)")}");
    Console.WriteLine($"  Issued To    : {l.IssuedTo}");
    Console.WriteLine($"  Features     : {string.Join(", ", l.Features)}");
    Console.WriteLine("  ------------------------------------------------------------");
}

static void PrintHelp() => Console.WriteLine(
    "Maximus License Generator\n" +
    "  MaximusLicenseGen                 (interactive menu)\n" +
    "  MaximusLicenseGen machine-id\n" +
    "  MaximusLicenseGen issue --machine <Name> --machine-id <CID-...> [--edition Trial|1Year|Enterprise|Lifetime] [--days N] [--issued-to \"...\"] [--features \"collection,batch,reporting,energy\"] [--key private.pem] [--out out.lic]\n" +
    "  MaximusLicenseGen show <file.lic>\n" +
    "  MaximusLicenseGen verify <file.lic> [--machine-id <CID-...>]\n" +
    "  MaximusLicenseGen init-keys [--out keys]");
