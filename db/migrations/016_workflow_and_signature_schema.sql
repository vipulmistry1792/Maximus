-- ============================================================================
-- 016_workflow_and_signature_schema.sql
-- Multi-Level Electronic Approval Workflows & Signature Audit Records
-- Guarded & idempotent for SQL Server
-- ============================================================================

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- 1. Approval Workflow Instance per Report Execution / Batch / Logbook Period
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ReportApprovalInstance' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.ReportApprovalInstance (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ReportApprovalInstance PRIMARY KEY,
        ReportKey NVARCHAR(64) NOT NULL,
        ScopeKey NVARCHAR(256) NOT NULL,
        TemplateKey NVARCHAR(64) NOT NULL,
        TemplateRevision INT NOT NULL CONSTRAINT DF_ReportApprovalInstance_Rev DEFAULT 1,
        CurrentStep INT NOT NULL CONSTRAINT DF_ReportApprovalInstance_Step DEFAULT 1,
        TotalSteps INT NOT NULL CONSTRAINT DF_ReportApprovalInstance_Total DEFAULT 2,
        Status NVARCHAR(32) NOT NULL CONSTRAINT DF_ReportApprovalInstance_Status DEFAULT 'Pending', -- Pending | InReview | Approved | Rejected
        IsLocked BIT NOT NULL CONSTRAINT DF_ReportApprovalInstance_Locked DEFAULT 0,
        PayloadSha256 NVARCHAR(64) NULL,
        SiteConfigurationId BIGINT NULL,
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_ReportApprovalInstance_Created DEFAULT SYSDATETIMEOFFSET(),
        CreatedBy NVARCHAR(128) NULL,
        CompletedAtUtc DATETIMEOFFSET NULL
    );

    CREATE UNIQUE NONCLUSTERED INDEX UQ_ReportApprovalInstance_Scope
        ON dbo.ReportApprovalInstance (ReportKey, ScopeKey);
    CREATE NONCLUSTERED INDEX IX_ReportApprovalInstance_Status
        ON dbo.ReportApprovalInstance (Status, CreatedAtUtc DESC);
    PRINT 'Created table dbo.ReportApprovalInstance';
END
GO

-- 2. Individual Electronic Signature Records (21 CFR Part 11 §11.50 / §11.200)
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ReportSignatureRecord' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.ReportSignatureRecord (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ReportSignatureRecord PRIMARY KEY,
        ApprovalInstanceId BIGINT NOT NULL CONSTRAINT FK_ReportSignatureRecord_Instance REFERENCES dbo.ReportApprovalInstance(Id) ON DELETE NO ACTION,
        StepNumber INT NOT NULL,
        RoleName NVARCHAR(64) NOT NULL,
        Decision NVARCHAR(32) NOT NULL CONSTRAINT DF_ReportSignatureRecord_Decision DEFAULT 'Signed', -- Signed | Rejected
        SignedByUser NVARCHAR(128) NOT NULL,
        SignedByFullName NVARCHAR(256) NULL,
        SignatureMeaning NVARCHAR(128) NOT NULL,
        ReasonForSigning NVARCHAR(512) NOT NULL,
        AuthMethod NVARCHAR(32) NOT NULL CONSTRAINT DF_ReportSignatureRecord_Auth DEFAULT 'Password',
        RecordSha256 NVARCHAR(64) NOT NULL,
        SignatureHash NVARCHAR(64) NOT NULL,
        PreviousHash NVARCHAR(64) NULL,
        SignedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_ReportSignatureRecord_SignedAt DEFAULT SYSDATETIMEOFFSET()
    );

    CREATE UNIQUE NONCLUSTERED INDEX UQ_ReportSignatureRecord_Step
        ON dbo.ReportSignatureRecord (ApprovalInstanceId, StepNumber);
    CREATE NONCLUSTERED INDEX IX_ReportSignatureRecord_User_Time
        ON dbo.ReportSignatureRecord (SignedByUser, SignedAtUtc DESC);
    PRINT 'Created table dbo.ReportSignatureRecord';
END
GO
