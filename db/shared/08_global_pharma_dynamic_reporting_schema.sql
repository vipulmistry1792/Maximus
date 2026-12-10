-- ============================================================================
-- 08_global_pharma_dynamic_reporting_schema.sql
-- Global Pharma Multi-Site, Multi-Equipment & Dynamic Reporting Schema
-- Guarded & idempotent for SQL Server
-- ============================================================================

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;

-- 1. SiteConfiguration (Multi-site enterprise hierarchy & timezone resolution)
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'SiteConfiguration' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.SiteConfiguration (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_SiteConfiguration PRIMARY KEY,
        SiteCode NVARCHAR(64) NOT NULL,
        CompanyName NVARCHAR(256) NOT NULL,
        SiteName NVARCHAR(256) NOT NULL,
        FacilityCode NVARCHAR(64) NULL,
        TimeZoneId NVARCHAR(64) NOT NULL CONSTRAINT DF_SiteConfiguration_TimeZoneId DEFAULT 'UTC',
        DateFormat NVARCHAR(32) NOT NULL CONSTRAINT DF_SiteConfiguration_DateFormat DEFAULT 'dd-MMM-yyyy',
        TimeFormat NVARCHAR(32) NOT NULL CONSTRAINT DF_SiteConfiguration_TimeFormat DEFAULT 'HH:mm:ss',
        LogoPath NVARCHAR(512) NULL,
        FooterText NVARCHAR(256) NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_SiteConfiguration_IsActive DEFAULT 1,
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_SiteConfiguration_CreatedAtUtc DEFAULT SYSDATETIMEOFFSET(),
        CreatedBy NVARCHAR(128) NULL
    );
    CREATE UNIQUE NONCLUSTERED INDEX UQ_SiteConfiguration_SiteCode ON dbo.SiteConfiguration (SiteCode);
    PRINT 'Created table dbo.SiteConfiguration';
END
GO

-- 2. EquipmentProfile (Pharma equipment archetypes & classifications)
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'EquipmentProfile' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.EquipmentProfile (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_EquipmentProfile PRIMARY KEY,
        EquipmentCode NVARCHAR(64) NOT NULL,
        Name NVARCHAR(128) NOT NULL,
        Category NVARCHAR(64) NOT NULL CONSTRAINT DF_EquipmentProfile_Category DEFAULT 'RollerCompactor',
        Model NVARCHAR(64) NULL,
        SerialNumber NVARCHAR(64) NULL,
        AssetId NVARCHAR(64) NULL,
        SiteConfigurationId BIGINT NULL CONSTRAINT FK_EquipmentProfile_SiteConfiguration REFERENCES dbo.SiteConfiguration(Id) ON DELETE SET NULL,
        DefaultTemplateKey NVARCHAR(64) NULL,
        ProcessLogTableName NVARCHAR(128) NOT NULL CONSTRAINT DF_EquipmentProfile_ProcessLogTableName DEFAULT 'DataLog',
        BatchSummaryTableName NVARCHAR(128) NOT NULL CONSTRAINT DF_EquipmentProfile_BatchSummaryTableName DEFAULT 'Batch_Summary',
        IsActive BIT NOT NULL CONSTRAINT DF_EquipmentProfile_IsActive DEFAULT 1,
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_EquipmentProfile_CreatedAtUtc DEFAULT SYSDATETIMEOFFSET(),
        CreatedBy NVARCHAR(128) NULL
    );
    CREATE UNIQUE NONCLUSTERED INDEX UQ_EquipmentProfile_EquipmentCode ON dbo.EquipmentProfile (EquipmentCode);
    PRINT 'Created table dbo.EquipmentProfile';
END
GO

