-- ============================================================================
-- 023_backup_package_schema.sql
-- .maxpkg Configuration Bundle Export / Import & Rollback Audit Trail
-- Guarded & idempotent for SQL Server
-- ============================================================================

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ConfigPackageHistory' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.ConfigPackageHistory (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ConfigPackageHistory PRIMARY KEY,
        PackageKey NVARCHAR(64) NOT NULL,
        ProfileName NVARCHAR(128) NOT NULL,
        Action NVARCHAR(16) NOT NULL, -- Export | Import | Rollback
        ManifestJson NVARCHAR(MAX) NOT NULL,
        Sha256Hex NVARCHAR(64) NOT NULL,
        ExecutedBy NVARCHAR(128) NOT NULL,
        ExecutedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_ConfigPackageHistory_At DEFAULT SYSDATETIMEOFFSET(),
        Notes NVARCHAR(512) NULL
    );
    CREATE NONCLUSTERED INDEX IX_ConfigPackageHistory_At
        ON dbo.ConfigPackageHistory (ExecutedAtUtc DESC);
    PRINT 'Created table dbo.ConfigPackageHistory';
END
GO
