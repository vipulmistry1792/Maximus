-- ============================================================================
-- 09_seed_global_pharma_and_ccs_templates.sql
-- Seed Sites, Equipment Profiles and Dynamic Report Templates (CCS + Global Pharma)
-- Guarded & idempotent for SQL Server
-- ============================================================================

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;

-- 1. Site Configuration: Granules India Ltd. Gagillapur
IF NOT EXISTS (SELECT 1 FROM dbo.SiteConfiguration WHERE SiteCode = 'GAGILLAPUR')
BEGIN
    INSERT INTO dbo.SiteConfiguration (
        SiteCode, CompanyName, SiteName, FacilityCode, TimeZoneId, DateFormat, TimeFormat, FooterText, IsActive
    ) VALUES (
        'GAGILLAPUR',
        'Granules India Limited',
        'Granules India Ltd. Gagillapur',
        'FD-01',
        'Asia/Kolkata',
        'dd-MMM-yyyy',
        'HH:mm:ss',
        'A Unit of IDEX Corporation',
        1
    );
    PRINT 'Seeded SiteConfiguration: GAGILLAPUR';
END
GO

DECLARE @SiteId BIGINT = (SELECT TOP 1 Id FROM dbo.SiteConfiguration WHERE SiteCode = 'GAGILLAPUR');

-- 2. Equipment Profiles: CCS Series (100% Preserved)
IF NOT EXISTS (SELECT 1 FROM dbo.EquipmentProfile WHERE EquipmentCode = 'CCS720')
BEGIN
    INSERT INTO dbo.EquipmentProfile (
        EquipmentCode, Name, Category, Model, SerialNumber, AssetId, SiteConfigurationId,
        DefaultTemplateKey, ProcessLogTableName, BatchSummaryTableName, IsActive
    ) VALUES (
        'CCS720', 'CCS720 Roller Compactor', 'RollerCompactor', 'CCS720', 'CCS720-0101', 'GMB/MF/320',
        @SiteId, 'CCS-STANDARD', 'DataLog', 'Batch_Summary', 1
    );
    PRINT 'Seeded EquipmentProfile: CCS720';
END

IF NOT EXISTS (SELECT 1 FROM dbo.EquipmentProfile WHERE EquipmentCode = 'CCS1025')
BEGIN
    INSERT INTO dbo.EquipmentProfile (
        EquipmentCode, Name, Category, Model, SerialNumber, AssetId, SiteConfigurationId,
        DefaultTemplateKey, ProcessLogTableName, BatchSummaryTableName, IsActive
    ) VALUES (
        'CCS1025', 'CCS1025 Roller Compactor', 'RollerCompactor', 'CCS1025', 'CCS1025-0102', 'GMB/MF/1025',
        @SiteId, 'CCS-STANDARD', 'DataLog', 'Batch_Summary', 1
    );
    PRINT 'Seeded EquipmentProfile: CCS1025';
END

IF NOT EXISTS (SELECT 1 FROM dbo.EquipmentProfile WHERE EquipmentCode = 'CCS320')
BEGIN
    INSERT INTO dbo.EquipmentProfile (
        EquipmentCode, Name, Category, Model, SerialNumber, AssetId, SiteConfigurationId,
        DefaultTemplateKey, ProcessLogTableName, BatchSummaryTableName, IsActive
    ) VALUES (
        'CCS320', 'CCS320 Roller Compactor', 'RollerCompactor', 'CCS320', 'CCS320-0103', 'GMB/MF/320B',
        @SiteId, 'CCS-STANDARD', 'DataLog', 'Batch_Summary', 1
    );
    PRINT 'Seeded EquipmentProfile: CCS320';
END