-- 3. Extend ReportTemplate with Equipment & GAMP 5 Lifecycle columns
IF EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ReportTemplate' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.ReportTemplate') AND name = 'EquipmentProfileId')
    BEGIN
        ALTER TABLE dbo.ReportTemplate ADD EquipmentProfileId BIGINT NULL CONSTRAINT FK_ReportTemplate_EquipmentProfile REFERENCES dbo.EquipmentProfile(Id) ON DELETE SET NULL;
    END

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.ReportTemplate') AND name = 'SiteConfigurationId')
    BEGIN
        ALTER TABLE dbo.ReportTemplate ADD SiteConfigurationId BIGINT NULL CONSTRAINT FK_ReportTemplate_SiteConfiguration REFERENCES dbo.SiteConfiguration(Id) ON DELETE SET NULL;
    END

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.ReportTemplate') AND name = 'Status')
    BEGIN
        ALTER TABLE dbo.ReportTemplate ADD Status NVARCHAR(32) NOT NULL CONSTRAINT DF_ReportTemplate_Status DEFAULT 'Approved';
    END

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.ReportTemplate') AND name = 'RequireSignOff')
    BEGIN
        ALTER TABLE dbo.ReportTemplate ADD RequireSignOff BIT NOT NULL CONSTRAINT DF_ReportTemplate_RequireSignOff DEFAULT 1;
    END

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.ReportTemplate') AND name = 'ShowEmptySections')
    BEGIN
        ALTER TABLE dbo.ReportTemplate ADD ShowEmptySections BIT NOT NULL CONSTRAINT DF_ReportTemplate_ShowEmptySections DEFAULT 1;
    END

    IF NOT EXISTS (SELECT 1 FROM sys.default_constraints WHERE parent_object_id = OBJECT_ID('dbo.ReportTemplate') AND parent_column_id = COLUMNPROPERTY(OBJECT_ID('dbo.ReportTemplate'), 'CreatedAtUtc', 'ColumnId'))
    BEGIN
        ALTER TABLE dbo.ReportTemplate ADD CONSTRAINT DF_ReportTemplate_CreatedAtUtc DEFAULT SYSDATETIMEOFFSET() FOR CreatedAtUtc;
    END
    PRINT 'Updated table dbo.ReportTemplate with dynamic pharma columns';
END
GO

-- 4. ReportTemplateSection (Dynamic section layout)
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ReportTemplateSection' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.ReportTemplateSection (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ReportTemplateSection PRIMARY KEY,
        ReportTemplateId BIGINT NOT NULL CONSTRAINT FK_ReportTemplateSection_ReportTemplate REFERENCES dbo.ReportTemplate(Id) ON DELETE CASCADE,
        SectionKey NVARCHAR(64) NOT NULL,
        Title NVARCHAR(128) NOT NULL,
        SectionType NVARCHAR(64) NOT NULL CONSTRAINT DF_ReportTemplateSection_SectionType DEFAULT 'ProcessDataLog',
        SortOrder INT NOT NULL CONSTRAINT DF_ReportTemplateSection_SortOrder DEFAULT 0,
        PageBreakBefore BIT NOT NULL CONSTRAINT DF_ReportTemplateSection_PageBreakBefore DEFAULT 0,
        ShowIfEmpty BIT NOT NULL CONSTRAINT DF_ReportTemplateSection_ShowIfEmpty DEFAULT 1,
        Description NVARCHAR(512) NULL,
        Visible BIT NOT NULL CONSTRAINT DF_ReportTemplateSection_Visible DEFAULT 1,
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_ReportTemplateSection_CreatedAtUtc DEFAULT SYSDATETIMEOFFSET(),
        CreatedBy NVARCHAR(128) NULL
    );
    CREATE NONCLUSTERED INDEX IX_ReportTemplateSection_Template_Order ON dbo.ReportTemplateSection (ReportTemplateId, SortOrder);
    PRINT 'Created table dbo.ReportTemplateSection';
END
GO

