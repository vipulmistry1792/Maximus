using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Maximus.Core.Domain.Entities;

namespace Maximus.Infrastructure.Sql.Context;

/// <summary>
/// The single EF Core context mapping all 14 tables. Provider-agnostic: the concrete
/// provider (SQL Server / PostgreSQL / SQLite / MySQL) is chosen at composition time
/// by CcsDbContextFactory, so the same model runs on any supported database.
/// </summary>
public sealed class CcsDbContext : DbContext
{
    public CcsDbContext(DbContextOptions<CcsDbContext> options) : base(options) { }

    public DbSet<DeviceMaster> DeviceMaster => Set<DeviceMaster>();
    public DbSet<TagMaster> TagMaster => Set<TagMaster>();
    public DbSet<TagConfiguration> TagConfiguration => Set<TagConfiguration>();
    public DbSet<DeviceConfiguration> DeviceConfiguration => Set<DeviceConfiguration>();
    public DbSet<TagHistory> TagHistory => Set<TagHistory>();
    public DbSet<AlarmHistory> AlarmHistory => Set<AlarmHistory>();
    public DbSet<EventHistory> EventHistory => Set<EventHistory>();
    public DbSet<AuditHistory> AuditHistory => Set<AuditHistory>();
    public DbSet<BatchHistory> BatchHistory => Set<BatchHistory>();
    public DbSet<BatchSummary> BatchSummary => Set<BatchSummary>();
    public DbSet<CommunicationLog> CommunicationLog => Set<CommunicationLog>();
    public DbSet<ServiceLog> ServiceLog => Set<ServiceLog>();
    public DbSet<DeadLetterQueue> DeadLetterQueue => Set<DeadLetterQueue>();
    public DbSet<StoreForwardQueue> StoreForwardQueue => Set<StoreForwardQueue>();
    public DbSet<ReportTemplate> ReportTemplate => Set<ReportTemplate>();
    public DbSet<ReportTemplateField> ReportTemplateField => Set<ReportTemplateField>();
    public DbSet<ReportTemplateSection> ReportTemplateSection => Set<ReportTemplateSection>();
    public DbSet<ReportTemplateChart> ReportTemplateChart => Set<ReportTemplateChart>();
    public DbSet<ReportTemplateChartSeries> ReportTemplateChartSeries => Set<ReportTemplateChartSeries>();
    public DbSet<ReportSignatureWorkflow> ReportSignatureWorkflow => Set<ReportSignatureWorkflow>();
    public DbSet<SiteConfiguration> SiteConfiguration => Set<SiteConfiguration>();
    public DbSet<EquipmentProfile> EquipmentProfile => Set<EquipmentProfile>();

    // Configuration tables driven by the Maximus.ConfigUI MVC app.
    public DbSet<ServerConfiguration> ServerConfiguration => Set<ServerConfiguration>();
    public DbSet<AlarmConfiguration> AlarmConfiguration => Set<AlarmConfiguration>();
    public DbSet<TagWriteMapping> TagWriteMapping => Set<TagWriteMapping>();
    public DbSet<LoggingConfiguration> LoggingConfiguration => Set<LoggingConfiguration>();
    public DbSet<MappingPostAction> MappingPostAction => Set<MappingPostAction>();
    public DbSet<WriteFailureAction> WriteFailureAction => Set<WriteFailureAction>();

