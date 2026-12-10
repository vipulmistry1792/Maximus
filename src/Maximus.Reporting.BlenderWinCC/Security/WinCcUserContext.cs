using System;

namespace Maximus.Reporting.BlenderWinCC.Security
{
    /// <summary>
    /// Everything the report control needs to know about "who is looking at the
    /// screen right now" in WinCC terms. Populated by the WinCC picture via
    /// scripting — typically by binding these properties to the built-in tags
    /// <c>@CurrentUserName</c> / <c>@CurrentUser</c> (and a small script that
    /// derives the group id from <c>HMIRuntime.Tags</c>).
    ///
    /// <para>Nothing in this class talks to WinCC directly. The point is that
    /// the DLL stays free of the Siemens WinCC runtime references (which are
    /// not redistributable), and the picture author decides which tags feed
    /// what.</para>
    /// </summary>
    public sealed class WinCcUserContext
    {
        /// <summary>Current WinCC operator (from <c>@CurrentUser</c>).</summary>
        public string UserName { get; set; } = string.Empty;

        /// <summary>Master switch — when false, Checked-By / Approved-By buttons
        /// are always disabled and no sign-off can happen.</summary>
        public bool ESignatureEnabled { get; set; }

        /// <summary>The WinCC group id the current operator belongs to.</summary>
        public int CurrentUserGroupId { get; set; }

        /// <summary>Only this group id may press "Checked By".</summary>
        public int CheckedByGroupId { get; set; }

        /// <summary>Only this group id may press "Approved By". Must differ
        /// from <see cref="CheckedByGroupId"/> in a compliant setup.</summary>
        public int ApprovedByGroupId { get; set; }

        public bool CanCheck => ESignatureEnabled && CurrentUserGroupId == CheckedByGroupId && CheckedByGroupId != 0;
        public bool CanApprove => ESignatureEnabled && CurrentUserGroupId == ApprovedByGroupId && ApprovedByGroupId != 0;


        // ─────────────────────────────────────────────
        // Report permissions supplied by WinCC
        // ─────────────────────────────────────────────

        /// <summary>
        /// WinCC right: operator may access Batch Reports.
        /// </summary>
        public bool BatchEnabled { get; set; }

        /// <summary>
        /// WinCC right: operator may access Alarm Reports.
        /// </summary>
        public bool AlarmEnabled { get; set; }

        /// <summary>
        /// WinCC right: operator may access Audit Reports.
        /// </summary>
        public bool AuditEnabled { get; set; }


        // ============================================================
        // BATCH REPORT RIGHTS
        // ============================================================

        /// <summary>
        /// WinCC permission for Batch -> Preview.
        /// </summary>
        public bool BatchPreviewRight { get; set; }

        /// <summary>
        /// WinCC permission for Batch -> Print.
        /// </summary>
        public bool BatchPrintRight { get; set; }

        /// <summary>
        /// WinCC permission for Batch -> Export.
        /// </summary>
        public bool BatchExportRight { get; set; }


        // ============================================================
        // ALARM REPORT RIGHTS
        // ============================================================

        /// <summary>
        /// WinCC permission for Alarm -> Preview.
        /// </summary>
        public bool AlarmPreviewRight { get; set; }

        /// <summary>
        /// WinCC permission for Alarm -> Print.
        /// </summary>
        public bool AlarmPrintRight { get; set; }

        /// <summary>
        /// WinCC permission for Alarm -> Export.
        /// </summary>
        public bool AlarmExportRight { get; set; }


        // ============================================================
        // AUDIT REPORT RIGHTS
        // ============================================================

        /// <summary>
        /// WinCC permission for Audit -> Preview.
        /// </summary>
        public bool AuditPreviewRight { get; set; }

        /// <summary>
        /// WinCC permission for Audit -> Print.
        /// </summary>
        public bool AuditPrintRight { get; set; }

        /// <summary>
        /// WinCC permission for Audit -> Export.
        /// </summary>
        public bool AuditExportRight { get; set; }


        public bool HasIdentity => !string.IsNullOrWhiteSpace(UserName);
    }
}