-- 5. Extend ReportTemplateField with TableSource, Section relation and formatting columns
IF EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ReportTemplateField' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.ReportTemplateField') AND name = 'ReportTemplateSectionId')
    BEGIN
        ALTER TABLE dbo.ReportTemplateField ADD ReportTemplateSectionId BIGINT NULL CONSTRAINT FK_ReportTemplateField_Section REFERENCES dbo.ReportTemplateSection(Id) ON DELETE NO ACTION;
    END

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.ReportTemplateField') AND name = 'TableSource')
    BEGIN
        ALTER TABLE dbo.ReportTemplateField ADD TableSource NVARCHAR(64) NOT NULL CONSTRAINT DF_ReportTemplateField_TableSource DEFAULT 'ProcessDataLog';
    END

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.ReportTemplateField') AND name = 'WidthPercentage')
    BEGIN
        ALTER TABLE dbo.ReportTemplateField ADD WidthPercentage REAL NOT NULL CONSTRAINT DF_ReportTemplateField_WidthPercentage DEFAULT 100.0;
    END

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.ReportTemplateField') AND name = 'Alignment')
    BEGIN
        ALTER TABLE dbo.ReportTemplateField ADD Alignment NVARCHAR(16) NOT NULL CONSTRAINT DF_ReportTemplateField_Alignment DEFAULT 'Left';
    END

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.ReportTemplateField') AND name = 'AggregationType')
    BEGIN
        ALTER TABLE dbo.ReportTemplateField ADD AggregationType NVARCHAR(32) NOT NULL CONSTRAINT DF_ReportTemplateField_AggregationType DEFAULT 'None';
    END

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.ReportTemplateField') AND name = 'OutOfSpecRule')
    BEGIN
        ALTER TABLE dbo.ReportTemplateField ADD OutOfSpecRule NVARCHAR(256) NULL;
    END

    IF NOT EXISTS (SELECT 1 FROM sys.default_constraints WHERE parent_object_id = OBJECT_ID('dbo.ReportTemplateField') AND parent_column_id = COLUMNPROPERTY(OBJECT_ID('dbo.ReportTemplateField'), 'CreatedAtUtc', 'ColumnId'))
    BEGIN
        ALTER TABLE dbo.ReportTemplateField ADD CONSTRAINT DF_ReportTemplateField_CreatedAtUtc DEFAULT SYSDATETIMEOFFSET() FOR CreatedAtUtc;
    END
    PRINT 'Updated table dbo.ReportTemplateField with dynamic column attributes';
END
GO

-- 6. ReportTemplateChart (Dynamic visual trends)
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ReportTemplateChart' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.ReportTemplateChart (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ReportTemplateChart PRIMARY KEY,
        ReportTemplateId BIGINT NOT NULL CONSTRAINT FK_ReportTemplateChart_ReportTemplate REFERENCES dbo.ReportTemplate(Id) ON DELETE CASCADE,
        ReportTemplateSectionId BIGINT NULL CONSTRAINT FK_ReportTemplateChart_Section REFERENCES dbo.ReportTemplateSection(Id) ON DELETE NO ACTION,
        Title NVARCHAR(128) NOT NULL,
        Height REAL NOT NULL CONSTRAINT DF_ReportTemplateChart_Height DEFAULT 600.0,
        SortOrder INT NOT NULL CONSTRAINT DF_ReportTemplateChart_SortOrder DEFAULT 0,
        PrimaryAxisTitle NVARCHAR(64) NULL,
        SecondaryAxisTitle NVARCHAR(64) NULL,
        PrimaryAxisMin FLOAT NULL,
        PrimaryAxisMax FLOAT NULL,
        PageBreakBefore BIT NOT NULL CONSTRAINT DF_ReportTemplateChart_PageBreakBefore DEFAULT 1,
        Visible BIT NOT NULL CONSTRAINT DF_ReportTemplateChart_Visible DEFAULT 1,
        DataSource NVARCHAR(32) NOT NULL CONSTRAINT DF_ReportTemplateChart_DataSource DEFAULT 'Auto',
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_ReportTemplateChart_CreatedAtUtc DEFAULT SYSDATETIMEOFFSET(),
        CreatedBy NVARCHAR(128) NULL
    );
    CREATE NONCLUSTERED INDEX IX_ReportTemplateChart_Template_Order ON dbo.ReportTemplateChart (ReportTemplateId, SortOrder);
    PRINT 'Created table dbo.ReportTemplateChart';
