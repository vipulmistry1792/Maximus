namespace Maximus.Reporting.Desktop.Services;

/// <summary>The intent recorded with an electronic signature (21 CFR Part 11 §11.50).</summary>
public enum SignatureMeaning
{
    Reviewed,
    Approved,
    Printed,
    Exported,
}

/// <summary>
/// A captured electronic signature. This records the signer's declared identity, the
/// meaning of the signature and the reason, and is written into the hash-chained
/// AuditHistory. Binding the identity to a verified credential store (AD / the platform
/// user table) is a deployment integration point — see README "Identity binding".
/// </summary>
public sealed record ESignature(
    string UserName,
    SignatureMeaning Meaning,
    string Reason,
    string? Comment,
    DateTime SignedAtLocal)
{
    public string MeaningText => Meaning.ToString();

    /// <summary>Human-readable one-liner stored as the signature manifest string.</summary>
    public string Manifest =>
        $"{UserName} \u2014 {MeaningText} \u2014 {SignedAtLocal:dd-MMM-yyyy HH:mm:ss} \u2014 {Reason}";
}