-- 3. Equipment Profiles: Global Pharma Core OSD Suite
IF NOT EXISTS (SELECT 1 FROM dbo.EquipmentProfile WHERE EquipmentCode = 'TP-2000')
BEGIN
    INSERT INTO dbo.EquipmentProfile (
        EquipmentCode, Name, Category, Model, SerialNumber, AssetId, SiteConfigurationId,
        DefaultTemplateKey, ProcessLogTableName, BatchSummaryTableName, IsActive
    ) VALUES (
        'TP-2000', 'Cadmach 45-Station Tablet Press', 'TabletPress', 'CP-45', 'TP-2000-01', 'TAB/CP/2000',
        @SiteId, 'TP-STANDARD', 'DataLog_TabletPress', 'Batch_Summary', 1
    );
    PRINT 'Seeded EquipmentProfile: TP-2000 (Tablet Press)';
END

IF NOT EXISTS (SELECT 1 FROM dbo.EquipmentProfile WHERE EquipmentCode = 'FBD-01')
BEGIN
    INSERT INTO dbo.EquipmentProfile (
        EquipmentCode, Name, Category, Model, SerialNumber, AssetId, SiteConfigurationId,
        DefaultTemplateKey, ProcessLogTableName, BatchSummaryTableName, IsActive
    ) VALUES (
        'FBD-01', 'Glatt Fluid Bed Dryer / Granulator', 'FluidBedDryer', 'GPCG-30', 'FBD-101', 'DRY/FB/01',
        @SiteId, 'FBD-STANDARD', 'DataLog_FBD', 'Batch_Summary', 1
    );
    PRINT 'Seeded EquipmentProfile: FBD-01 (Fluid Bed Dryer)';
END

IF NOT EXISTS (SELECT 1 FROM dbo.EquipmentProfile WHERE EquipmentCode = 'BLND-01')
BEGIN
    INSERT INTO dbo.EquipmentProfile (
        EquipmentCode, Name, Category, Model, SerialNumber, AssetId, SiteConfigurationId,
        DefaultTemplateKey, ProcessLogTableName, BatchSummaryTableName, IsActive
    ) VALUES (
        'BLND-01', 'Servolift 1000L Bin Blender', 'BinBlender', 'BIN-1000', 'BLND-001', 'BLN/BIN/01',
        @SiteId, 'BLND-STANDARD', 'DataLog_Blender', 'Batch_Summary', 1
    );
    PRINT 'Seeded EquipmentProfile: BLND-01 (Bin Blender)';
END
GO

-- 4. Seed Dynamic Template: CCS-STANDARD (100% layout parity for CCS Series)
DECLARE @SiteId BIGINT = (SELECT TOP 1 Id FROM dbo.SiteConfiguration WHERE SiteCode = 'GAGILLAPUR');
DECLARE @CcsProfileId BIGINT = (SELECT TOP 1 Id FROM dbo.EquipmentProfile WHERE EquipmentCode = 'CCS720');

IF NOT EXISTS (SELECT 1 FROM dbo.ReportTemplate WHERE TemplateKey = 'CCS-STANDARD')
BEGIN
    INSERT INTO dbo.ReportTemplate (
        TemplateKey, Name, Description, RecipeType, EquipmentProfileId, SiteConfigurationId,
        Status, Revision, IsActive, IsDefault, PageSize, Orientation, RequireSignOff, ShowEmptySections,
        CreatedAtUtc, CreatedBy
    ) VALUES (
        'CCS-STANDARD', 'CCS Roller Compactor Standard Batch Report',
        'Official 21 CFR Part 11 batch report matching Fitzpatrick CCS WinCC layout',
        'Production', @CcsProfileId, @SiteId,
        'Approved', 1, 1, 1, 'A4', 'Portrait', 1, 1,
        SYSDATETIMEOFFSET(), 'seed-gen'
    );
    PRINT 'Seeded ReportTemplate: CCS-STANDARD';
END

DECLARE @TplCcsId BIGINT = (SELECT TOP 1 Id FROM dbo.ReportTemplate WHERE TemplateKey = 'CCS-STANDARD');

