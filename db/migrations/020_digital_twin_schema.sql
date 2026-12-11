-- ============================================================================
-- 020_digital_twin_schema.sql
-- Read-Only Equipment Digital Twin Hierarchy & Tag Bindings
-- Guarded & idempotent for SQL Server
-- ============================================================================

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- 1. Digital Twin Node Registry (Strictly Read-Only Twin Metadata)
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'DigitalTwinNode' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.DigitalTwinNode (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_DigitalTwinNode PRIMARY KEY,
        TwinKey NVARCHAR(64) NOT NULL,
        ParentTwinKey NVARCHAR(64) NULL,
        EquipmentCode NVARCHAR(64) NULL,
        DisplayName NVARCHAR(128) NOT NULL,
        NodeType NVARCHAR(32) NOT NULL CONSTRAINT DF_DigitalTwinNode_Type DEFAULT 'Machine', -- Plant | Area | Line | Machine | SubUnit
        StaleThresholdSeconds INT NOT NULL CONSTRAINT DF_DigitalTwinNode_Stale DEFAULT 120,
        VisualConfigJson NVARCHAR(MAX) NULL,
        SiteConfigurationId BIGINT NULL,
        IsReadOnly BIT NOT NULL CONSTRAINT DF_DigitalTwinNode_ReadOnly DEFAULT 1,
        IsActive BIT NOT NULL CONSTRAINT DF_DigitalTwinNode_Active DEFAULT 1,
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_DigitalTwinNode_Created DEFAULT SYSDATETIMEOFFSET()
    );
    CREATE UNIQUE NONCLUSTERED INDEX UQ_DigitalTwinNode_Key ON dbo.DigitalTwinNode (TwinKey);
    CREATE NONCLUSTERED INDEX IX_DigitalTwinNode_Parent ON dbo.DigitalTwinNode (ParentTwinKey);
    PRINT 'Created table dbo.DigitalTwinNode';
END
GO

-- 2. Digital Twin Tag Bindings (Read-Only Telemetry + Alarm + Energy Mapping)
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'DigitalTwinTagBinding' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.DigitalTwinTagBinding (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_DigitalTwinTagBinding PRIMARY KEY,
        TwinNodeId BIGINT NOT NULL CONSTRAINT FK_DigitalTwinTagBinding_Node REFERENCES dbo.DigitalTwinNode(Id) ON DELETE CASCADE,
        PropertyKey NVARCHAR(64) NOT NULL,
        DataSourceKey NVARCHAR(64) NOT NULL CONSTRAINT DF_DigitalTwinTagBinding_DS DEFAULT 'Maximus_Primary',
        SourceTagOrColumn NVARCHAR(128) NOT NULL,
        Units NVARCHAR(32) NULL,
        LowLimit FLOAT NULL,
        HighLimit FLOAT NULL,
        StaleThresholdSeconds INT NOT NULL CONSTRAINT DF_DigitalTwinTagBinding_Stale DEFAULT 120,
        SortOrder INT NOT NULL CONSTRAINT DF_DigitalTwinTagBinding_Order DEFAULT 0
    );
    CREATE UNIQUE NONCLUSTERED INDEX UQ_DigitalTwinTagBinding_Prop
        ON dbo.DigitalTwinTagBinding (TwinNodeId, PropertyKey);
    PRINT 'Created table dbo.DigitalTwinTagBinding';
END
GO
