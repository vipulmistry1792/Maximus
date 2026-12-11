-- ============================================================================
-- 019_document_management_schema.sql
-- Controlled Documents, SOP Revisions, Retention & Access Audit
-- Guarded & idempotent for SQL Server
-- ============================================================================

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- 1. Controlled Document Repository (SOPs, Validation Protocols, Manuals)
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ControlledDocument' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.ControlledDocument (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ControlledDocument PRIMARY KEY,
        DocumentKey NVARCHAR(64) NOT NULL,
        Title NVARCHAR(256) NOT NULL,
        Category NVARCHAR(64) NOT NULL CONSTRAINT DF_ControlledDocument_Cat DEFAULT 'SOP', -- SOP | Validation | Manual | BMR_Spec | Certificate
        EquipmentCode NVARCHAR(64) NULL,
        Revision INT NOT NULL CONSTRAINT DF_ControlledDocument_Rev DEFAULT 1,
        Status NVARCHAR(32) NOT NULL CONSTRAINT DF_ControlledDocument_Status DEFAULT 'Draft', -- Draft | InReview | Effective | Superseded | Retired
        EffectiveFromUtc DATETIMEOFFSET NULL,
        RetentionYears INT NOT NULL CONSTRAINT DF_ControlledDocument_Retention DEFAULT 7,
        RetainUntilUtc DATETIMEOFFSET NULL,
        FileName NVARCHAR(256) NOT NULL,
        ContentType NVARCHAR(128) NOT NULL CONSTRAINT DF_ControlledDocument_CT DEFAULT 'application/pdf',
        FileBytes VARBINARY(MAX) NOT NULL,
        Sha256Hex NVARCHAR(64) NOT NULL,
        SiteConfigurationId BIGINT NULL,
        CreatedBy NVARCHAR(128) NOT NULL,
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_ControlledDocument_Created DEFAULT SYSDATETIMEOFFSET(),
        ApprovedBy NVARCHAR(128) NULL,
        ApprovedAtUtc DATETIMEOFFSET NULL
    );

    CREATE UNIQUE NONCLUSTERED INDEX UQ_ControlledDocument_Key_Rev
        ON dbo.ControlledDocument (DocumentKey, Revision);
    CREATE NONCLUSTERED INDEX IX_ControlledDocument_Equip_Status
        ON dbo.ControlledDocument (EquipmentCode, Status);
    PRINT 'Created table dbo.ControlledDocument';
END
GO

-- 2. Controlled Document Access Audit
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'DocumentAccessAudit' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.DocumentAccessAudit (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_DocumentAccessAudit PRIMARY KEY,
        DocumentId BIGINT NOT NULL CONSTRAINT FK_DocumentAccessAudit_Doc REFERENCES dbo.ControlledDocument(Id) ON DELETE NO ACTION,
        DocumentKey NVARCHAR(64) NOT NULL,
        Revision INT NOT NULL,
        UserName NVARCHAR(128) NOT NULL,
        Action NVARCHAR(32) NOT NULL, -- View | Download | Print | Approve
        AccessChannel NVARCHAR(32) NOT NULL CONSTRAINT DF_DocumentAccessAudit_Chan DEFAULT 'Web',
        AccessedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_DocumentAccessAudit_At DEFAULT SYSDATETIMEOFFSET()
    );

    CREATE NONCLUSTERED INDEX IX_DocumentAccessAudit_Doc_Time
        ON dbo.DocumentAccessAudit (DocumentKey, AccessedAtUtc DESC);
    PRINT 'Created table dbo.DocumentAccessAudit';
END
GO