-- Sections for CCS-STANDARD
IF NOT EXISTS (SELECT 1 FROM dbo.ReportTemplateSection WHERE ReportTemplateId = @TplCcsId AND SectionKey = 'Cover')
BEGIN
    INSERT INTO dbo.ReportTemplateSection (ReportTemplateId, SectionKey, Title, SectionType, SortOrder, PageBreakBefore, ShowIfEmpty)
    VALUES (@TplCcsId, 'Cover', 'BATCH REPORT', 'CoverPage', 1, 0, 1);
END

IF NOT EXISTS (SELECT 1 FROM dbo.ReportTemplateSection WHERE ReportTemplateId = @TplCcsId AND SectionKey = 'RecipeParams')
BEGIN
    INSERT INTO dbo.ReportTemplateSection (ReportTemplateId, SectionKey, Title, SectionType, SortOrder, PageBreakBefore, ShowIfEmpty)
    VALUES (@TplCcsId, 'RecipeParams', 'RECIPE PARAMETERS', 'RecipeParameters', 2, 1, 1);
END

IF NOT EXISTS (SELECT 1 FROM dbo.ReportTemplateSection WHERE ReportTemplateId = @TplCcsId AND SectionKey = 'Alarms')
BEGIN
    INSERT INTO dbo.ReportTemplateSection (ReportTemplateId, SectionKey, Title, SectionType, SortOrder, PageBreakBefore, ShowIfEmpty)
    VALUES (@TplCcsId, 'Alarms', 'BATCH ALARMS', 'Alarms', 3, 1, 1);
END

IF NOT EXISTS (SELECT 1 FROM dbo.ReportTemplateSection WHERE ReportTemplateId = @TplCcsId AND SectionKey = 'DataLog')
BEGIN
    INSERT INTO dbo.ReportTemplateSection (ReportTemplateId, SectionKey, Title, SectionType, SortOrder, PageBreakBefore, ShowIfEmpty)
    VALUES (@TplCcsId, 'DataLog', 'BATCH DATALOG', 'ProcessDataLog', 4, 1, 1);
END

IF NOT EXISTS (SELECT 1 FROM dbo.ReportTemplateSection WHERE ReportTemplateId = @TplCcsId AND SectionKey = 'Audit')
BEGIN
    INSERT INTO dbo.ReportTemplateSection (ReportTemplateId, SectionKey, Title, SectionType, SortOrder, PageBreakBefore, ShowIfEmpty)
    VALUES (@TplCcsId, 'Audit', 'AUDIT LOGS', 'AuditTrail', 5, 1, 1);
END

IF NOT EXISTS (SELECT 1 FROM dbo.ReportTemplateSection WHERE ReportTemplateId = @TplCcsId AND SectionKey = 'Charts')
BEGIN
    INSERT INTO dbo.ReportTemplateSection (ReportTemplateId, SectionKey, Title, SectionType, SortOrder, PageBreakBefore, ShowIfEmpty)
    VALUES (@TplCcsId, 'Charts', 'PROCESS TREND CHARTS', 'TrendCharts', 6, 1, 1);
END

IF NOT EXISTS (SELECT 1 FROM dbo.ReportTemplateSection WHERE ReportTemplateId = @TplCcsId AND SectionKey = 'Signatures')
BEGIN
    INSERT INTO dbo.ReportTemplateSection (ReportTemplateId, SectionKey, Title, SectionType, SortOrder, PageBreakBefore, ShowIfEmpty)
    VALUES (@TplCcsId, 'Signatures', 'BATCH SIGN-OFF', 'Signatures', 7, 0, 1);
END

-- DataLog Fields for CCS-STANDARD
DECLARE @SecDataLogId BIGINT = (SELECT TOP 1 Id FROM dbo.ReportTemplateSection WHERE ReportTemplateId = @TplCcsId AND SectionKey = 'DataLog');