    // Energy Management System (used when ServiceOptions.EnableEnergyManagement = true)
    public DbSet<MeterMaster> MeterMaster => Set<MeterMaster>();
    public DbSet<ShiftMaster> ShiftMaster => Set<ShiftMaster>();
    public DbSet<MeterParameterProfile> MeterParameterProfile => Set<MeterParameterProfile>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        // Master / configuration keys
        b.Entity<DeviceMaster>(e => { e.HasIndex(x => x.DeviceKey).IsUnique(); e.Property(x => x.Name).HasMaxLength(128); });
        b.Entity<TagMaster>(e => { e.HasIndex(x => x.TagKey).IsUnique(); e.HasIndex(x => x.DeviceKey); });
        b.Entity<TagConfiguration>(e => e.HasIndex(x => x.TagKey).IsUnique());
        b.Entity<DeviceConfiguration>(e => e.HasIndex(x => x.DeviceKey).IsUnique());
        b.Entity<MeterMaster>(e =>
        {
            e.HasIndex(x => x.MeterCode).IsUnique();
            e.Property(x => x.MeterCode).HasMaxLength(64);
            e.Property(x => x.ActualMeterName).HasMaxLength(128);
            e.Property(x => x.Department).HasMaxLength(128);
            e.Property(x => x.PanelLocation).HasMaxLength(128);
            e.Property(x => x.ConverterIp).HasMaxLength(64);
            e.Property(x => x.CtRatio).HasMaxLength(32);
            e.Property(x => x.TargetTable).HasMaxLength(128);
            e.Property(x => x.ProfileName).HasMaxLength(64);
        });
        b.Entity<MeterParameterProfile>(e =>
        {
            e.HasIndex(x => x.ProfileName).IsUnique();
            e.Property(x => x.ProfileName).HasMaxLength(64);
            e.Property(x => x.Protocol).HasMaxLength(24);
            e.Property(x => x.WordOrder).HasMaxLength(16);
        });
        b.Entity<ShiftMaster>(e =>
        {
            e.HasIndex(x => x.ShiftCode).IsUnique();
            e.Property(x => x.ShiftCode).HasMaxLength(16);
            e.Property(x => x.ShiftName).HasMaxLength(64);
            e.Property(x => x.CurrencySymbol).HasMaxLength(8);
        });

        // High-rate history: composite index for time-range + tag queries and reporting.
        b.Entity<TagHistory>(e =>
        {
            e.HasIndex(x => new { x.Machine, x.TagName, x.SourceTimestampUtc });
            e.HasIndex(x => x.SourceTimestampUtc);
            e.Property(x => x.TagName).HasMaxLength(256);
        });

        b.Entity<AlarmHistory>(e => e.HasIndex(x => new { x.Machine, x.RaisedUtc }));
        b.Entity<EventHistory>(e => e.HasIndex(x => x.OccurredUtc));

        // Audit chain: unique signature hash, index on time.
        b.Entity<AuditHistory>(e =>
        {
            e.HasIndex(x => x.SignatureHash).IsUnique();
            e.HasIndex(x => x.TimestampUtc);
            e.Property(x => x.SignatureHash).HasMaxLength(64);
            e.Property(x => x.PreviousHash).HasMaxLength(64);
        });

        b.Entity<BatchHistory>(e =>
        {
            e.HasIndex(x => new { x.BatchId, x.RecipeType });
            e.HasIndex(x => new { x.LotNo, x.ChargeNo });
        });
        b.Entity<BatchSummary>(e => e.HasIndex(x => new { x.BatchId, x.Device }));
        b.Entity<CommunicationLog>(e => e.HasIndex(x => new { x.ServerId, x.OccurredUtc }));
        b.Entity<ServiceLog>(e => e.HasIndex(x => x.OccurredUtc));
        b.Entity<StoreForwardQueue>(e => e.HasIndex(x => new { x.State, x.NextAttemptUtc }));

