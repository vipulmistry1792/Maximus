-- ============================================================================
-- 013_multi_report_and_datasource_schema.sql
-- Maximus Universal Reporting Platform
-- Multi-DataSource Registry, Multi-Report Catalog, Dashboards & GMP Logbooks
-- Guarded & idempotent for SQL Server (safe to re-run on existing databases)
-- ============================================================================

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- 1. Named DataSource Registry
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ReportDataSource' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.ReportDataSource (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ReportDataSource PRIMARY KEY,
        DataSourceKey NVARCHAR(64) NOT NULL,
        DisplayName NVARCHAR(128) NOT NULL,
        ProviderType NVARCHAR(32) NOT NULL CONSTRAINT DF_ReportDataSource_ProviderType DEFAULT 'SqlServer',
        ConnectionStringEncrypted NVARCHAR(MAX) NULL,
        FailoverConnectionStringEncrypted NVARCHAR(MAX) NULL,
        ConfigJson NVARCHAR(MAX) NULL,
        UtcOffsetMinutes INT NOT NULL CONSTRAINT DF_ReportDataSource_UtcOffset DEFAULT 0,
        CommandTimeoutSeconds INT NOT NULL CONSTRAINT DF_ReportDataSource_Timeout DEFAULT 60,
        SiteConfigurationId BIGINT NULL,
        IsReadOnly BIT NOT NULL CONSTRAINT DF_ReportDataSource_IsReadOnly DEFAULT 1,
        IsActive BIT NOT NULL CONSTRAINT DF_ReportDataSource_IsActive DEFAULT 1,
        LastHealthStatus NVARCHAR(32) NULL,
        LastHealthCheckedUtc DATETIMEOFFSET NULL,
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_ReportDataSource_Created DEFAULT SYSDATETIMEOFFSET(),
        CreatedBy NVARCHAR(128) NULL,
        ModifiedAtUtc DATETIMEOFFSET NULL,
        ModifiedBy NVARCHAR(128) NULL
    );

    CREATE UNIQUE NONCLUSTERED INDEX UQ_ReportDataSource_Key ON dbo.ReportDataSource (DataSourceKey);
    PRINT 'Created table dbo.ReportDataSource';
END
GO

IF EXISTS (SELECT 1 FROM sys.tables WHERE name = 'SiteConfiguration' AND schema_id = SCHEMA_ID('dbo'))
   AND EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ReportDataSource' AND schema_id = SCHEMA_ID('dbo'))
   AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_ReportDataSource_Site')
BEGIN
    ALTER TABLE dbo.ReportDataSource
        ADD CONSTRAINT FK_ReportDataSource_Site
        FOREIGN KEY (SiteConfigurationId) REFERENCES dbo.SiteConfiguration(Id) ON DELETE SET NULL;
END
GO