IF NOT EXISTS (SELECT 1 FROM dbo.ReportTemplateField WHERE ReportTemplateId = @TplCcsId AND SourceField = 'HFS_CURRENT')
BEGIN
    INSERT INTO dbo.ReportTemplateField (ReportTemplateId, ReportTemplateSectionId, TableSource, SourceField, Label, Section, SortOrder, DataType, FormatString, Units, Visible, [Column], Alignment, AggregationType, CreatedAtUtc, CreatedBy)
    VALUES
    (@TplCcsId, @SecDataLogId, 'ProcessDataLog', 'HFS_CURRENT', 'HFS AMP', 'ProcessDataLog', 1, 'Number', '0.00', 'A', 1, 1, 'Right', 'Average', SYSDATETIMEOFFSET(), 'seed-gen'),
    (@TplCcsId, @SecDataLogId, 'ProcessDataLog', 'HFS_SPEED', 'HFS RPM', 'ProcessDataLog', 2, 'Number', '0.0', 'RPM', 1, 2, 'Right', 'Average', SYSDATETIMEOFFSET(), 'seed-gen'),
    (@TplCcsId, @SecDataLogId, 'ProcessDataLog', 'VFS_CURRENT', 'VFS AMP', 'ProcessDataLog', 3, 'Number', '0.00', 'A', 1, 3, 'Right', 'Average', SYSDATETIMEOFFSET(), 'seed-gen'),
    (@TplCcsId, @SecDataLogId, 'ProcessDataLog', 'VFS_SPEED', 'VFS RPM', 'ProcessDataLog', 4, 'Number', '0.0', 'RPM', 1, 4, 'Right', 'Average', SYSDATETIMEOFFSET(), 'seed-gen'),
    (@TplCcsId, @SecDataLogId, 'ProcessDataLog', 'IFS_CURRENT', 'IFS AMP', 'ProcessDataLog', 5, 'Number', '0.00', 'A', 1, 5, 'Right', 'Average', SYSDATETIMEOFFSET(), 'seed-gen'),
    (@TplCcsId, @SecDataLogId, 'ProcessDataLog', 'IFS_SPEED', 'IFS RPM', 'ProcessDataLog', 6, 'Number', '0.0', 'RPM', 1, 6, 'Right', 'Average', SYSDATETIMEOFFSET(), 'seed-gen'),
    (@TplCcsId, @SecDataLogId, 'ProcessDataLog', 'SB_CURRENT', 'SB AMP', 'ProcessDataLog', 7, 'Number', '0.00', 'A', 1, 7, 'Right', 'Average', SYSDATETIMEOFFSET(), 'seed-gen'),
    (@TplCcsId, @SecDataLogId, 'ProcessDataLog', 'SB_SPEED', 'SB RPM', 'ProcessDataLog', 8, 'Number', '0.0', 'RPM', 1, 8, 'Right', 'Average', SYSDATETIMEOFFSET(), 'seed-gen'),
    (@TplCcsId, @SecDataLogId, 'ProcessDataLog', 'ROLLS_CURRENT', 'ROLLS AMP', 'ProcessDataLog', 9, 'Number', '0.00', 'A', 1, 9, 'Right', 'Average', SYSDATETIMEOFFSET(), 'seed-gen'),
    (@TplCcsId, @SecDataLogId, 'ProcessDataLog', 'ROLLS_SPEED', 'ROLLS RPM', 'ProcessDataLog', 10, 'Number', '0.0', 'RPM', 1, 10, 'Right', 'Average', SYSDATETIMEOFFSET(), 'seed-gen'),
    (@TplCcsId, @SecDataLogId, 'ProcessDataLog', 'MILL_CURENT', 'MILLS AMP', 'ProcessDataLog', 11, 'Number', '0.00', 'A', 1, 11, 'Right', 'Average', SYSDATETIMEOFFSET(), 'seed-gen'),
    (@TplCcsId, @SecDataLogId, 'ProcessDataLog', 'MILL_SPEED', 'MILLS RPM', 'ProcessDataLog', 12, 'Number', '0.0', 'RPM', 1, 12, 'Right', 'Average', SYSDATETIMEOFFSET(), 'seed-gen'),
    (@TplCcsId, @SecDataLogId, 'ProcessDataLog', 'ROLLS_FORCE', 'ROLL FORCE', 'ProcessDataLog', 13, 'Number', '0.00', 'kN/cm', 1, 13, 'Right', 'Average', SYSDATETIMEOFFSET(), 'seed-gen'),
    (@TplCcsId, @SecDataLogId, 'ProcessDataLog', 'ROLLS_GAP', 'ROLL GAP', 'ProcessDataLog', 14, 'Number', '0.00', 'mm', 1, 14, 'Right', 'Average', SYSDATETIMEOFFSET(), 'seed-gen');
    PRINT 'Seeded DataLog fields for CCS-STANDARD (including IFS and SB)';
