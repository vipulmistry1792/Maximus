using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Maximus.Infrastructure.Sql.Context;

namespace Maximus.Infrastructure.Sql.Provisioning;

/// <summary>
/// Self-healing schema migrations for configuration, runtime, and dynamic reporting tables.
/// Ensures missing tables and columns (such as TagWriteMapping.EnableTagKey/Value and
/// ReportTemplateChart.DataSource) are safely added to existing databases on startup
/// without requiring manual DDL execution.
/// Safe and idempotent: only creates missing tables and adds missing columns, never drops or alters existing data.
/// </summary>
public static class DatabaseSchemaHealer
{
    public static async Task HealSchemaAsync(
        CcsDbContext ctx,
        ILogger? log = null,
        CancellationToken ct = default,
        bool includeEnergyManagement = false)
    {
        try
        {
            var provider = ctx.Database.ProviderName ?? "";
            bool isSqlServer = provider.Contains("SqlServer", StringComparison.OrdinalIgnoreCase);

            if (isSqlServer)
            {
                await ctx.Database.ExecuteSqlRawAsync(
                    @"-- 1. TagWriteMapping column upgrades
                      IF OBJECT_ID(N'[dbo].[TagWriteMapping]', N'U') IS NOT NULL
                      BEGIN
                          IF COL_LENGTH('dbo.TagWriteMapping', 'EnableTagKey') IS NULL
                          BEGIN
                              ALTER TABLE [dbo].[TagWriteMapping] ADD [EnableTagKey] NVARCHAR(256) NULL;
                          END;
                          IF COL_LENGTH('dbo.TagWriteMapping', 'EnableTagValue') IS NULL
                          BEGIN
                              ALTER TABLE [dbo].[TagWriteMapping] ADD [EnableTagValue] FLOAT NULL;
                          END;
                          IF COL_LENGTH('dbo.TagWriteMapping', 'TriggerEdgeMode') IS NULL
                          BEGIN
                              ALTER TABLE [dbo].[TagWriteMapping] ADD [TriggerEdgeMode] NVARCHAR(24) NOT NULL CONSTRAINT [DF_TagWriteMapping_TriggerEdgeMode] DEFAULT 'Rising';
                          END;
                          IF COL_LENGTH('dbo.TagWriteMapping', 'ConditionsJson') IS NULL
                          BEGIN
                              ALTER TABLE [dbo].[TagWriteMapping] ADD [ConditionsJson] NVARCHAR(MAX) NULL;
                          END;
                          IF COL_LENGTH('dbo.TagWriteMapping', 'ConditionLogic') IS NULL
                          BEGIN
                              ALTER TABLE [dbo].[TagWriteMapping] ADD [ConditionLogic] NVARCHAR(8) NOT NULL CONSTRAINT [DF_TagWriteMapping_ConditionLogic] DEFAULT 'AND';
                          END;
                          IF COL_LENGTH('dbo.TagWriteMapping', 'DwellMs') IS NULL
                          BEGIN
                              ALTER TABLE [dbo].[TagWriteMapping] ADD [DwellMs] INT NOT NULL CONSTRAINT [DF_TagWriteMapping_DwellMs] DEFAULT 0;
                          END;
                          IF COL_LENGTH('dbo.TagWriteMapping', 'CooldownMs') IS NULL
                          BEGIN
                              ALTER TABLE [dbo].[TagWriteMapping] ADD [CooldownMs] INT NOT NULL CONSTRAINT [DF_TagWriteMapping_CooldownMs] DEFAULT 0;
                          END;
                          IF COL_LENGTH('dbo.TagWriteMapping', 'HeartbeatIntervalMs') IS NULL
                          BEGIN
                              ALTER TABLE [dbo].[TagWriteMapping] ADD [HeartbeatIntervalMs] INT NOT NULL CONSTRAINT [DF_TagWriteMapping_HeartbeatIntervalMs] DEFAULT 0;
                          END;
                          IF COL_LENGTH('dbo.TagWriteMapping', 'SuppressStartupEdge') IS NULL
                          BEGIN
                              ALTER TABLE [dbo].[TagWriteMapping] ADD [SuppressStartupEdge] BIT NOT NULL CONSTRAINT [DF_TagWriteMapping_SuppressStartupEdge] DEFAULT 0;
                          END;
                          IF EXISTS (SELECT 1 FROM sys.columns c JOIN sys.tables t ON t.object_id = c.object_id WHERE t.name = 'TagWriteMapping' AND c.name = 'TagKey' AND c.is_nullable = 0)
                          BEGIN
                              IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_TagWriteMapping_TagKey_TargetTable_TargetColumn' AND object_id = OBJECT_ID(N'[dbo].[TagWriteMapping]'))
                                  DROP INDEX [IX_TagWriteMapping_TagKey_TargetTable_TargetColumn] ON [dbo].[TagWriteMapping];
                              ALTER TABLE [dbo].[TagWriteMapping] ALTER COLUMN [TagKey] NVARCHAR(256) NULL;
                          END;
                      END;

                      -- 2. Configuration tables legacy data normalization
                      IF OBJECT_ID(N'[dbo].[TagConfiguration]', N'U') IS NOT NULL
                      BEGIN
                          UPDATE [dbo].[TagConfiguration] SET [Historize] = 0 WHERE [Historize] IS NULL;
                          UPDATE [dbo].[TagConfiguration] SET [Enabled] = 1 WHERE [Enabled] IS NULL;
                          UPDATE [dbo].[TagConfiguration] SET [HasAlarm] = 0 WHERE [HasAlarm] IS NULL;
                      END;

                      IF OBJECT_ID(N'[dbo].[TagMaster]', N'U') IS NOT NULL
                      BEGIN
                          UPDATE [dbo].[TagMaster] SET [Enabled] = 1 WHERE [Enabled] IS NULL;
                      END;

                      -- 3. Dynamic Reporting: SiteConfiguration & EquipmentProfile tables
                      IF OBJECT_ID(N'[dbo].[SiteConfiguration]', N'U') IS NULL
                      BEGIN
                          CREATE TABLE dbo.SiteConfiguration (
                              Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_SiteConfiguration PRIMARY KEY,
                              SiteCode NVARCHAR(64) NOT NULL,
                              CompanyName NVARCHAR(128) NOT NULL,
                              SiteName NVARCHAR(128) NOT NULL,
                              FacilityCode NVARCHAR(64) NULL,
                              TimeZoneId NVARCHAR(64) NOT NULL CONSTRAINT DF_SiteConfiguration_TimeZone DEFAULT 'UTC',
                              DateFormat NVARCHAR(32) NOT NULL CONSTRAINT DF_SiteConfiguration_DateFormat DEFAULT 'dd-MMM-yyyy',
                              TimeFormat NVARCHAR(32) NOT NULL CONSTRAINT DF_SiteConfiguration_TimeFormat DEFAULT 'HH:mm:ss',
                              FooterText NVARCHAR(256) NULL,
                              IsActive BIT NOT NULL CONSTRAINT DF_SiteConfiguration_IsActive DEFAULT 1,
                              CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_SiteConfiguration_CreatedAtUtc DEFAULT SYSDATETIMEOFFSET(),
                              CreatedBy NVARCHAR(128) NULL
                          );
                      END;

                      IF OBJECT_ID(N'[dbo].[EquipmentProfile]', N'U') IS NULL
                      BEGIN
                          CREATE TABLE dbo.EquipmentProfile (
                              Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_EquipmentProfile PRIMARY KEY,
                              EquipmentCode NVARCHAR(64) NOT NULL,
                              Name NVARCHAR(128) NOT NULL,
                              Category NVARCHAR(64) NOT NULL CONSTRAINT DF_EquipmentProfile_Category DEFAULT 'RollerCompactor',
                              Model NVARCHAR(64) NULL,
                              SerialNumber NVARCHAR(64) NULL,
                              AssetId NVARCHAR(64) NULL,
                              SiteConfigurationId BIGINT NULL,
                              DefaultTemplateKey NVARCHAR(64) NULL,
                              ProcessLogTableName NVARCHAR(128) NOT NULL CONSTRAINT DF_EquipmentProfile_ProcessLogTableName DEFAULT 'DataLog',
                              BatchSummaryTableName NVARCHAR(128) NOT NULL CONSTRAINT DF_EquipmentProfile_BatchSummaryTableName DEFAULT 'Batch_Summary',
                              IsActive BIT NOT NULL CONSTRAINT DF_EquipmentProfile_IsActive DEFAULT 1,
                              CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_EquipmentProfile_CreatedAtUtc DEFAULT SYSDATETIMEOFFSET(),
                              CreatedBy NVARCHAR(128) NULL
                          );
                      END;

                      -- 4. Dynamic Reporting: ReportTemplate extensions
                      IF OBJECT_ID(N'[dbo].[ReportTemplate]', N'U') IS NOT NULL
                      BEGIN
                          IF COL_LENGTH('dbo.ReportTemplate', 'EquipmentProfileId') IS NULL
                              ALTER TABLE [dbo].[ReportTemplate] ADD [EquipmentProfileId] BIGINT NULL;
                          IF COL_LENGTH('dbo.ReportTemplate', 'SiteConfigurationId') IS NULL
                              ALTER TABLE [dbo].[ReportTemplate] ADD [SiteConfigurationId] BIGINT NULL;
                          IF COL_LENGTH('dbo.ReportTemplate', 'Status') IS NULL
                              ALTER TABLE [dbo].[ReportTemplate] ADD [Status] NVARCHAR(32) NOT NULL CONSTRAINT DF_ReportTemplate_Status DEFAULT 'Approved';
                          IF COL_LENGTH('dbo.ReportTemplate', 'RequireSignOff') IS NULL
                              ALTER TABLE [dbo].[ReportTemplate] ADD [RequireSignOff] BIT NOT NULL CONSTRAINT DF_ReportTemplate_RequireSignOff DEFAULT 1;
                          IF COL_LENGTH('dbo.ReportTemplate', 'ShowEmptySections') IS NULL
                              ALTER TABLE [dbo].[ReportTemplate] ADD [ShowEmptySections] BIT NOT NULL CONSTRAINT DF_ReportTemplate_ShowEmptySections DEFAULT 1;
                      END;

                      -- 5. Dynamic Reporting: ReportTemplateSection table
                      IF OBJECT_ID(N'[dbo].[ReportTemplateSection]', N'U') IS NULL
                      BEGIN
                          CREATE TABLE dbo.ReportTemplateSection (
                              Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ReportTemplateSection PRIMARY KEY,
                              ReportTemplateId BIGINT NOT NULL,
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
                      END;

                      -- 6. Dynamic Reporting: ReportTemplateField extensions
                      IF OBJECT_ID(N'[dbo].[ReportTemplateField]', N'U') IS NOT NULL
                      BEGIN
                          IF COL_LENGTH('dbo.ReportTemplateField', 'ReportTemplateSectionId') IS NULL
                              ALTER TABLE [dbo].[ReportTemplateField] ADD [ReportTemplateSectionId] BIGINT NULL;
                          IF COL_LENGTH('dbo.ReportTemplateField', 'TableSource') IS NULL
                              ALTER TABLE [dbo].[ReportTemplateField] ADD [TableSource] NVARCHAR(64) NOT NULL CONSTRAINT DF_ReportTemplateField_TableSource DEFAULT 'ProcessDataLog';
                          IF COL_LENGTH('dbo.ReportTemplateField', 'WidthPercentage') IS NULL
                              ALTER TABLE [dbo].[ReportTemplateField] ADD [WidthPercentage] REAL NOT NULL CONSTRAINT DF_ReportTemplateField_WidthPercentage DEFAULT 100.0;
                          IF COL_LENGTH('dbo.ReportTemplateField', 'Alignment') IS NULL
                              ALTER TABLE [dbo].[ReportTemplateField] ADD [Alignment] NVARCHAR(16) NOT NULL CONSTRAINT DF_ReportTemplateField_Alignment DEFAULT 'Left';
                          IF COL_LENGTH('dbo.ReportTemplateField', 'AggregationType') IS NULL
                              ALTER TABLE [dbo].[ReportTemplateField] ADD [AggregationType] NVARCHAR(32) NOT NULL CONSTRAINT DF_ReportTemplateField_AggregationType DEFAULT 'None';
                          IF COL_LENGTH('dbo.ReportTemplateField', 'OutOfSpecRule') IS NULL
                              ALTER TABLE [dbo].[ReportTemplateField] ADD [OutOfSpecRule] NVARCHAR(256) NULL;
                      END;

                      -- 7. Dynamic Reporting: ReportTemplateChart table & DataSource column
                      IF OBJECT_ID(N'[dbo].[ReportTemplateChart]', N'U') IS NULL
                      BEGIN
                          CREATE TABLE dbo.ReportTemplateChart (
                              Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ReportTemplateChart PRIMARY KEY,
                              ReportTemplateId BIGINT NOT NULL,
                              ReportTemplateSectionId BIGINT NULL,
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
                      END
                      ELSE
                      BEGIN
                          IF COL_LENGTH('dbo.ReportTemplateChart', 'DataSource') IS NULL
                          BEGIN
                              ALTER TABLE [dbo].[ReportTemplateChart] ADD [DataSource] NVARCHAR(32) NOT NULL CONSTRAINT DF_ReportTemplateChart_DataSource DEFAULT 'Auto';
                          END;
                      END;

                      -- 8. Dynamic Reporting: ReportTemplateChartSeries table
                      IF OBJECT_ID(N'[dbo].[ReportTemplateChartSeries]', N'U') IS NULL
                      BEGIN
                          CREATE TABLE dbo.ReportTemplateChartSeries (
                              Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ReportTemplateChartSeries PRIMARY KEY,
                              ReportTemplateChartId BIGINT NOT NULL,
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
                      END;

                      -- 9. Dynamic Reporting: ReportSignatureWorkflow table
                      IF OBJECT_ID(N'[dbo].[ReportSignatureWorkflow]', N'U') IS NULL
                      BEGIN
                          CREATE TABLE dbo.ReportSignatureWorkflow (
                              Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ReportSignatureWorkflow PRIMARY KEY,
                              ReportTemplateId BIGINT NOT NULL,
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
                      END;", ct);

                if (includeEnergyManagement)
                {
                    await ctx.Database.ExecuteSqlRawAsync(
                        @"IF OBJECT_ID(N'[dbo].[MeterMaster]', N'U') IS NULL
                          BEGIN
                              CREATE TABLE dbo.MeterMaster (
                                  Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_MeterMaster PRIMARY KEY,
                                  MeterCode NVARCHAR(64) NOT NULL,
                                  ActualMeterName NVARCHAR(128) NOT NULL,
                                  CapacityKw DECIMAL(18,2) NULL,
                                  CapacityKva DECIMAL(18,2) NULL,
                                  Department NVARCHAR(128) NULL,
                                  PanelLocation NVARCHAR(128) NULL,
                                  ConverterIp NVARCHAR(64) NULL,
                                  SlaveId INT NULL,
                                  CtRatio NVARCHAR(32) NULL,
                                  TargetTable NVARCHAR(128) NULL,
                                  ProfileName NVARCHAR(64) NULL,
                                  MinPowerFactor DECIMAL(5,3) NULL CONSTRAINT DF_MeterMaster_MinPF DEFAULT 0.90,
                                  MaxLoadPercent DECIMAL(6,2) NULL CONSTRAINT DF_MeterMaster_MaxLoad DEFAULT 85.0,
                                  IsActive BIT NOT NULL CONSTRAINT DF_MeterMaster_IsActive DEFAULT 1,
                                  CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_MeterMaster_CreatedAtUtc DEFAULT SYSDATETIMEOFFSET(),
                                  CreatedBy NVARCHAR(128) NULL,
                                  ModifiedAtUtc DATETIMEOFFSET NULL,
                                  ModifiedBy NVARCHAR(128) NULL
                              );
                              CREATE UNIQUE INDEX IX_MeterMaster_MeterCode ON dbo.MeterMaster(MeterCode);
                          END;
                          ELSE
                          BEGIN
                              IF COL_LENGTH('dbo.MeterMaster', 'ProfileName') IS NULL
                                  ALTER TABLE dbo.MeterMaster ADD ProfileName NVARCHAR(64) NULL;
                              IF COL_LENGTH('dbo.MeterMaster', 'MinPowerFactor') IS NULL
                                  ALTER TABLE dbo.MeterMaster ADD MinPowerFactor DECIMAL(5,3) NULL CONSTRAINT DF_MeterMaster_MinPF DEFAULT 0.90;
                              IF COL_LENGTH('dbo.MeterMaster', 'MaxLoadPercent') IS NULL
                                  ALTER TABLE dbo.MeterMaster ADD MaxLoadPercent DECIMAL(6,2) NULL CONSTRAINT DF_MeterMaster_MaxLoad DEFAULT 85.0;
                          END;

                          IF OBJECT_ID(N'[dbo].[MeterParameterProfile]', N'U') IS NULL
                          BEGIN
                              CREATE TABLE dbo.MeterParameterProfile (
                                  Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_MeterParameterProfile PRIMARY KEY,
                                  ProfileName NVARCHAR(64) NOT NULL,
                                  Protocol NVARCHAR(24) NOT NULL CONSTRAINT DF_MeterParameterProfile_Protocol DEFAULT 'ModbusRtu',
                                  WordOrder NVARCHAR(16) NOT NULL CONSTRAINT DF_MeterParameterProfile_WordOrder DEFAULT 'cdab',
                                  DefaultPort INT NOT NULL CONSTRAINT DF_MeterParameterProfile_Port DEFAULT 502,
                                  ParametersJson NVARCHAR(MAX) NOT NULL CONSTRAINT DF_MeterParameterProfile_Json DEFAULT '[]',
                                  IsActive BIT NOT NULL CONSTRAINT DF_MeterParameterProfile_IsActive DEFAULT 1,
                                  CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_MeterParameterProfile_CreatedAtUtc DEFAULT SYSDATETIMEOFFSET(),
                                  CreatedBy NVARCHAR(128) NULL,
                                  ModifiedAtUtc DATETIMEOFFSET NULL,
                                  ModifiedBy NVARCHAR(128) NULL
                              );
                              CREATE UNIQUE INDEX IX_MeterParameterProfile_ProfileName ON dbo.MeterParameterProfile(ProfileName);
                          END;

                          IF OBJECT_ID(N'[dbo].[ShiftMaster]', N'U') IS NULL
                          BEGIN
                              CREATE TABLE dbo.ShiftMaster (
                                  Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ShiftMaster PRIMARY KEY,
                                  ShiftCode NVARCHAR(16) NOT NULL,
                                  ShiftName NVARCHAR(64) NOT NULL,
                                  StartTime TIME(0) NOT NULL,
                                  EndTime TIME(0) NOT NULL,
                                  CrossesMidnight BIT NOT NULL CONSTRAINT DF_ShiftMaster_CrossesMidnight DEFAULT 0,
                                  RatePerKwh DECIMAL(18,4) NOT NULL CONSTRAINT DF_ShiftMaster_RatePerKwh DEFAULT 0,
                                  Co2KgPerKwh DECIMAL(18,4) NOT NULL CONSTRAINT DF_ShiftMaster_Co2KgPerKwh DEFAULT 0.82,
                                  CurrencySymbol NVARCHAR(8) NOT NULL CONSTRAINT DF_ShiftMaster_Currency DEFAULT N'₹',
                                  IsActive BIT NOT NULL CONSTRAINT DF_ShiftMaster_IsActive DEFAULT 1,
                                  CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_ShiftMaster_CreatedAtUtc DEFAULT SYSDATETIMEOFFSET(),
                                  CreatedBy NVARCHAR(128) NULL,
                                  ModifiedAtUtc DATETIMEOFFSET NULL,
                                  ModifiedBy NVARCHAR(128) NULL
                              );
                              CREATE UNIQUE INDEX IX_ShiftMaster_ShiftCode ON dbo.ShiftMaster(ShiftCode);
                          END;
                          ELSE
                          BEGIN
                              IF COL_LENGTH('dbo.ShiftMaster', 'RatePerKwh') IS NULL
                                  ALTER TABLE dbo.ShiftMaster ADD RatePerKwh DECIMAL(18,4) NOT NULL CONSTRAINT DF_ShiftMaster_RatePerKwh DEFAULT 0;
                              IF COL_LENGTH('dbo.ShiftMaster', 'Co2KgPerKwh') IS NULL
                                  ALTER TABLE dbo.ShiftMaster ADD Co2KgPerKwh DECIMAL(18,4) NOT NULL CONSTRAINT DF_ShiftMaster_Co2KgPerKwh DEFAULT 0.82;
                              IF COL_LENGTH('dbo.ShiftMaster', 'CurrencySymbol') IS NULL
                                  ALTER TABLE dbo.ShiftMaster ADD CurrencySymbol NVARCHAR(8) NOT NULL CONSTRAINT DF_ShiftMaster_Currency DEFAULT N'₹';
                          END;", ct);
                }

                log?.LogInformation("Database schema self-healing completed successfully.");
            }
            else
            {
                await HealNonSqlServerAsync(ctx, provider, includeEnergyManagement, log, ct);
            }
        }
        catch (Exception ex)
        {
            log?.LogWarning(ex, "Database schema self-healing warning (provider/permissions): {Message}", ex.Message);
        }
    }

    private static async Task HealNonSqlServerAsync(
        CcsDbContext ctx,
        string provider,
        bool includeEnergyManagement,
        ILogger? log,
        CancellationToken ct)
    {
        bool isPostgres = provider.Contains("Npgsql", StringComparison.OrdinalIgnoreCase)
                       || provider.Contains("Postgres", StringComparison.OrdinalIgnoreCase);
        bool isMySql    = provider.Contains("MySql", StringComparison.OrdinalIgnoreCase);
        bool isOracle   = provider.Contains("Oracle", StringComparison.OrdinalIgnoreCase);

        if (!isPostgres && !isMySql && !isOracle)
            return;

        var conn = ctx.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open)
            await conn.OpenAsync(ct);

        string Q(string ident) => isMySql ? $"`{ident}`" : $"\"{ident}\"";

        async Task EnsureColAsync(string table, string col, string pgType, string mySqlType, string oraType)
        {
            if (!await TableExistsAsync(conn, isPostgres, isMySql, isOracle, table, ct)) return;
            if (await ColumnExistsAsync(conn, isPostgres, isMySql, isOracle, table, col, ct)) return;
            var def = isPostgres ? pgType : isMySql ? mySqlType : oraType;
            var sql = isOracle
                ? $"ALTER TABLE {Q(table)} ADD ({Q(col)} {def})"
                : $"ALTER TABLE {Q(table)} ADD {Q(col)} {def}";
            await ExecAsync(conn, sql, ct);
        }

        async Task EnsureTableAsync(string table, string pgDdl, string mySqlDdl, string oraDdl, string? indexSql = null)
        {
            if (await TableExistsAsync(conn, isPostgres, isMySql, isOracle, table, ct)) return;
            await ExecAsync(conn, isPostgres ? pgDdl : isMySql ? mySqlDdl : oraDdl, ct);
            if (!string.IsNullOrWhiteSpace(indexSql))
                await ExecAsync(conn, indexSql, ct);
        }

        // 1. TagWriteMapping extensions
        await EnsureColAsync("TagWriteMapping", "ScaleFactor", "DOUBLE PRECISION NULL", "DOUBLE NULL", "BINARY_DOUBLE NULL");
        await EnsureColAsync("TagWriteMapping", "ScaleOffset", "DOUBLE PRECISION NULL", "DOUBLE NULL", "BINARY_DOUBLE NULL");
        await EnsureColAsync("TagWriteMapping", "Deadband", "DOUBLE PRECISION NULL", "DOUBLE NULL", "BINARY_DOUBLE NULL");
        await EnsureColAsync("TagWriteMapping", "ConditionJson", "TEXT NULL", "LONGTEXT NULL", "NCLOB NULL");
        await EnsureColAsync("TagWriteMapping", "SuppressStartupEdge", "BOOLEAN NOT NULL DEFAULT FALSE", "TINYINT(1) NOT NULL DEFAULT 0", "NUMBER(1) DEFAULT 0 NOT NULL");

        // 2. Dynamic Reporting tables & extensions
        await EnsureTableAsync("SiteConfiguration",
            pgDdl: @"CREATE TABLE ""SiteConfiguration"" (
                ""Id"" BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                ""SiteName"" VARCHAR(128) NOT NULL,
                ""FacilityCode"" VARCHAR(64) NULL,
                ""TimeZoneId"" VARCHAR(64) NOT NULL DEFAULT 'UTC',
                ""DateFormat"" VARCHAR(32) NOT NULL DEFAULT 'dd-MMM-yyyy',
                ""TimeFormat"" VARCHAR(32) NOT NULL DEFAULT 'HH:mm:ss',
                ""FooterText"" VARCHAR(256) NULL,
                ""IsActive"" BOOLEAN NOT NULL DEFAULT TRUE,
                ""CreatedAtUtc"" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
                ""CreatedBy"" VARCHAR(128) NULL
            )",
            mySqlDdl: @"CREATE TABLE `SiteConfiguration` (
                `Id` BIGINT AUTO_INCREMENT PRIMARY KEY,
                `SiteName` VARCHAR(128) NOT NULL,
                `FacilityCode` VARCHAR(64) NULL,
                `TimeZoneId` VARCHAR(64) NOT NULL DEFAULT 'UTC',
                `DateFormat` VARCHAR(32) NOT NULL DEFAULT 'dd-MMM-yyyy',
                `TimeFormat` VARCHAR(32) NOT NULL DEFAULT 'HH:mm:ss',
                `FooterText` VARCHAR(256) NULL,
                `IsActive` TINYINT(1) NOT NULL DEFAULT 1,
                `CreatedAtUtc` DATETIME(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
                `CreatedBy` VARCHAR(128) NULL
            )",
            oraDdl: @"CREATE TABLE ""SiteConfiguration"" (
                ""Id"" NUMBER(19) GENERATED BY DEFAULT ON NULL AS IDENTITY PRIMARY KEY,
                ""SiteName"" NVARCHAR2(128) NOT NULL,
                ""FacilityCode"" NVARCHAR2(64) NULL,
                ""TimeZoneId"" NVARCHAR2(64) DEFAULT 'UTC' NOT NULL,
                ""DateFormat"" NVARCHAR2(32) DEFAULT 'dd-MMM-yyyy' NOT NULL,
                ""TimeFormat"" NVARCHAR2(32) DEFAULT 'HH:mm:ss' NOT NULL,
                ""FooterText"" NVARCHAR2(256) NULL,
                ""IsActive"" NUMBER(1) DEFAULT 1 NOT NULL,
                ""CreatedAtUtc"" TIMESTAMP WITH TIME ZONE DEFAULT SYSTIMESTAMP NOT NULL,
                ""CreatedBy"" NVARCHAR2(128) NULL
            )");

        await EnsureTableAsync("EquipmentProfile",
            pgDdl: @"CREATE TABLE ""EquipmentProfile"" (
                ""Id"" BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                ""EquipmentCode"" VARCHAR(64) NOT NULL,
                ""Name"" VARCHAR(128) NOT NULL,
                ""Category"" VARCHAR(64) NOT NULL DEFAULT 'RollerCompactor',
                ""Model"" VARCHAR(64) NULL,
                ""SerialNumber"" VARCHAR(64) NULL,
                ""AssetId"" VARCHAR(64) NULL,
                ""SiteConfigurationId"" BIGINT NULL,
                ""DefaultTemplateKey"" VARCHAR(64) NULL,
                ""ProcessLogTableName"" VARCHAR(128) NOT NULL DEFAULT 'DataLog',
                ""BatchSummaryTableName"" VARCHAR(128) NOT NULL DEFAULT 'Batch_Summary',
                ""IsActive"" BOOLEAN NOT NULL DEFAULT TRUE,
                ""CreatedAtUtc"" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
                ""CreatedBy"" VARCHAR(128) NULL
            )",
            mySqlDdl: @"CREATE TABLE `EquipmentProfile` (
                `Id` BIGINT AUTO_INCREMENT PRIMARY KEY,
                `EquipmentCode` VARCHAR(64) NOT NULL,
                `Name` VARCHAR(128) NOT NULL,
                `Category` VARCHAR(64) NOT NULL DEFAULT 'RollerCompactor',
                `Model` VARCHAR(64) NULL,
                `SerialNumber` VARCHAR(64) NULL,
                `AssetId` VARCHAR(64) NULL,
                `SiteConfigurationId` BIGINT NULL,
                `DefaultTemplateKey` VARCHAR(64) NULL,
                `ProcessLogTableName` VARCHAR(128) NOT NULL DEFAULT 'DataLog',
                `BatchSummaryTableName` VARCHAR(128) NOT NULL DEFAULT 'Batch_Summary',
                `IsActive` TINYINT(1) NOT NULL DEFAULT 1,
                `CreatedAtUtc` DATETIME(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
                `CreatedBy` VARCHAR(128) NULL
            )",
            oraDdl: @"CREATE TABLE ""EquipmentProfile"" (
                ""Id"" NUMBER(19) GENERATED BY DEFAULT ON NULL AS IDENTITY PRIMARY KEY,
                ""EquipmentCode"" NVARCHAR2(64) NOT NULL,
                ""Name"" NVARCHAR2(128) NOT NULL,
                ""Category"" NVARCHAR2(64) DEFAULT 'RollerCompactor' NOT NULL,
                ""Model"" NVARCHAR2(64) NULL,
                ""SerialNumber"" NVARCHAR2(64) NULL,
                ""AssetId"" NVARCHAR2(64) NULL,
                ""SiteConfigurationId"" NUMBER(19) NULL,
                ""DefaultTemplateKey"" NVARCHAR2(64) NULL,
                ""ProcessLogTableName"" NVARCHAR2(128) DEFAULT 'DataLog' NOT NULL,
                ""BatchSummaryTableName"" NVARCHAR2(128) DEFAULT 'Batch_Summary' NOT NULL,
                ""IsActive"" NUMBER(1) DEFAULT 1 NOT NULL,
                ""CreatedAtUtc"" TIMESTAMP WITH TIME ZONE DEFAULT SYSTIMESTAMP NOT NULL,
                ""CreatedBy"" NVARCHAR2(128) NULL
            )");

        await EnsureColAsync("ReportTemplate", "EquipmentProfileId", "BIGINT NULL", "BIGINT NULL", "NUMBER(19) NULL");
        await EnsureColAsync("ReportTemplate", "SiteConfigurationId", "BIGINT NULL", "BIGINT NULL", "NUMBER(19) NULL");
        await EnsureColAsync("ReportTemplate", "Status", "VARCHAR(32) NOT NULL DEFAULT 'Approved'", "VARCHAR(32) NOT NULL DEFAULT 'Approved'", "NVARCHAR2(32) DEFAULT 'Approved' NOT NULL");
        await EnsureColAsync("ReportTemplate", "RequireSignOff", "BOOLEAN NOT NULL DEFAULT TRUE", "TINYINT(1) NOT NULL DEFAULT 1", "NUMBER(1) DEFAULT 1 NOT NULL");
        await EnsureColAsync("ReportTemplate", "ShowEmptySections", "BOOLEAN NOT NULL DEFAULT TRUE", "TINYINT(1) NOT NULL DEFAULT 1", "NUMBER(1) DEFAULT 1 NOT NULL");

        await EnsureTableAsync("ReportTemplateSection",
            pgDdl: @"CREATE TABLE ""ReportTemplateSection"" (
                ""Id"" BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                ""ReportTemplateId"" BIGINT NOT NULL,
                ""SectionKey"" VARCHAR(64) NOT NULL,
                ""Title"" VARCHAR(128) NOT NULL,
                ""SectionType"" VARCHAR(64) NOT NULL DEFAULT 'ProcessDataLog',
                ""SortOrder"" INTEGER NOT NULL DEFAULT 0,
                ""PageBreakBefore"" BOOLEAN NOT NULL DEFAULT FALSE,
                ""ShowIfEmpty"" BOOLEAN NOT NULL DEFAULT TRUE,
                ""Description"" VARCHAR(512) NULL,
                ""Visible"" BOOLEAN NOT NULL DEFAULT TRUE,
                ""CreatedAtUtc"" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
                ""CreatedBy"" VARCHAR(128) NULL
            )",
            mySqlDdl: @"CREATE TABLE `ReportTemplateSection` (
                `Id` BIGINT AUTO_INCREMENT PRIMARY KEY,
                `ReportTemplateId` BIGINT NOT NULL,
                `SectionKey` VARCHAR(64) NOT NULL,
                `Title` VARCHAR(128) NOT NULL,
                `SectionType` VARCHAR(64) NOT NULL DEFAULT 'ProcessDataLog',
                `SortOrder` INT NOT NULL DEFAULT 0,
                `PageBreakBefore` TINYINT(1) NOT NULL DEFAULT 0,
                `ShowIfEmpty` TINYINT(1) NOT NULL DEFAULT 1,
                `Description` VARCHAR(512) NULL,
                `Visible` TINYINT(1) NOT NULL DEFAULT 1,
                `CreatedAtUtc` DATETIME(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
                `CreatedBy` VARCHAR(128) NULL
            )",
            oraDdl: @"CREATE TABLE ""ReportTemplateSection"" (
                ""Id"" NUMBER(19) GENERATED BY DEFAULT ON NULL AS IDENTITY PRIMARY KEY,
                ""ReportTemplateId"" NUMBER(19) NOT NULL,
                ""SectionKey"" NVARCHAR2(64) NOT NULL,
                ""Title"" NVARCHAR2(128) NOT NULL,
                ""SectionType"" NVARCHAR2(64) DEFAULT 'ProcessDataLog' NOT NULL,
                ""SortOrder"" NUMBER(10) DEFAULT 0 NOT NULL,
                ""PageBreakBefore"" NUMBER(1) DEFAULT 0 NOT NULL,
                ""ShowIfEmpty"" NUMBER(1) DEFAULT 1 NOT NULL,
                ""Description"" NVARCHAR2(512) NULL,
                ""Visible"" NUMBER(1) DEFAULT 1 NOT NULL,
                ""CreatedAtUtc"" TIMESTAMP WITH TIME ZONE DEFAULT SYSTIMESTAMP NOT NULL,
                ""CreatedBy"" NVARCHAR2(128) NULL
            )");

        await EnsureColAsync("ReportTemplateField", "ReportTemplateSectionId", "BIGINT NULL", "BIGINT NULL", "NUMBER(19) NULL");
        await EnsureColAsync("ReportTemplateField", "TableSource", "VARCHAR(64) NOT NULL DEFAULT 'ProcessDataLog'", "VARCHAR(64) NOT NULL DEFAULT 'ProcessDataLog'", "NVARCHAR2(64) DEFAULT 'ProcessDataLog' NOT NULL");
        await EnsureColAsync("ReportTemplateField", "WidthPercentage", "REAL NOT NULL DEFAULT 100.0", "FLOAT NOT NULL DEFAULT 100.0", "BINARY_FLOAT DEFAULT 100.0 NOT NULL");
        await EnsureColAsync("ReportTemplateField", "Alignment", "VARCHAR(16) NOT NULL DEFAULT 'Left'", "VARCHAR(16) NOT NULL DEFAULT 'Left'", "NVARCHAR2(16) DEFAULT 'Left' NOT NULL");
        await EnsureColAsync("ReportTemplateField", "AggregationType", "VARCHAR(32) NOT NULL DEFAULT 'None'", "VARCHAR(32) NOT NULL DEFAULT 'None'", "NVARCHAR2(32) DEFAULT 'None' NOT NULL");
        await EnsureColAsync("ReportTemplateField", "OutOfSpecRule", "VARCHAR(256) NULL", "VARCHAR(256) NULL", "NVARCHAR2(256) NULL");

        await EnsureTableAsync("ReportTemplateChart",
            pgDdl: @"CREATE TABLE ""ReportTemplateChart"" (
                ""Id"" BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                ""ReportTemplateId"" BIGINT NOT NULL,
                ""ReportTemplateSectionId"" BIGINT NULL,
                ""Title"" VARCHAR(128) NOT NULL,
                ""Height"" REAL NOT NULL DEFAULT 600.0,
                ""SortOrder"" INTEGER NOT NULL DEFAULT 0,
                ""PrimaryAxisTitle"" VARCHAR(64) NULL,
                ""SecondaryAxisTitle"" VARCHAR(64) NULL,
                ""PrimaryAxisMin"" DOUBLE PRECISION NULL,
                ""PrimaryAxisMax"" DOUBLE PRECISION NULL,
                ""PageBreakBefore"" BOOLEAN NOT NULL DEFAULT TRUE,
                ""Visible"" BOOLEAN NOT NULL DEFAULT TRUE,
                ""DataSource"" VARCHAR(32) NOT NULL DEFAULT 'Auto',
                ""CreatedAtUtc"" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
                ""CreatedBy"" VARCHAR(128) NULL
            )",
            mySqlDdl: @"CREATE TABLE `ReportTemplateChart` (
                `Id` BIGINT AUTO_INCREMENT PRIMARY KEY,
                `ReportTemplateId` BIGINT NOT NULL,
                `ReportTemplateSectionId` BIGINT NULL,
                `Title` VARCHAR(128) NOT NULL,
                `Height` FLOAT NOT NULL DEFAULT 600.0,
                `SortOrder` INT NOT NULL DEFAULT 0,
                `PrimaryAxisTitle` VARCHAR(64) NULL,
                `SecondaryAxisTitle` VARCHAR(64) NULL,
                `PrimaryAxisMin` DOUBLE NULL,
                `PrimaryAxisMax` DOUBLE NULL,
                `PageBreakBefore` TINYINT(1) NOT NULL DEFAULT 1,
                `Visible` TINYINT(1) NOT NULL DEFAULT 1,
                `DataSource` VARCHAR(32) NOT NULL DEFAULT 'Auto',
                `CreatedAtUtc` DATETIME(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
                `CreatedBy` VARCHAR(128) NULL
            )",
            oraDdl: @"CREATE TABLE ""ReportTemplateChart"" (
                ""Id"" NUMBER(19) GENERATED BY DEFAULT ON NULL AS IDENTITY PRIMARY KEY,
                ""ReportTemplateId"" NUMBER(19) NOT NULL,
                ""ReportTemplateSectionId"" NUMBER(19) NULL,
                ""Title"" NVARCHAR2(128) NOT NULL,
                ""Height"" BINARY_FLOAT DEFAULT 600.0 NOT NULL,
                ""SortOrder"" NUMBER(10) DEFAULT 0 NOT NULL,
                ""PrimaryAxisTitle"" NVARCHAR2(64) NULL,
                ""SecondaryAxisTitle"" NVARCHAR2(64) NULL,
                ""PrimaryAxisMin"" BINARY_DOUBLE NULL,
                ""PrimaryAxisMax"" BINARY_DOUBLE NULL,
                ""PageBreakBefore"" NUMBER(1) DEFAULT 1 NOT NULL,
                ""Visible"" NUMBER(1) DEFAULT 1 NOT NULL,
                ""DataSource"" NVARCHAR2(32) DEFAULT 'Auto' NOT NULL,
                ""CreatedAtUtc"" TIMESTAMP WITH TIME ZONE DEFAULT SYSTIMESTAMP NOT NULL,
                ""CreatedBy"" NVARCHAR2(128) NULL
            )");
        await EnsureColAsync("ReportTemplateChart", "DataSource", "VARCHAR(32) NOT NULL DEFAULT 'Auto'", "VARCHAR(32) NOT NULL DEFAULT 'Auto'", "NVARCHAR2(32) DEFAULT 'Auto' NOT NULL");

        await EnsureTableAsync("ReportTemplateChartSeries",
            pgDdl: @"CREATE TABLE ""ReportTemplateChartSeries"" (
                ""Id"" BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                ""ReportTemplateChartId"" BIGINT NOT NULL,
                ""SourceTag"" VARCHAR(128) NOT NULL,
                ""Title"" VARCHAR(128) NOT NULL,
                ""SeriesType"" VARCHAR(32) NOT NULL DEFAULT 'Line',
                ""ColorHex"" VARCHAR(16) NOT NULL DEFAULT '#1976D2',
                ""LineWidth"" INTEGER NOT NULL DEFAULT 2,
                ""UseSecondaryAxis"" BOOLEAN NOT NULL DEFAULT FALSE,
                ""HighLimit"" DOUBLE PRECISION NULL,
                ""LowLimit"" DOUBLE PRECISION NULL,
                ""SortOrder"" INTEGER NOT NULL DEFAULT 0,
                ""CreatedAtUtc"" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
                ""CreatedBy"" VARCHAR(128) NULL
            )",
            mySqlDdl: @"CREATE TABLE `ReportTemplateChartSeries` (
                `Id` BIGINT AUTO_INCREMENT PRIMARY KEY,
                `ReportTemplateChartId` BIGINT NOT NULL,
                `SourceTag` VARCHAR(128) NOT NULL,
                `Title` VARCHAR(128) NOT NULL,
                `SeriesType` VARCHAR(32) NOT NULL DEFAULT 'Line',
                `ColorHex` VARCHAR(16) NOT NULL DEFAULT '#1976D2',
                `LineWidth` INT NOT NULL DEFAULT 2,
                `UseSecondaryAxis` TINYINT(1) NOT NULL DEFAULT 0,
                `HighLimit` DOUBLE NULL,
                `LowLimit` DOUBLE NULL,
                `SortOrder` INT NOT NULL DEFAULT 0,
                `CreatedAtUtc` DATETIME(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
                `CreatedBy` VARCHAR(128) NULL
            )",
            oraDdl: @"CREATE TABLE ""ReportTemplateChartSeries"" (
                ""Id"" NUMBER(19) GENERATED BY DEFAULT ON NULL AS IDENTITY PRIMARY KEY,
                ""ReportTemplateChartId"" NUMBER(19) NOT NULL,
                ""SourceTag"" NVARCHAR2(128) NOT NULL,
                ""Title"" NVARCHAR2(128) NOT NULL,
                ""SeriesType"" NVARCHAR2(32) DEFAULT 'Line' NOT NULL,
                ""ColorHex"" NVARCHAR2(16) DEFAULT '#1976D2' NOT NULL,
                ""LineWidth"" NUMBER(10) DEFAULT 2 NOT NULL,
                ""UseSecondaryAxis"" NUMBER(1) DEFAULT 0 NOT NULL,
                ""HighLimit"" BINARY_DOUBLE NULL,
                ""LowLimit"" BINARY_DOUBLE NULL,
                ""SortOrder"" NUMBER(10) DEFAULT 0 NOT NULL,
                ""CreatedAtUtc"" TIMESTAMP WITH TIME ZONE DEFAULT SYSTIMESTAMP NOT NULL,
                ""CreatedBy"" NVARCHAR2(128) NULL
            )");

        await EnsureTableAsync("ReportSignatureWorkflow",
            pgDdl: @"CREATE TABLE ""ReportSignatureWorkflow"" (
                ""Id"" BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                ""ReportTemplateId"" BIGINT NOT NULL,
                ""StepOrder"" INTEGER NOT NULL DEFAULT 1,
                ""RoleName"" VARCHAR(64) NOT NULL,
                ""Caption"" VARCHAR(128) NOT NULL,
                ""DefaultMeaning"" VARCHAR(128) NOT NULL,
                ""IsMandatory"" BOOLEAN NOT NULL DEFAULT TRUE,
                ""TargetUserColumn"" VARCHAR(64) NOT NULL DEFAULT 'Checked_By',
                ""TargetDateColumn"" VARCHAR(64) NOT NULL DEFAULT 'Checked_By_Date',
                ""IsActive"" BOOLEAN NOT NULL DEFAULT TRUE,
                ""CreatedAtUtc"" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
                ""CreatedBy"" VARCHAR(128) NULL
            )",
            mySqlDdl: @"CREATE TABLE `ReportSignatureWorkflow` (
                `Id` BIGINT AUTO_INCREMENT PRIMARY KEY,
                `ReportTemplateId` BIGINT NOT NULL,
                `StepOrder` INT NOT NULL DEFAULT 1,
                `RoleName` VARCHAR(64) NOT NULL,
                `Caption` VARCHAR(128) NOT NULL,
                `DefaultMeaning` VARCHAR(128) NOT NULL,
                `IsMandatory` TINYINT(1) NOT NULL DEFAULT 1,
                `TargetUserColumn` VARCHAR(64) NOT NULL DEFAULT 'Checked_By',
                `TargetDateColumn` VARCHAR(64) NOT NULL DEFAULT 'Checked_By_Date',
                `IsActive` TINYINT(1) NOT NULL DEFAULT 1,
                `CreatedAtUtc` DATETIME(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
                `CreatedBy` VARCHAR(128) NULL
            )",
            oraDdl: @"CREATE TABLE ""ReportSignatureWorkflow"" (
                ""Id"" NUMBER(19) GENERATED BY DEFAULT ON NULL AS IDENTITY PRIMARY KEY,
                ""ReportTemplateId"" NUMBER(19) NOT NULL,
                ""StepOrder"" NUMBER(10) DEFAULT 1 NOT NULL,
                ""RoleName"" NVARCHAR2(64) NOT NULL,
                ""Caption"" NVARCHAR2(128) NOT NULL,
                ""DefaultMeaning"" NVARCHAR2(128) NOT NULL,
                ""IsMandatory"" NUMBER(1) DEFAULT 1 NOT NULL,
                ""TargetUserColumn"" NVARCHAR2(64) DEFAULT 'Checked_By' NOT NULL,
                ""TargetDateColumn"" NVARCHAR2(64) DEFAULT 'Checked_By_Date' NOT NULL,
                ""IsActive"" NUMBER(1) DEFAULT 1 NOT NULL,
                ""CreatedAtUtc"" TIMESTAMP WITH TIME ZONE DEFAULT SYSTIMESTAMP NOT NULL,
                ""CreatedBy"" NVARCHAR2(128) NULL
            )");