END
ELSE
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.ReportTemplateChart') AND name = 'DataSource')
    BEGIN
        ALTER TABLE dbo.ReportTemplateChart ADD DataSource NVARCHAR(32) NOT NULL CONSTRAINT DF_ReportTemplateChart_DataSource DEFAULT 'Auto';
        PRINT 'Added DataSource column to dbo.ReportTemplateChart';
    END
END
GO

-- 7. ReportTemplateChartSeries (Plotted series for dynamic charts)
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ReportTemplateChartSeries' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.ReportTemplateChartSeries (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ReportTemplateChartSeries PRIMARY KEY,
        ReportTemplateChartId BIGINT NOT NULL CONSTRAINT FK_ReportTemplateChartSeries_Chart REFERENCES dbo.ReportTemplateChart(Id) ON DELETE CASCADE,
        SourceTag NVARCHAR(128) NOT NULL,
        Title NVARCHAR(128) NOT NULL,
        SeriesType NVARCHAR(32) NOT NULL CONSTRAINT DF_ReportTemplateChartSeries_SeriesType DEFAULT 'Line',
        ColorHex NVARCHAR(16) NOT NULL CONSTRAINT DF_ReportTemplateChartSeries_ColorHex DEFAULT '#1976D2',
        LineWidth INT NOT NULL CONSTRAINT DF_ReportTemplateChartSeries_LineWidth DEFAULT 2,
        UseSecondaryAxis BIT NOT NULL CONSTRAINT DF_ReportTemplateChartSeries_UseSecondaryAxis DEFAULT 0,
        HighLimit FLOAT NULL,
        LowLimit FLOAT NULL,
        SortOrder INT NOT NULL CONSTRAINT DF_ReportTemplateChartSeries_SortOrder DEFAULT 0,
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_ReportTemplateChartSeries_CreatedAtUtc DEFAULT SYSDATETIMEOFFSET(),
        CreatedBy NVARCHAR(128) NULL
    );
    PRINT 'Created table dbo.ReportTemplateChartSeries';
END
GO

-- 8. ReportSignatureWorkflow (Configurable N-tier 21 CFR Part 11 electronic signatures)
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ReportSignatureWorkflow' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.ReportSignatureWorkflow (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ReportSignatureWorkflow PRIMARY KEY,
        ReportTemplateId BIGINT NOT NULL CONSTRAINT FK_ReportSignatureWorkflow_Template REFERENCES dbo.ReportTemplate(Id) ON DELETE CASCADE,
        StepNumber INT NOT NULL CONSTRAINT DF_ReportSignatureWorkflow_StepNumber DEFAULT 1,
        RoleName NVARCHAR(64) NOT NULL,
        Caption NVARCHAR(128) NOT NULL,
        DefaultMeaning NVARCHAR(128) NOT NULL,
        IsMandatory BIT NOT NULL CONSTRAINT DF_ReportSignatureWorkflow_IsMandatory DEFAULT 1,
        TargetUserColumn NVARCHAR(64) NOT NULL CONSTRAINT DF_ReportSignatureWorkflow_TargetUserColumn DEFAULT 'Checked_By',
        TargetDateColumn NVARCHAR(64) NOT NULL CONSTRAINT DF_ReportSignatureWorkflow_TargetDateColumn DEFAULT 'Checked_By_Date',
        IsActive BIT NOT NULL CONSTRAINT DF_ReportSignatureWorkflow_IsActive DEFAULT 1,
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_ReportSignatureWorkflow_CreatedAtUtc DEFAULT SYSDATETIMEOFFSET(),
        CreatedBy NVARCHAR(128) NULL
    );
    CREATE UNIQUE NONCLUSTERED INDEX UQ_ReportSignatureWorkflow_Step ON dbo.ReportSignatureWorkflow (ReportTemplateId, StepNumber);
    PRINT 'Created table dbo.ReportSignatureWorkflow';
END
GO