END
ELSE IF NOT EXISTS (SELECT 1 FROM dbo.ReportTemplateField WHERE ReportTemplateId = @TplCcsId AND SourceField = 'SB_CURRENT')
BEGIN
    INSERT INTO dbo.ReportTemplateField (ReportTemplateId, ReportTemplateSectionId, TableSource, SourceField, Label, Section, SortOrder, DataType, FormatString, Units, Visible, [Column], Alignment, AggregationType, CreatedAtUtc, CreatedBy)
    VALUES
    (@TplCcsId, @SecDataLogId, 'ProcessDataLog', 'IFS_CURRENT', 'IFS AMP', 'ProcessDataLog', 5, 'Number', '0.00', 'A', 1, 5, 'Right', 'Average', SYSDATETIMEOFFSET(), 'seed-gen'),
    (@TplCcsId, @SecDataLogId, 'ProcessDataLog', 'IFS_SPEED', 'IFS RPM', 'ProcessDataLog', 6, 'Number', '0.0', 'RPM', 1, 6, 'Right', 'Average', SYSDATETIMEOFFSET(), 'seed-gen'),
    (@TplCcsId, @SecDataLogId, 'ProcessDataLog', 'SB_CURRENT', 'SB AMP', 'ProcessDataLog', 7, 'Number', '0.00', 'A', 1, 7, 'Right', 'Average', SYSDATETIMEOFFSET(), 'seed-gen'),
    (@TplCcsId, @SecDataLogId, 'ProcessDataLog', 'SB_SPEED', 'SB RPM', 'ProcessDataLog', 8, 'Number', '0.0', 'RPM', 1, 8, 'Right', 'Average', SYSDATETIMEOFFSET(), 'seed-gen');
    PRINT 'Appended IFS and SB DataLog fields for CCS-STANDARD';
END

-- Charts for CCS-STANDARD
DECLARE @SecChartsId BIGINT = (SELECT TOP 1 Id FROM dbo.ReportTemplateSection WHERE ReportTemplateId = @TplCcsId AND SectionKey = 'Charts');

IF NOT EXISTS (SELECT 1 FROM dbo.ReportTemplateChart WHERE ReportTemplateId = @TplCcsId AND Title = 'LOAD TRENDS')
BEGIN
    INSERT INTO dbo.ReportTemplateChart (ReportTemplateId, ReportTemplateSectionId, Title, Height, SortOrder, PrimaryAxisTitle, PageBreakBefore)
    VALUES (@TplCcsId, @SecChartsId, 'LOAD TRENDS', 650, 1, 'Current (Amps)', 1);

    DECLARE @C1 BIGINT = SCOPE_IDENTITY();
    INSERT INTO dbo.ReportTemplateChartSeries (ReportTemplateChartId, SourceTag, Title, SeriesType, ColorHex, LineWidth, SortOrder) VALUES
    (@C1, 'HFS_CURRENT', 'HFS Current', 'Line', '#1976D2', 2, 1),
    (@C1, 'VFS_CURRENT', 'VFS Current', 'Line', '#D32F2F', 2, 2),
    (@C1, 'IFS_CURRENT', 'IFS Current', 'Line', '#00BCD4', 2, 3),
    (@C1, 'SB_CURRENT', 'Sheet Breaker Current', 'Line', '#9C27B0', 2, 4),
    (@C1, 'ROLLS_CURRENT', 'Rolls Current', 'Line', '#388E3C', 2, 5),
    (@C1, 'MILL_CURENT', 'Mill Current', 'Line', '#F57C00', 2, 6);