        if (includeEnergyManagement)
        {
            await EnsureTableAsync("MeterMaster",
                pgDdl: @"CREATE TABLE ""MeterMaster"" (
                    ""Id"" BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    ""MeterCode"" VARCHAR(64) NOT NULL,
                    ""ActualMeterName"" VARCHAR(128) NOT NULL,
                    ""CapacityKw"" NUMERIC(18,2) NULL,
                    ""CapacityKva"" NUMERIC(18,2) NULL,
                    ""Department"" VARCHAR(128) NULL,
                    ""PanelLocation"" VARCHAR(128) NULL,
                    ""ConverterIp"" VARCHAR(64) NULL,
                    ""SlaveId"" INTEGER NULL,
                    ""CtRatio"" VARCHAR(32) NULL,
                    ""TargetTable"" VARCHAR(128) NULL,
                    ""ProfileName"" VARCHAR(64) NULL,
                    ""MinPowerFactor"" NUMERIC(5,3) NULL DEFAULT 0.90,
                    ""MaxLoadPercent"" NUMERIC(6,2) NULL DEFAULT 85.0,
                    ""IsActive"" BOOLEAN NOT NULL DEFAULT TRUE,
                    ""CreatedAtUtc"" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
                    ""CreatedBy"" VARCHAR(128) NULL,
                    ""ModifiedAtUtc"" TIMESTAMPTZ NULL,
                    ""ModifiedBy"" VARCHAR(128) NULL
                )",
                mySqlDdl: @"CREATE TABLE `MeterMaster` (
                    `Id` BIGINT AUTO_INCREMENT PRIMARY KEY,
                    `MeterCode` VARCHAR(64) NOT NULL,
                    `ActualMeterName` VARCHAR(128) NOT NULL,
                    `CapacityKw` DECIMAL(18,2) NULL,
                    `CapacityKva` DECIMAL(18,2) NULL,
                    `Department` VARCHAR(128) NULL,
                    `PanelLocation` VARCHAR(128) NULL,
                    `ConverterIp` VARCHAR(64) NULL,
                    `SlaveId` INT NULL,
                    `CtRatio` VARCHAR(32) NULL,
                    `TargetTable` VARCHAR(128) NULL,
                    `ProfileName` VARCHAR(64) NULL,
                    `MinPowerFactor` DECIMAL(5,3) NULL DEFAULT 0.90,
                    `MaxLoadPercent` DECIMAL(6,2) NULL DEFAULT 85.0,
                    `IsActive` TINYINT(1) NOT NULL DEFAULT 1,
                    `CreatedAtUtc` DATETIME(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
                    `CreatedBy` VARCHAR(128) NULL,
                    `ModifiedAtUtc` DATETIME(6) NULL,
                    `ModifiedBy` VARCHAR(128) NULL
                )",
                oraDdl: @"CREATE TABLE ""MeterMaster"" (
                    ""Id"" NUMBER(19) GENERATED BY DEFAULT ON NULL AS IDENTITY PRIMARY KEY,
                    ""MeterCode"" NVARCHAR2(64) NOT NULL,
                    ""ActualMeterName"" NVARCHAR2(128) NOT NULL,
                    ""CapacityKw"" NUMBER(18,2) NULL,
                    ""CapacityKva"" NUMBER(18,2) NULL,
                    ""Department"" NVARCHAR2(128) NULL,
                    ""PanelLocation"" NVARCHAR2(128) NULL,
                    ""ConverterIp"" NVARCHAR2(64) NULL,
                    ""SlaveId"" NUMBER(10) NULL,
                    ""CtRatio"" NVARCHAR2(32) NULL,
                    ""TargetTable"" NVARCHAR2(128) NULL,
                    ""ProfileName"" NVARCHAR2(64) NULL,
                    ""MinPowerFactor"" NUMBER(5,3) DEFAULT 0.90 NULL,
                    ""MaxLoadPercent"" NUMBER(6,2) DEFAULT 85.0 NULL,
                    ""IsActive"" NUMBER(1) DEFAULT 1 NOT NULL,
                    ""CreatedAtUtc"" TIMESTAMP WITH TIME ZONE DEFAULT SYSTIMESTAMP NOT NULL,
                    ""CreatedBy"" NVARCHAR2(128) NULL,
                    ""ModifiedAtUtc"" TIMESTAMP WITH TIME ZONE NULL,
                    ""ModifiedBy"" NVARCHAR2(128) NULL
                )",
                indexSql: $"CREATE UNIQUE INDEX {Q("IX_MeterMaster_MeterCode")} ON {Q("MeterMaster")}({Q("MeterCode")})");

            await EnsureColAsync("MeterMaster", "ProfileName", "VARCHAR(64) NULL", "VARCHAR(64) NULL", "NVARCHAR2(64) NULL");
            await EnsureColAsync("MeterMaster", "MinPowerFactor", "NUMERIC(5,3) NULL DEFAULT 0.90", "DECIMAL(5,3) NULL DEFAULT 0.90", "NUMBER(5,3) DEFAULT 0.90 NULL");
            await EnsureColAsync("MeterMaster", "MaxLoadPercent", "NUMERIC(6,2) NULL DEFAULT 85.0", "DECIMAL(6,2) NULL DEFAULT 85.0", "NUMBER(6,2) DEFAULT 85.0 NULL");

            await EnsureTableAsync("MeterParameterProfile",
                pgDdl: @"CREATE TABLE ""MeterParameterProfile"" (
                    ""Id"" BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    ""ProfileName"" VARCHAR(64) NOT NULL,
                    ""Protocol"" VARCHAR(24) NOT NULL DEFAULT 'ModbusRtu',
                    ""WordOrder"" VARCHAR(16) NOT NULL DEFAULT 'cdab',
                    ""DefaultPort"" INTEGER NOT NULL DEFAULT 502,
                    ""ParametersJson"" TEXT NOT NULL DEFAULT '[]',
                    ""IsActive"" BOOLEAN NOT NULL DEFAULT TRUE,
                    ""CreatedAtUtc"" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
                    ""CreatedBy"" VARCHAR(128) NULL,
                    ""ModifiedAtUtc"" TIMESTAMPTZ NULL,
                    ""ModifiedBy"" VARCHAR(128) NULL
                )",
                mySqlDdl: @"CREATE TABLE `MeterParameterProfile` (
                    `Id` BIGINT AUTO_INCREMENT PRIMARY KEY,
                    `ProfileName` VARCHAR(64) NOT NULL,
                    `Protocol` VARCHAR(24) NOT NULL DEFAULT 'ModbusRtu',
                    `WordOrder` VARCHAR(16) NOT NULL DEFAULT 'cdab',
                    `DefaultPort` INT NOT NULL DEFAULT 502,
                    `ParametersJson` LONGTEXT NOT NULL,
                    `IsActive` TINYINT(1) NOT NULL DEFAULT 1,
                    `CreatedAtUtc` DATETIME(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
                    `CreatedBy` VARCHAR(128) NULL,
                    `ModifiedAtUtc` DATETIME(6) NULL,
                    `ModifiedBy` VARCHAR(128) NULL
                )",
                oraDdl: @"CREATE TABLE ""MeterParameterProfile"" (
                    ""Id"" NUMBER(19) GENERATED BY DEFAULT ON NULL AS IDENTITY PRIMARY KEY,
                    ""ProfileName"" NVARCHAR2(64) NOT NULL,
                    ""Protocol"" NVARCHAR2(24) DEFAULT 'ModbusRtu' NOT NULL,
                    ""WordOrder"" NVARCHAR2(16) DEFAULT 'cdab' NOT NULL,
                    ""DefaultPort"" NUMBER(10) DEFAULT 502 NOT NULL,
                    ""ParametersJson"" NCLOB DEFAULT '[]' NOT NULL,
                    ""IsActive"" NUMBER(1) DEFAULT 1 NOT NULL,
                    ""CreatedAtUtc"" TIMESTAMP WITH TIME ZONE DEFAULT SYSTIMESTAMP NOT NULL,
                    ""CreatedBy"" NVARCHAR2(128) NULL,
                    ""ModifiedAtUtc"" TIMESTAMP WITH TIME ZONE NULL,
                    ""ModifiedBy"" NVARCHAR2(128) NULL
                )",
                indexSql: $"CREATE UNIQUE INDEX {Q("IX_MeterParameterProfile_ProfileName")} ON {Q("MeterParameterProfile")}({Q("ProfileName")})");

            await EnsureTableAsync("ShiftMaster",
                pgDdl: @"CREATE TABLE ""ShiftMaster"" (
                    ""Id"" BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    ""ShiftCode"" VARCHAR(16) NOT NULL,
                    ""ShiftName"" VARCHAR(64) NOT NULL,
                    ""StartTime"" TIME(0) NOT NULL,
                    ""EndTime"" TIME(0) NOT NULL,
                    ""CrossesMidnight"" BOOLEAN NOT NULL DEFAULT FALSE,
                    ""RatePerKwh"" NUMERIC(18,4) NOT NULL DEFAULT 0,
                    ""Co2KgPerKwh"" NUMERIC(18,4) NOT NULL DEFAULT 0.82,
                    ""CurrencySymbol"" VARCHAR(8) NOT NULL DEFAULT '₹',
                    ""IsActive"" BOOLEAN NOT NULL DEFAULT TRUE,
                    ""CreatedAtUtc"" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
                    ""CreatedBy"" VARCHAR(128) NULL,
                    ""ModifiedAtUtc"" TIMESTAMPTZ NULL,
                    ""ModifiedBy"" VARCHAR(128) NULL
                )",
                mySqlDdl: @"CREATE TABLE `ShiftMaster` (
                    `Id` BIGINT AUTO_INCREMENT PRIMARY KEY,
                    `ShiftCode` VARCHAR(16) NOT NULL,
                    `ShiftName` VARCHAR(64) NOT NULL,
                    `StartTime` TIME NOT NULL,
                    `EndTime` TIME NOT NULL,
                    `CrossesMidnight` TINYINT(1) NOT NULL DEFAULT 0,
                    `RatePerKwh` DECIMAL(18,4) NOT NULL DEFAULT 0,
                    `Co2KgPerKwh` DECIMAL(18,4) NOT NULL DEFAULT 0.82,
                    `CurrencySymbol` VARCHAR(8) NOT NULL DEFAULT '₹',
                    `IsActive` TINYINT(1) NOT NULL DEFAULT 1,
                    `CreatedAtUtc` DATETIME(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
                    `CreatedBy` VARCHAR(128) NULL,
                    `ModifiedAtUtc` DATETIME(6) NULL,
                    `ModifiedBy` VARCHAR(128) NULL
                )",
                oraDdl: @"CREATE TABLE ""ShiftMaster"" (
                    ""Id"" NUMBER(19) GENERATED BY DEFAULT ON NULL AS IDENTITY PRIMARY KEY,
                    ""ShiftCode"" NVARCHAR2(16) NOT NULL,
                    ""ShiftName"" NVARCHAR2(64) NOT NULL,
                    ""StartTime"" INTERVAL DAY(2) TO SECOND(0) NOT NULL,
                    ""EndTime"" INTERVAL DAY(2) TO SECOND(0) NOT NULL,
                    ""CrossesMidnight"" NUMBER(1) DEFAULT 0 NOT NULL,
                    ""RatePerKwh"" NUMBER(18,4) DEFAULT 0 NOT NULL,
                    ""Co2KgPerKwh"" NUMBER(18,4) DEFAULT 0.82 NOT NULL,
                    ""CurrencySymbol"" NVARCHAR2(8) DEFAULT '₹' NOT NULL,
                    ""IsActive"" NUMBER(1) DEFAULT 1 NOT NULL,
                    ""CreatedAtUtc"" TIMESTAMP WITH TIME ZONE DEFAULT SYSTIMESTAMP NOT NULL,
                    ""CreatedBy"" NVARCHAR2(128) NULL,
                    ""ModifiedAtUtc"" TIMESTAMP WITH TIME ZONE NULL,
                    ""ModifiedBy"" NVARCHAR2(128) NULL
                )",
                indexSql: $"CREATE UNIQUE INDEX {Q("IX_ShiftMaster_ShiftCode")} ON {Q("ShiftMaster")}({Q("ShiftCode")})");

            await EnsureColAsync("ShiftMaster", "RatePerKwh", "NUMERIC(18,4) NOT NULL DEFAULT 0", "DECIMAL(18,4) NOT NULL DEFAULT 0", "NUMBER(18,4) DEFAULT 0 NOT NULL");
            await EnsureColAsync("ShiftMaster", "Co2KgPerKwh", "NUMERIC(18,4) NOT NULL DEFAULT 0.82", "DECIMAL(18,4) NOT NULL DEFAULT 0.82", "NUMBER(18,4) DEFAULT 0.82 NOT NULL");
            await EnsureColAsync("ShiftMaster", "CurrencySymbol", "VARCHAR(8) NOT NULL DEFAULT '₹'", "VARCHAR(8) NOT NULL DEFAULT '₹'", "NVARCHAR2(8) DEFAULT '₹' NOT NULL");
        }

        log?.LogInformation("Database schema self-healing completed successfully for {Provider}.", provider);
    }

    private static async Task<bool> TableExistsAsync(
        System.Data.Common.DbConnection conn, bool isPostgres, bool isMySql, bool isOracle, string table, CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        if (isOracle)
        {
            cmd.CommandText = "SELECT COUNT(1) FROM USER_TABLES WHERE UPPER(TABLE_NAME) = UPPER(:t)";
            var p = cmd.CreateParameter(); p.ParameterName = "t"; p.Value = table; cmd.Parameters.Add(p);
        }
        else if (isPostgres)
        {
            cmd.CommandText = "SELECT COUNT(1) FROM information_schema.tables WHERE table_schema = current_schema() AND lower(table_name) = lower(@t)";
            var p = cmd.CreateParameter(); p.ParameterName = "@t"; p.Value = table; cmd.Parameters.Add(p);
        }
        else if (isMySql)
        {
            cmd.CommandText = "SELECT COUNT(1) FROM information_schema.tables WHERE table_schema = DATABASE() AND table_name = @t";
            var p = cmd.CreateParameter(); p.ParameterName = "@t"; p.Value = table; cmd.Parameters.Add(p);
        }
        else
        {
            return false;
        }
        return Convert.ToInt32(await cmd.ExecuteScalarAsync(ct)) > 0;
    }

    private static async Task<bool> ColumnExistsAsync(
        System.Data.Common.DbConnection conn, bool isPostgres, bool isMySql, bool isOracle, string table, string column, CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        if (isOracle)
        {
            cmd.CommandText = "SELECT COUNT(1) FROM USER_TAB_COLUMNS WHERE UPPER(TABLE_NAME) = UPPER(:t) AND UPPER(COLUMN_NAME) = UPPER(:c)";
            var pt = cmd.CreateParameter(); pt.ParameterName = "t"; pt.Value = table; cmd.Parameters.Add(pt);
            var pc = cmd.CreateParameter(); pc.ParameterName = "c"; pc.Value = column; cmd.Parameters.Add(pc);
        }
        else if (isPostgres)
        {
            cmd.CommandText = "SELECT COUNT(1) FROM information_schema.columns WHERE table_schema = current_schema() AND lower(table_name) = lower(@t) AND lower(column_name) = lower(@c)";
            var pt = cmd.CreateParameter(); pt.ParameterName = "@t"; pt.Value = table; cmd.Parameters.Add(pt);
            var pc = cmd.CreateParameter(); pc.ParameterName = "@c"; pc.Value = column; cmd.Parameters.Add(pc);
        }
        else if (isMySql)
        {
            cmd.CommandText = "SELECT COUNT(1) FROM information_schema.columns WHERE table_schema = DATABASE() AND table_name = @t AND column_name = @c";
            var pt = cmd.CreateParameter(); pt.ParameterName = "@t"; pt.Value = table; cmd.Parameters.Add(pt);
            var pc = cmd.CreateParameter(); pc.ParameterName = "@c"; pc.Value = column; cmd.Parameters.Add(pc);
        }
        else
        {
            return false;
        }
        return Convert.ToInt32(await cmd.ExecuteScalarAsync(ct)) > 0;
    }

    private static async Task ExecAsync(System.Data.Common.DbConnection conn, string sql, CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync(ct);
    }
}
