-- ============================================================================
-- 015_security_and_compliance_schema.sql
-- 21 CFR Part 11 / EU Annex 11 / GAMP 5 Immutable Snapshots & Validation Evidence
-- Guarded & idempotent for SQL Server
-- ============================================================================

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- 1. Immutable Approved Report Snapshots (PDF/A + DataSet XML + SHA-256 Integrity)
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ReportApprovedSnapshot' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.ReportApprovedSnapshot (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ReportApprovedSnapshot PRIMARY KEY,
        ReportKey NVARCHAR(64) NOT NULL,
        ScopeKey NVARCHAR(256) NOT NULL,         -- e.g. BatchId|LotNo or DateRange
        TemplateKey NVARCHAR(64) NOT NULL,
        TemplateRevision INT NOT NULL CONSTRAINT DF_ReportApprovedSnapshot_Rev DEFAULT 1,
        FileFormat NVARCHAR(16) NOT NULL CONSTRAINT DF_ReportApprovedSnapshot_Fmt DEFAULT 'PDFA',
        ContentBytes VARBINARY(MAX) NOT NULL,
        DataSetXml NVARCHAR(MAX) NULL,
        Sha256Hex NVARCHAR(64) NOT NULL,
        ApprovedBy NVARCHAR(128) NOT NULL,
        ApprovedMeaning NVARCHAR(128) NOT NULL,
        ApprovedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_ReportApprovedSnapshot_ApprovedAt DEFAULT SYSDATETIMEOFFSET(),
        IsLocked BIT NOT NULL CONSTRAINT DF_ReportApprovedSnapshot_Locked DEFAULT 1,
        SiteConfigurationId BIGINT NULL,
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_ReportApprovedSnapshot_Created DEFAULT SYSDATETIMEOFFSET()
    );

    CREATE UNIQUE NONCLUSTERED INDEX UQ_ReportApprovedSnapshot_Scope
        ON dbo.ReportApprovedSnapshot (ReportKey, ScopeKey, FileFormat);
    CREATE NONCLUSTERED INDEX IX_ReportApprovedSnapshot_Sha256
        ON dbo.ReportApprovedSnapshot (Sha256Hex);
    PRINT 'Created table dbo.ReportApprovedSnapshot';
END
GO

-- Prevent UPDATE/DELETE of locked approved records
IF OBJECT_ID('dbo.TR_ReportApprovedSnapshot_Immutable', 'TR') IS NULL
   AND EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ReportApprovedSnapshot' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    EXEC('
    CREATE TRIGGER dbo.TR_ReportApprovedSnapshot_Immutable
    ON dbo.ReportApprovedSnapshot
    INSTEAD OF UPDATE, DELETE
    AS
    BEGIN
        SET NOCOUNT ON;
        IF EXISTS (SELECT 1 FROM deleted WHERE IsLocked = 1)
        BEGIN
            RAISERROR(''Approved GMP report snapshots are immutable and cannot be modified or deleted (21 CFR Part 11).'', 16, 1);
            RETURN;
        END
    END');
    PRINT 'Created immutability trigger dbo.TR_ReportApprovedSnapshot_Immutable';
END
GO

-- 2. GAMP 5 Validation Evidence Registry
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ValidationEvidence' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.ValidationEvidence (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ValidationEvidence PRIMARY KEY,
        EntityType NVARCHAR(64) NOT NULL,        -- ReportTemplate | ReportDefinition | DataSource | System
        EntityKey NVARCHAR(128) NOT NULL,
        EntityRevision INT NOT NULL CONSTRAINT DF_ValidationEvidence_Rev DEFAULT 1,
        Phase NVARCHAR(32) NOT NULL,             -- IQ | OQ | PQ | PeriodicReview
        Status NVARCHAR(32) NOT NULL CONSTRAINT DF_ValidationEvidence_Status DEFAULT 'Passed',
        Summary NVARCHAR(1024) NULL,
        ArtifactPath NVARCHAR(512) NULL,
        ArtifactSha256 NVARCHAR(64) NULL,
        ExecutedBy NVARCHAR(128) NOT NULL,
        ExecutedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_ValidationEvidence_ExecAt DEFAULT SYSDATETIMEOFFSET(),
        ReviewedBy NVARCHAR(128) NULL,
        ReviewedAtUtc DATETIMEOFFSET NULL
    );

    CREATE NONCLUSTERED INDEX IX_ValidationEvidence_Entity
        ON dbo.ValidationEvidence (EntityType, EntityKey, EntityRevision);
    PRINT 'Created table dbo.ValidationEvidence';
END
GO