END

IF NOT EXISTS (SELECT 1 FROM dbo.ReportTemplateChart WHERE ReportTemplateId = @TplCcsId AND Title = 'SPEED TRENDS')
BEGIN
    INSERT INTO dbo.ReportTemplateChart (ReportTemplateId, ReportTemplateSectionId, Title, Height, SortOrder, PrimaryAxisTitle, PageBreakBefore)
    VALUES (@TplCcsId, @SecChartsId, 'SPEED TRENDS', 650, 2, 'Speed (RPM)', 1);

    DECLARE @C2 BIGINT = SCOPE_IDENTITY();
    INSERT INTO dbo.ReportTemplateChartSeries (ReportTemplateChartId, SourceTag, Title, SeriesType, ColorHex, LineWidth, SortOrder) VALUES
    (@C2, 'HFS_SPEED', 'HFS Speed', 'Line', '#1976D2', 2, 1),
    (@C2, 'VFS_SPEED', 'VFS Speed', 'Line', '#D32F2F', 2, 2),
    (@C2, 'IFS_SPEED', 'IFS Speed', 'Line', '#00BCD4', 2, 3),
    (@C2, 'SB_SPEED', 'Sheet Breaker Speed', 'Line', '#9C27B0', 2, 4),
    (@C2, 'ROLLS_SPEED', 'Rolls Speed', 'Line', '#388E3C', 2, 5),
    (@C2, 'MILL_SPEED', 'Mill Speed', 'Line', '#F57C00', 2, 6);
END

IF NOT EXISTS (SELECT 1 FROM dbo.ReportTemplateChart WHERE ReportTemplateId = @TplCcsId AND Title = 'ROLL GAP & FORCE TRENDS')
BEGIN
    INSERT INTO dbo.ReportTemplateChart (ReportTemplateId, ReportTemplateSectionId, Title, Height, SortOrder, PrimaryAxisTitle, SecondaryAxisTitle, PageBreakBefore)
    VALUES (@TplCcsId, @SecChartsId, 'ROLL GAP & FORCE TRENDS', 650, 3, 'Roll Force (kN/cm)', 'Roll Gap (mm)', 1);

    DECLARE @C3 BIGINT = SCOPE_IDENTITY();
    INSERT INTO dbo.ReportTemplateChartSeries (ReportTemplateChartId, SourceTag, Title, SeriesType, ColorHex, LineWidth, UseSecondaryAxis, SortOrder) VALUES
    (@C3, 'ROLLS_FORCE', 'Roll Force (kN/cm)', 'Line', '#C2185B', 2, 0, 1),
    (@C3, 'ROLLS_GAP', 'Roll Gap (mm)', 'Line', '#7B1FA2', 2, 1, 2);
END

-- Signatures for CCS-STANDARD (3-Tier Standard Pharma Workflow)
IF NOT EXISTS (SELECT 1 FROM dbo.ReportSignatureWorkflow WHERE ReportTemplateId = @TplCcsId)
BEGIN
    INSERT INTO dbo.ReportSignatureWorkflow (ReportTemplateId, StepNumber, RoleName, Caption, DefaultMeaning, IsMandatory, TargetUserColumn, TargetDateColumn) VALUES
    (@TplCcsId, 1, 'Operator', 'Prepared & Executed By:', 'Batch Execution Complete', 1, 'StartUser', 'Batch_Start'),
    (@TplCcsId, 2, 'Supervisor', 'Reviewed & Verified By:', 'Review & Verification', 1, 'Checked_By', 'Checked_By_Date'),
    (@TplCcsId, 3, 'QAManager', 'Disposition Approved & Released By:', 'Approval for Release', 1, 'Approved_By', 'Approved_By_Date');
    PRINT 'Seeded 3-tier Signatures for CCS-STANDARD';