        // Global Pharma Multi-Site & Equipment Archetypes
        b.Entity<SiteConfiguration>(e =>
        {
            e.HasIndex(x => x.SiteCode).IsUnique();
            e.Property(x => x.SiteCode).HasMaxLength(64);
            e.Property(x => x.CompanyName).HasMaxLength(256);
            e.Property(x => x.SiteName).HasMaxLength(256);
            e.Property(x => x.TimeZoneId).HasMaxLength(64);
            e.HasMany(x => x.EquipmentProfiles)
                .WithOne(x => x.SiteConfiguration)
                .HasForeignKey(x => x.SiteConfigurationId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<EquipmentProfile>(e =>
        {
            e.HasIndex(x => x.EquipmentCode).IsUnique();
            e.Property(x => x.EquipmentCode).HasMaxLength(64);
            e.Property(x => x.Name).HasMaxLength(128);
            e.Property(x => x.Category).HasMaxLength(64);
            e.Property(x => x.ProcessLogTableName).HasMaxLength(128);
            e.Property(x => x.BatchSummaryTableName).HasMaxLength(128);
            e.HasMany(x => x.ReportTemplates)
                .WithOne(x => x.EquipmentProfile)
                .HasForeignKey(x => x.EquipmentProfileId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // Dynamic Report Designer: unique template key + revision, sections, charts, fields & signatures.
        b.Entity<ReportTemplate>(e =>
        {
            e.HasIndex(x => new { x.TemplateKey, x.Revision }).IsUnique();
            e.HasIndex(x => new { x.RecipeType, x.IsActive, x.IsDefault });
            e.Property(x => x.TemplateKey).HasMaxLength(64);
            e.Property(x => x.Name).HasMaxLength(128);
            e.Property(x => x.Status).HasMaxLength(32);
            e.HasMany(x => x.Fields)
                .WithOne(x => x.ReportTemplate)
                .HasForeignKey(x => x.ReportTemplateId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Sections)
                .WithOne(x => x.ReportTemplate)
                .HasForeignKey(x => x.ReportTemplateId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Charts)
                .WithOne(x => x.ReportTemplate)
                .HasForeignKey(x => x.ReportTemplateId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.SignatureWorkflows)
                .WithOne(x => x.ReportTemplate)
                .HasForeignKey(x => x.ReportTemplateId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<ReportTemplateSection>(e =>
        {
            e.HasIndex(x => new { x.ReportTemplateId, x.SortOrder });
            e.Property(x => x.SectionKey).HasMaxLength(64);
            e.Property(x => x.Title).HasMaxLength(128);
            e.Property(x => x.SectionType).HasMaxLength(64);
            e.HasMany(x => x.Fields)
                .WithOne(x => x.ReportTemplateSection)
                .HasForeignKey(x => x.ReportTemplateSectionId)
                .OnDelete(DeleteBehavior.SetNull);
            e.HasMany(x => x.Charts)
                .WithOne(x => x.ReportTemplateSection)
                .HasForeignKey(x => x.ReportTemplateSectionId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<ReportTemplateField>(e =>
        {
            e.HasIndex(x => new { x.ReportTemplateId, x.Section, x.SortOrder });
            e.Property(x => x.TableSource).HasMaxLength(64);
            e.Property(x => x.SourceField).HasMaxLength(128);
            e.Property(x => x.Label).HasMaxLength(128);
            e.Property(x => x.Alignment).HasMaxLength(16);
            e.Property(x => x.AggregationType).HasMaxLength(32);
        });

        b.Entity<ReportTemplateChart>(e =>
        {
            e.HasIndex(x => new { x.ReportTemplateId, x.SortOrder });
            e.Property(x => x.Title).HasMaxLength(128);
            e.Property(x => x.PrimaryAxisTitle).HasMaxLength(64);
            e.Property(x => x.SecondaryAxisTitle).HasMaxLength(64);
            e.Property(x => x.DataSource).HasMaxLength(32);
            e.HasMany(x => x.Series)
                .WithOne(x => x.ReportTemplateChart)
                .HasForeignKey(x => x.ReportTemplateChartId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<ReportTemplateChartSeries>(e =>
        {
            e.Property(x => x.SourceTag).HasMaxLength(128);
            e.Property(x => x.Title).HasMaxLength(128);
            e.Property(x => x.SeriesType).HasMaxLength(32);
            e.Property(x => x.ColorHex).HasMaxLength(16);
        });

        b.Entity<ReportSignatureWorkflow>(e =>
        {
            e.HasIndex(x => new { x.ReportTemplateId, x.StepNumber }).IsUnique();
            e.Property(x => x.RoleName).HasMaxLength(64);
            e.Property(x => x.Caption).HasMaxLength(128);
            e.Property(x => x.DefaultMeaning).HasMaxLength(128);
            e.Property(x => x.TargetUserColumn).HasMaxLength(64);
            e.Property(x => x.TargetDateColumn).HasMaxLength(64);
        });

        // ---- Configuration tables (edited by Maximus.ConfigUI) ----
        b.Entity<ServerConfiguration>(e =>
        {
            e.HasIndex(x => x.ServerId).IsUnique();
            e.Property(x => x.ServerId).HasMaxLength(128);
            e.Property(x => x.Protocol).HasMaxLength(32);
        });
        b.Entity<AlarmConfiguration>(e =>
        {
            // A word tag carries MANY bit alarms, so TagKey alone cannot be unique.
            e.HasIndex(x => new { x.TagKey, x.BitNumber }).IsUnique();
            e.Property(x => x.AlarmType).HasMaxLength(16);
            e.Property(x => x.TagKey).HasMaxLength(256);
            e.Property(x => x.AlarmClass).HasMaxLength(64);
        });
        b.Entity<TagWriteMapping>(e =>
        {
            e.HasIndex(x => new { x.TagKey, x.TargetTable, x.TargetColumn }).IsUnique();
            e.HasIndex(x => new { x.TargetTable, x.RowGroup });
            e.Property(x => x.TagKey).HasMaxLength(256);
            e.Property(x => x.TargetTable).HasMaxLength(128);
            e.Property(x => x.TargetColumn).HasMaxLength(128);
            e.Property(x => x.Operation).HasMaxLength(16);
            e.Property(x => x.Trigger).HasMaxLength(16);
            e.Property(x => x.TriggerEdgeMode).HasMaxLength(24);
            e.Property(x => x.EnableTagKey).HasMaxLength(256);
            e.Property(x => x.ConditionLogic).HasMaxLength(8);
            e.Property(x => x.Aggregate).HasMaxLength(16);
        });
        b.Entity<LoggingConfiguration>(e => e.HasIndex(x => x.IsActive));
        b.Entity<MappingPostAction>(e =>
        {
            e.HasIndex(x => new { x.TargetTable, x.RowGroup, x.Order });
            e.Property(x => x.TargetTable).HasMaxLength(128);
            e.Property(x => x.TagKey).HasMaxLength(256);
        });

        // Failure handling for the mapped writes. NOT unique on (table, group): a site may
        // want one row that drives a fault bit and a second that only logs a database alert.
        b.Entity<WriteFailureAction>(e =>
        {
            e.HasIndex(x => new { x.TargetTable, x.RowGroup });
            e.Property(x => x.Name).HasMaxLength(128);
            e.Property(x => x.TargetTable).HasMaxLength(128);
            e.Property(x => x.RowGroup).HasMaxLength(128);
            e.Property(x => x.Machine).HasMaxLength(128);
            e.Property(x => x.FailureTagKey).HasMaxLength(256);
            e.Property(x => x.ReasonTagKey).HasMaxLength(256);
            e.Property(x => x.FailureValue).HasMaxLength(64);
            e.Property(x => x.ResetValue).HasMaxLength(64);
            e.Property(x => x.ValueType).HasMaxLength(16);
            e.Property(x => x.ReasonValueType).HasMaxLength(16);
            e.Property(x => x.AlarmClass).HasMaxLength(64);
            e.Property(x => x.MessageTemplate).HasMaxLength(512);
        });

        // Index-key column lengths. An index key column cannot be nvarchar(max) on SQL Server,
        // so every string column that participates in an index below is given an explicit length.
        // These match db/schema/01_schema_sqlserver.sql so EnsureCreated and the hand DDL agree.
        b.Entity<DeviceMaster>(e => e.Property(x => x.DeviceKey).HasMaxLength(128));
        b.Entity<TagMaster>(e => { e.Property(x => x.TagKey).HasMaxLength(256); e.Property(x => x.DeviceKey).HasMaxLength(128); });
        b.Entity<TagConfiguration>(e => e.Property(x => x.TagKey).HasMaxLength(256));
        b.Entity<DeviceConfiguration>(e => e.Property(x => x.DeviceKey).HasMaxLength(128));
        b.Entity<TagHistory>(e => e.Property(x => x.Machine).HasMaxLength(128));
        b.Entity<AlarmHistory>(e => e.Property(x => x.Machine).HasMaxLength(128));
        b.Entity<BatchHistory>(e => { e.Property(x => x.BatchId).HasMaxLength(128); e.Property(x => x.RecipeType).HasMaxLength(64); });
        b.Entity<BatchSummary>(e => { e.Property(x => x.BatchId).HasMaxLength(128); e.Property(x => x.Device).HasMaxLength(128); });
        b.Entity<CommunicationLog>(e => e.Property(x => x.ServerId).HasMaxLength(128));
        b.Entity<ReportTemplate>(e => e.Property(x => x.RecipeType).HasMaxLength(64));
        b.Entity<ReportTemplateField>(e => e.Property(x => x.Section).HasMaxLength(64));
        b.Entity<MappingPostAction>(e => e.Property(x => x.RowGroup).HasMaxLength(128));

        // Store enums as strings for cross-provider portability & readability.
        foreach (var et in b.Model.GetEntityTypes())
            foreach (var p in et.GetProperties().Where(p => p.ClrType.IsEnum
                        || (Nullable.GetUnderlyingType(p.ClrType)?.IsEnum ?? false)))
            {
                var enumType = Nullable.GetUnderlyingType(p.ClrType) ?? p.ClrType;
                var converterType = typeof(EnumToStringConverter<>).MakeGenericType(enumType);
                p.SetValueConverter((ValueConverter)Activator.CreateInstance(converterType)!);
                p.SetMaxLength(32);
            }

        base.OnModelCreating(b);
    }
}