-- 2. Dynamic Multi-Report Catalog
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ReportDefinition' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.ReportDefinition (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ReportDefinition PRIMARY KEY,
        ReportKey NVARCHAR(64) NOT NULL,
        DisplayName NVARCHAR(128) NOT NULL,
        Category NVARCHAR(64) NOT NULL CONSTRAINT DF_ReportDefinition_Category DEFAULT 'Batch',
        Description NVARCHAR(512) NULL,
        IconName NVARCHAR(64) NULL,
        ScopeMode NVARCHAR(32) NOT NULL CONSTRAINT DF_ReportDefinition_ScopeMode DEFAULT 'BatchScoped',
        ListDataSourceKey NVARCHAR(64) NOT NULL CONSTRAINT DF_ReportDefinition_ListDS DEFAULT 'Maximus_Primary',
        ListQuerySql NVARCHAR(MAX) NULL,
        GridColumnsJson NVARCHAR(MAX) NULL,
        FilterSchemaJson NVARCHAR(MAX) NULL,
        DataBindingsJson NVARCHAR(MAX) NULL,
        DefaultTemplateKey NVARCHAR(64) NULL,
        DefaultRepxName NVARCHAR(128) NULL,
        SiteConfigurationId BIGINT NULL,
        AllowedRolesCsv NVARCHAR(256) NULL,
        AllowedWinCcGroupIdsCsv NVARCHAR(64) NULL,
        RequireESignature BIT NOT NULL CONSTRAINT DF_ReportDefinition_ReqSig DEFAULT 0,
        ShowInWinCC BIT NOT NULL CONSTRAINT DF_ReportDefinition_WinCC DEFAULT 1,
        ShowInDesktop BIT NOT NULL CONSTRAINT DF_ReportDefinition_Desktop DEFAULT 1,
        ShowInWeb BIT NOT NULL CONSTRAINT DF_ReportDefinition_Web DEFAULT 1,
        SortOrder INT NOT NULL CONSTRAINT DF_ReportDefinition_SortOrder DEFAULT 0,
        IsActive BIT NOT NULL CONSTRAINT DF_ReportDefinition_IsActive DEFAULT 1,
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_ReportDefinition_Created DEFAULT SYSDATETIMEOFFSET(),
        CreatedBy NVARCHAR(128) NULL,
        ModifiedAtUtc DATETIMEOFFSET NULL,
        ModifiedBy NVARCHAR(128) NULL
    );

    CREATE UNIQUE NONCLUSTERED INDEX UQ_ReportDefinition_Key ON dbo.ReportDefinition (ReportKey);
    CREATE NONCLUSTERED INDEX IX_ReportDefinition_Cat_Order ON dbo.ReportDefinition (Category, SortOrder);
    PRINT 'Created table dbo.ReportDefinition';
END
GO

IF EXISTS (SELECT 1 FROM sys.tables WHERE name = 'SiteConfiguration' AND schema_id = SCHEMA_ID('dbo'))
   AND EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ReportDefinition' AND schema_id = SCHEMA_ID('dbo'))
   AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_ReportDefinition_Site')
BEGIN
    ALTER TABLE dbo.ReportDefinition
        ADD CONSTRAINT FK_ReportDefinition_Site
        FOREIGN KEY (SiteConfigurationId) REFERENCES dbo.SiteConfiguration(Id) ON DELETE SET NULL;
END
GO

-- 3. Interactive Dashboard Definitions (Web, Desktop & WinCC)
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'DashboardDefinition' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.DashboardDefinition (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_DashboardDefinition PRIMARY KEY,
        DashboardKey NVARCHAR(64) NOT NULL,
        Title NVARCHAR(128) NOT NULL,
        Category NVARCHAR(64) NOT NULL CONSTRAINT DF_DashboardDefinition_Cat DEFAULT 'Operations',
        Description NVARCHAR(512) NULL,
        SiteConfigurationId BIGINT NULL,
        RefreshIntervalSeconds INT NOT NULL CONSTRAINT DF_DashboardDefinition_Refresh DEFAULT 30,
        LayoutJson NVARCHAR(MAX) NOT NULL,
        FiltersJson NVARCHAR(MAX) NULL,
        AllowedRolesCsv NVARCHAR(256) NULL,
        IsDefault BIT NOT NULL CONSTRAINT DF_DashboardDefinition_Default DEFAULT 0,
        IsActive BIT NOT NULL CONSTRAINT DF_DashboardDefinition_Active DEFAULT 1,
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_DashboardDefinition_Created DEFAULT SYSDATETIMEOFFSET(),
        CreatedBy NVARCHAR(128) NULL,
        ModifiedAtUtc DATETIMEOFFSET NULL,
        ModifiedBy NVARCHAR(128) NULL
    );

    CREATE UNIQUE NONCLUSTERED INDEX UQ_DashboardDefinition_Key ON dbo.DashboardDefinition (DashboardKey);
    PRINT 'Created table dbo.DashboardDefinition';
END
GO

IF EXISTS (SELECT 1 FROM sys.tables WHERE name = 'SiteConfiguration' AND schema_id = SCHEMA_ID('dbo'))
   AND EXISTS (SELECT 1 FROM sys.tables WHERE name = 'DashboardDefinition' AND schema_id = SCHEMA_ID('dbo'))
   AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_DashboardDefinition_Site')
