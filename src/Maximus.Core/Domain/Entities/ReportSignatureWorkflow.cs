namespace Maximus.Core.Domain.Entities;

/// <summary>
/// Defines a required electronic signature stage for a ReportTemplate (21 CFR Part 11 / EU Annex 11).
/// Enables configurable N-tier sign-off workflows (e.g. Operator -> Supervisor -> QA Release).
/// </summary>
public class ReportSignatureWorkflow : EntityBase
{
    public long ReportTemplateId { get; set; }
    public ReportTemplate? ReportTemplate { get; set; }

    /// <summary>1-based sequence order (e.g. Step 1: Prepared By, Step 2: Checked By, Step 3: Approved By).</summary>
    public int StepNumber { get; set; } = 1;

    /// <summary>Required user role / group name, e.g. "Operator", "ProductionSupervisor", "QAManager".</summary>
    public string RoleName { get; set; } = "Operator";

    /// <summary>Display label on signature block, e.g. "Prepared & Executed By:", "Reviewed & Verified By:".</summary>
    public string Caption { get; set; } = "Checked By:";

    /// <summary>Regulatory meaning/reason of signature, e.g. "Review & Verification", "Approval for Release".</summary>
    public string DefaultMeaning { get; set; } = "Review & Verification";

    /// <summary>Whether this sign-off step is mandatory before a batch is marked non-draft/released.</summary>
    public bool IsMandatory { get; set; } = true;

    /// <summary>Column in Batch_Summary or BatchHistory storing the signed user name, e.g. "Checked_By", "Approved_By".</summary>
    public string TargetUserColumn { get; set; } = "Checked_By";

    /// <summary>Column in Batch_Summary or BatchHistory storing the sign date, e.g. "Checked_By_Date", "Approved_By_Date".</summary>
    public string TargetDateColumn { get; set; } = "Checked_By_Date";

    public bool IsActive { get; set; } = true;
}
