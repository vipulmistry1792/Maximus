-- ============================================================================
-- 021_ai_and_predictive_schema.sql
-- AI Providers, Redacted Usage Audit, Predictive Model Registry & Advisory Alerts
-- Guarded & idempotent for SQL Server
-- ============================================================================

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- 1. Configurable AI Providers (Local & Enterprise)
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'AiProviderConfiguration' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.AiProviderConfiguration (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AiProviderConfiguration PRIMARY KEY,
        ProviderKey NVARCHAR(64) NOT NULL,
        ProviderType NVARCHAR(32) NOT NULL CONSTRAINT DF_AiProvider_Type DEFAULT 'LocalOllama', -- LocalOllama | OpenAICompatible | AzureOpenAI | Gemini
        EndpointUrl NVARCHAR(512) NULL,
        ModelName NVARCHAR(128) NOT NULL,
        CredentialReference NVARCHAR(256) NULL,
        IsLocalOnly BIT NOT NULL CONSTRAINT DF_AiProvider_Local DEFAULT 1,
        RedactSensitiveData BIT NOT NULL CONSTRAINT DF_AiProvider_Redact DEFAULT 1,
        IsActive BIT NOT NULL CONSTRAINT DF_AiProvider_Active DEFAULT 1,
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_AiProvider_Created DEFAULT SYSDATETIMEOFFSET()
    );
    CREATE UNIQUE NONCLUSTERED INDEX UQ_AiProviderConfiguration_Key ON dbo.AiProviderConfiguration (ProviderKey);
    PRINT 'Created table dbo.AiProviderConfiguration';
END
GO

-- 2. AI Usage Audit Log (with Mandatory Human Review tracking)
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'AiUsageAuditLog' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.AiUsageAuditLog (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AiUsageAuditLog PRIMARY KEY,
        ProviderKey NVARCHAR(64) NOT NULL,
        FeatureName NVARCHAR(64) NOT NULL, -- NLSearch | Summary | AnomalyExplain | TemplateMapping | KpiInsight
        UserName NVARCHAR(128) NOT NULL,
        RedactedPrompt NVARCHAR(MAX) NOT NULL,
        ResponseSummary NVARCHAR(MAX) NOT NULL,
        IsAdvisoryOnly BIT NOT NULL CONSTRAINT DF_AiUsageAuditLog_Adv DEFAULT 1,
        HumanReviewedBy NVARCHAR(128) NULL,
        HumanReviewedAtUtc DATETIMEOFFSET NULL,
        HumanDecision NVARCHAR(64) NULL, -- Accepted | Rejected | Modified
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_AiUsageAuditLog_Created DEFAULT SYSDATETIMEOFFSET()
    );
    CREATE NONCLUSTERED INDEX IX_AiUsageAuditLog_Time ON dbo.AiUsageAuditLog (CreatedAtUtc DESC);
    PRINT 'Created table dbo.AiUsageAuditLog';
END
GO

-- 3. Predictive Model Registry & Versioning
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'PredictiveModelRegistry' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.PredictiveModelRegistry (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_PredictiveModelRegistry PRIMARY KEY,
        ModelKey NVARCHAR(64) NOT NULL,
        Version INT NOT NULL CONSTRAINT DF_PredictiveModel_Ver DEFAULT 1,
        PredictionType NVARCHAR(64) NOT NULL, -- FailureRisk | TempAnomaly | EnergyAnomaly | Downtime | ProductionForecast
        EquipmentCategory NVARCHAR(64) NULL,
        ValidationStatus NVARCHAR(32) NOT NULL CONSTRAINT DF_PredictiveModel_Status DEFAULT 'Draft', -- Draft | Validated | Retired
        AccuracyScore FLOAT NULL,
        DriftThreshold FLOAT NOT NULL CONSTRAINT DF_PredictiveModel_Drift DEFAULT 2.0,
        LastDriftScore FLOAT NULL,
        LastEvaluatedUtc DATETIMEOFFSET NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_PredictiveModel_Active DEFAULT 1,
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_PredictiveModel_Created DEFAULT SYSDATETIMEOFFSET(),
        CreatedBy NVARCHAR(128) NULL
    );
    CREATE UNIQUE NONCLUSTERED INDEX UQ_PredictiveModelRegistry_Key_Ver ON dbo.PredictiveModelRegistry (ModelKey, Version);
    PRINT 'Created table dbo.PredictiveModelRegistry';
END
GO

-- 4. Predictive Advisory Alerts (Never Auto-Applies Process Changes)
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'PredictiveAdvisoryAlert' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.PredictiveAdvisoryAlert (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_PredictiveAdvisoryAlert PRIMARY KEY,
        ModelKey NVARCHAR(64) NOT NULL,
        ModelVersion INT NOT NULL,
        EquipmentCode NVARCHAR(64) NOT NULL,
        PredictionType NVARCHAR(64) NOT NULL,
        Severity NVARCHAR(16) NOT NULL CONSTRAINT DF_PredictiveAlert_Sev DEFAULT 'Advisory',
        Score FLOAT NOT NULL,
        Summary NVARCHAR(1024) NOT NULL,
        RecommendedAction NVARCHAR(512) NULL,
        IsAdvisoryOnly BIT NOT NULL CONSTRAINT DF_PredictiveAlert_Adv DEFAULT 1,
        HumanReviewedBy NVARCHAR(128) NULL,
        HumanReviewedAtUtc DATETIMEOFFSET NULL,
        SiteConfigurationId BIGINT NULL,
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_PredictiveAlert_Created DEFAULT SYSDATETIMEOFFSET()
    );
    CREATE NONCLUSTERED INDEX IX_PredictiveAdvisoryAlert_Equip ON dbo.PredictiveAdvisoryAlert (EquipmentCode, CreatedAtUtc DESC);
    PRINT 'Created table dbo.PredictiveAdvisoryAlert';
END
GO