END
GO

-- 5. Seed Dynamic Template: TP-STANDARD (Tablet Press Standard Template)
DECLARE @SiteId2 BIGINT = (SELECT TOP 1 Id FROM dbo.SiteConfiguration WHERE SiteCode = 'GAGILLAPUR');
DECLARE @TpProfileId BIGINT = (SELECT TOP 1 Id FROM dbo.EquipmentProfile WHERE EquipmentCode = 'TP-2000');

IF NOT EXISTS (SELECT 1 FROM dbo.ReportTemplate WHERE TemplateKey = 'TP-STANDARD')
BEGIN
    INSERT INTO dbo.ReportTemplate (
        TemplateKey, Name, Description, RecipeType, EquipmentProfileId, SiteConfigurationId,
        Status, Revision, IsActive, IsDefault, PageSize, Orientation, RequireSignOff, ShowEmptySections,
        CreatedAtUtc, CreatedBy
    ) VALUES (
        'TP-STANDARD', 'Tablet Press Standard Batch Report',
        '21 CFR Part 11 batch report for tablet compression lines',
        'Production', @TpProfileId, @SiteId2,
        'Approved', 1, 1, 1, 'A4', 'Portrait', 1, 1,
        SYSDATETIMEOFFSET(), 'seed-gen'
    );

    DECLARE @TplTpId BIGINT = SCOPE_IDENTITY();

    INSERT INTO dbo.ReportTemplateSection (ReportTemplateId, SectionKey, Title, SectionType, SortOrder, PageBreakBefore) VALUES
    (@TplTpId, 'Cover', 'BATCH REPORT', 'CoverPage', 1, 0),
    (@TplTpId, 'Params', 'COMPRESSION PARAMETERS', 'RecipeParameters', 2, 1),
    (@TplTpId, 'Alarms', 'BATCH ALARMS', 'Alarms', 3, 1),
    (@TplTpId, 'DataLog', 'COMPRESSION PROCESS LOG', 'ProcessDataLog', 4, 1),
    (@TplTpId, 'Audit', 'AUDIT LOGS', 'AuditTrail', 5, 1),
    (@TplTpId, 'Charts', 'COMPRESSION TREND CHARTS', 'TrendCharts', 6, 1),
    (@TplTpId, 'Signatures', 'BATCH SIGN-OFF', 'Signatures', 7, 0);

    DECLARE @SecTpLogId BIGINT = (SELECT TOP 1 Id FROM dbo.ReportTemplateSection WHERE ReportTemplateId = @TplTpId AND SectionKey = 'DataLog');

    INSERT INTO dbo.ReportTemplateField (ReportTemplateId, ReportTemplateSectionId, TableSource, SourceField, Label, Section, SortOrder, DataType, FormatString, Units, Visible, [Column], Alignment, CreatedAtUtc, CreatedBy) VALUES
    (@TplTpId, @SecTpLogId, 'ProcessDataLog', 'PreCompressionForce', 'Pre-Comp (kN)', 'ProcessDataLog', 1, 'Number', '0.00', 'kN', 1, 1, 'Right', SYSDATETIMEOFFSET(), 'seed-gen'),
    (@TplTpId, @SecTpLogId, 'ProcessDataLog', 'MainCompressionForce', 'Main Comp (kN)', 'ProcessDataLog', 2, 'Number', '0.00', 'kN', 1, 2, 'Right', SYSDATETIMEOFFSET(), 'seed-gen'),
    (@TplTpId, @SecTpLogId, 'ProcessDataLog', 'EjectionForce', 'Eject Force (N)', 'ProcessDataLog', 3, 'Number', '0', 'N', 1, 3, 'Right', SYSDATETIMEOFFSET(), 'seed-gen'),
    (@TplTpId, @SecTpLogId, 'ProcessDataLog', 'TurretSpeed', 'Turret Speed', 'ProcessDataLog', 4, 'Number', '0.0', 'RPM', 1, 4, 'Right', SYSDATETIMEOFFSET(), 'seed-gen'),
    (@TplTpId, @SecTpLogId, 'ProcessDataLog', 'FeederSpeed', 'Feeder Speed', 'ProcessDataLog', 5, 'Number', '0.0', 'RPM', 1, 5, 'Right', SYSDATETIMEOFFSET(), 'seed-gen'),
    (@TplTpId, @SecTpLogId, 'ProcessDataLog', 'TabletWeight', 'Weight (mg)', 'ProcessDataLog', 6, 'Number', '0.0', 'mg', 1, 6, 'Right', SYSDATETIMEOFFSET(), 'seed-gen'),
    (@TplTpId, @SecTpLogId, 'ProcessDataLog', 'TabletHardness', 'Hardness (kP)', 'ProcessDataLog', 7, 'Number', '0.0', 'kP', 1, 7, 'Right', SYSDATETIMEOFFSET(), 'seed-gen'),
    (@TplTpId, @SecTpLogId, 'ProcessDataLog', 'TabletThickness', 'Thickness (mm)', 'ProcessDataLog', 8, 'Number', '0.00', 'mm', 1, 8, 'Right', SYSDATETIMEOFFSET(), 'seed-gen');

    DECLARE @SecTpChartsId BIGINT = (SELECT TOP 1 Id FROM dbo.ReportTemplateSection WHERE ReportTemplateId = @TplTpId AND SectionKey = 'Charts');
    INSERT INTO dbo.ReportTemplateChart (ReportTemplateId, ReportTemplateSectionId, Title, Height, SortOrder, PrimaryAxisTitle, SecondaryAxisTitle, PageBreakBefore)
    VALUES (@TplTpId, @SecTpChartsId, 'COMPRESSION FORCES & SPEED', 650, 1, 'Compression Force (kN)', 'Turret Speed (RPM)', 1);

    DECLARE @CTp1 BIGINT = SCOPE_IDENTITY();
    INSERT INTO dbo.ReportTemplateChartSeries (ReportTemplateChartId, SourceTag, Title, SeriesType, ColorHex, LineWidth, UseSecondaryAxis, SortOrder) VALUES
    (@CTp1, 'MainCompressionForce', 'Main Compression (kN)', 'Line', '#1976D2', 2, 0, 1),
    (@CTp1, 'PreCompressionForce', 'Pre-Compression (kN)', 'Line', '#388E3C', 2, 0, 2),
    (@CTp1, 'TurretSpeed', 'Turret Speed (RPM)', 'Line', '#F57C00', 2, 1, 3);

    INSERT INTO dbo.ReportSignatureWorkflow (ReportTemplateId, StepNumber, RoleName, Caption, DefaultMeaning, IsMandatory, TargetUserColumn, TargetDateColumn) VALUES
    (@TplTpId, 1, 'Operator', 'Prepared & Executed By:', 'Compression Operation Complete', 1, 'StartUser', 'Batch_Start'),
    (@TplTpId, 2, 'Supervisor', 'Reviewed & Verified By:', 'IPC & Process Verification', 1, 'Checked_By', 'Checked_By_Date'),
    (@TplTpId, 3, 'QAManager', 'Disposition Approved & Released By:', 'QA Batch Release', 1, 'Approved_By', 'Approved_By_Date');

    PRINT 'Seeded ReportTemplate: TP-STANDARD (Tablet Press)';
END
GO
