-- ============================================================================
-- 014_organization_multisite_schema.sql
-- Multi-Organization, Company, Site, Department & User-Site RBAC Isolation
-- Guarded & idempotent for SQL Server
-- ============================================================================

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- 1. Organization
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'Organization' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.Organization (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Organization PRIMARY KEY,
        OrgCode NVARCHAR(64) NOT NULL,
        Name NVARCHAR(256) NOT NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_Organization_Active DEFAULT 1,
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_Organization_Created DEFAULT SYSDATETIMEOFFSET(),
        CreatedBy NVARCHAR(128) NULL
    );
    CREATE UNIQUE NONCLUSTERED INDEX UQ_Organization_Code ON dbo.Organization (OrgCode);
    PRINT 'Created table dbo.Organization';
END
GO

-- 2. Company
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'Company' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.Company (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Company PRIMARY KEY,
        OrganizationId BIGINT NOT NULL CONSTRAINT FK_Company_Organization REFERENCES dbo.Organization(Id) ON DELETE CASCADE,
        CompanyCode NVARCHAR(64) NOT NULL,
        Name NVARCHAR(256) NOT NULL,
        RegulatoryId NVARCHAR(128) NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_Company_Active DEFAULT 1,
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_Company_Created DEFAULT SYSDATETIMEOFFSET(),
        CreatedBy NVARCHAR(128) NULL
    );
    CREATE UNIQUE NONCLUSTERED INDEX UQ_Company_Code ON dbo.Company (OrganizationId, CompanyCode);
    PRINT 'Created table dbo.Company';
END
GO

-- 3. Link SiteConfiguration to Organization & Company
IF EXISTS (SELECT 1 FROM sys.tables WHERE name = 'SiteConfiguration' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.SiteConfiguration') AND name = 'OrganizationId')
        ALTER TABLE dbo.SiteConfiguration ADD OrganizationId BIGINT NULL CONSTRAINT FK_SiteConfiguration_Org REFERENCES dbo.Organization(Id) ON DELETE NO ACTION;

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.SiteConfiguration') AND name = 'CompanyId')
        ALTER TABLE dbo.SiteConfiguration ADD CompanyId BIGINT NULL CONSTRAINT FK_SiteConfiguration_Company REFERENCES dbo.Company(Id) ON DELETE NO ACTION;
END
GO

-- 4. Department
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'Department' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.Department (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Department PRIMARY KEY,
        SiteConfigurationId BIGINT NOT NULL,
        DepartmentCode NVARCHAR(64) NOT NULL,
        Name NVARCHAR(128) NOT NULL,
        AreaType NVARCHAR(64) NULL, -- Granulation | Compression | Blending | Utilities | QC | QA
        IsActive BIT NOT NULL CONSTRAINT DF_Department_Active DEFAULT 1,
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_Department_Created DEFAULT SYSDATETIMEOFFSET(),
        CreatedBy NVARCHAR(128) NULL
    );
    CREATE UNIQUE NONCLUSTERED INDEX UQ_Department_Site_Code ON dbo.Department (SiteConfigurationId, DepartmentCode);
    PRINT 'Created table dbo.Department';
END
GO

IF EXISTS (SELECT 1 FROM sys.tables WHERE name = 'SiteConfiguration' AND schema_id = SCHEMA_ID('dbo'))
   AND EXISTS (SELECT 1 FROM sys.tables WHERE name = 'Department' AND schema_id = SCHEMA_ID('dbo'))
   AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Department_Site')
BEGIN
    ALTER TABLE dbo.Department
        ADD CONSTRAINT FK_Department_Site
        FOREIGN KEY (SiteConfigurationId) REFERENCES dbo.SiteConfiguration(Id) ON DELETE CASCADE;
END
GO

-- 5. Link EquipmentProfile to Department
IF EXISTS (SELECT 1 FROM sys.tables WHERE name = 'EquipmentProfile' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.EquipmentProfile') AND name = 'DepartmentId')
        ALTER TABLE dbo.EquipmentProfile ADD DepartmentId BIGINT NULL CONSTRAINT FK_EquipmentProfile_Department REFERENCES dbo.Department(Id) ON DELETE SET NULL;
END
GO

-- 6. UserSiteAccess (RBAC + Tenant/Site Assignment)
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'UserSiteAccess' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.UserSiteAccess (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_UserSiteAccess PRIMARY KEY,
        UserName NVARCHAR(128) NOT NULL,
        OrganizationId BIGINT NULL CONSTRAINT FK_UserSiteAccess_Org REFERENCES dbo.Organization(Id) ON DELETE NO ACTION,
        SiteConfigurationId BIGINT NULL,
        DepartmentId BIGINT NULL,
        RoleName NVARCHAR(64) NOT NULL CONSTRAINT DF_UserSiteAccess_Role DEFAULT 'Viewer',
        CanView BIT NOT NULL CONSTRAINT DF_UserSiteAccess_View DEFAULT 1,
        CanExport BIT NOT NULL CONSTRAINT DF_UserSiteAccess_Export DEFAULT 0,
        CanSign BIT NOT NULL CONSTRAINT DF_UserSiteAccess_Sign DEFAULT 0,
        CanConfigure BIT NOT NULL CONSTRAINT DF_UserSiteAccess_Config DEFAULT 0,
        IsActive BIT NOT NULL CONSTRAINT DF_UserSiteAccess_Active DEFAULT 1,
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_UserSiteAccess_Created DEFAULT SYSDATETIMEOFFSET(),
        CreatedBy NVARCHAR(128) NULL
    );
    CREATE UNIQUE NONCLUSTERED INDEX UQ_UserSiteAccess_User_Site
        ON dbo.UserSiteAccess (UserName, OrganizationId, SiteConfigurationId, DepartmentId);
    PRINT 'Created table dbo.UserSiteAccess';
END
GO