BEGIN
    ALTER TABLE dbo.DashboardDefinition
        ADD CONSTRAINT FK_DashboardDefinition_Site
        FOREIGN KEY (SiteConfigurationId) REFERENCES dbo.SiteConfiguration(Id) ON DELETE SET NULL;
END
GO

-- 4. GMP Electronic Logbook Entries (Manual + Automated Logbook Records)
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'LogbookEntries' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.LogbookEntries (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_LogbookEntries PRIMARY KEY,
        LogbookKey NVARCHAR(64) NOT NULL,
        EquipmentCode NVARCHAR(64) NULL,
        SiteConfigurationId BIGINT NULL,
        EntryTimestampUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_LogbookEntries_Ts DEFAULT SYSDATETIMEOFFSET(),
        BatchId NVARCHAR(128) NULL,
        LotNo NVARCHAR(64) NULL,
        ProductName NVARCHAR(128) NULL,
        ActivityType NVARCHAR(64) NOT NULL,
        Status NVARCHAR(32) NOT NULL CONSTRAINT DF_LogbookEntries_Status DEFAULT 'Completed',
        DetailsJson NVARCHAR(MAX) NULL,
        Remarks NVARCHAR(1024) NULL,
        EnteredBy NVARCHAR(128) NOT NULL,
        EnteredMeaning NVARCHAR(128) NULL,
        VerifiedBy NVARCHAR(128) NULL,
        VerifiedAtUtc DATETIMEOFFSET NULL,
        SignatureHash NVARCHAR(64) NOT NULL,
        PreviousHash NVARCHAR(64) NULL,
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_LogbookEntries_Created DEFAULT SYSDATETIMEOFFSET()
    );

    CREATE NONCLUSTERED INDEX IX_LogbookEntries_Key_Time ON dbo.LogbookEntries (LogbookKey, EntryTimestampUtc DESC);
    CREATE NONCLUSTERED INDEX IX_LogbookEntries_Equip ON dbo.LogbookEntries (EquipmentCode, EntryTimestampUtc DESC);
    PRINT 'Created table dbo.LogbookEntries';
END
GO

IF EXISTS (SELECT 1 FROM sys.tables WHERE name = 'SiteConfiguration' AND schema_id = SCHEMA_ID('dbo'))
   AND EXISTS (SELECT 1 FROM sys.tables WHERE name = 'LogbookEntries' AND schema_id = SCHEMA_ID('dbo'))
   AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_LogbookEntries_Site')
BEGIN
    ALTER TABLE dbo.LogbookEntries
        ADD CONSTRAINT FK_LogbookEntries_Site
        FOREIGN KEY (SiteConfigurationId) REFERENCES dbo.SiteConfiguration(Id) ON DELETE SET NULL;
END
GO

-- 5. Extend ReportTemplateSection for Cross-DataSource Queries & Section Options
IF EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ReportTemplateSection' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.ReportTemplateSection') AND name = 'DataSourceKey')
    BEGIN
        ALTER TABLE dbo.ReportTemplateSection ADD DataSourceKey NVARCHAR(64) NULL;
    END

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.ReportTemplateSection') AND name = 'QuerySql')
    BEGIN
        ALTER TABLE dbo.ReportTemplateSection ADD QuerySql NVARCHAR(MAX) NULL;
    END

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.ReportTemplateSection') AND name = 'SectionConfigJson')
    BEGIN
        ALTER TABLE dbo.ReportTemplateSection ADD SectionConfigJson NVARCHAR(MAX) NULL;
    END
END
GO

-- 6. Extend ReportTemplateField for Header/Cover Placement & Formula Expressions
IF EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ReportTemplateField' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.ReportTemplateField') AND name = 'Location')
    BEGIN
        ALTER TABLE dbo.ReportTemplateField ADD Location NVARCHAR(32) NOT NULL CONSTRAINT DF_ReportTemplateField_Location DEFAULT 'Body';
    END

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.ReportTemplateField') AND name = 'ExpressionFormula')
    BEGIN
        ALTER TABLE dbo.ReportTemplateField ADD ExpressionFormula NVARCHAR(512) NULL;
    END
END
GO
