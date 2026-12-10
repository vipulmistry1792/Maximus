using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
namespace Maximus.Reporting.BlenderWinCC.Configuration
{
    /// <summary>
    /// Query + connection settings for the primary CCS SQL Server database (Batch_Summary,
    /// EquipmentSettings, DataLog, Parameters, AlarmHistory, TagHistory).
    ///
    /// <para>Defaults are the same SQL that ships in Maximus.Reporting.Desktop's
    /// appsettings.json, hardcoded so the WinCC-embedded control does not need any
    /// external config file. The WinCC operator sets <see cref="ConnectionString"/> on
    /// the control's property page; every query stays as delivered unless a site edits
    /// this file and rebuilds.</para>
    /// </summary>
    public sealed class BatchDataOptions
    {
        public string Provider { get; set; } = "SqlServer";

        /// <summary>CCS data-service database connection string. Set from WinCC.</summary>
        public string ConnectionString { get; set; } = string.Empty;

        public int CommandTimeoutSeconds { get; set; } = 60;

        public int AlarmOffsetMinutes { get; set; } = -330;

        public int TrendOffsetMinutes { get; set; } = -330;

        /// <summary>Row count cap for the recipe-parameter join.</summary>
        public int MaxRecipeParameterId { get; set; } = 100;

        public int MaxTrendRows { get; set; } = 5000;

        public int MaxTrendSeries { get; set; } = 12;

        public string Machine { get; set; } = "CCS720";

        /// <summary>Optional whitelist / print order for the trend chart pages.</summary>
        public List<string> TrendTagOrder { get; set; } = new List<string>();

        // -----------------------------------------------------------------------
        // SQL — verbatim from Maximus.Reporting.Desktop appsettings.json.
        // -----------------------------------------------------------------------

        public string BatchListQuery { get; set; } =
            "SELECT Id,Batch_Number,Batch_ID,Recipe_Name,Product_Name," +
            "B_Start_Sec_Name AS StartUser,B_End_Sec_Name AS EndUser," +
            "TRY_CONVERT(datetime,Batch_Start,120) AS Batch_Start," +
            "TRY_CONVERT(datetime,Batch_End,120) AS Batch_End," +
            "Checked_By,Checked_By_Date,Approved_By,Approved_By_Date,LotNo,Machine " +
            "FROM dbo.Batch_Summary " +
            "WHERE (@search IS NULL OR Batch_Number LIKE @search OR Batch_ID LIKE @search OR Recipe_Name LIKE @search OR Product_Name LIKE @search) " +
            "ORDER BY Id DESC";

        public string BatchHeaderQuery { get; set; } =
            "SELECT * FROM dbo.Batch_Summary WHERE Batch_ID=@batchId AND (@lotNo IS NULL OR LotNo=@lotNo)";

        public string DataLogQuery { get; set; } =
            "SELECT Date_DT,Time_TM,SampleTimeUtc,Machine,Batch_ID,LotNo," +
            "Batch_Name AS BatchName,SetBlenderSpeed,ActualRpm,BlendingTime," +
            "ActualTimeMin,ProcessStatus,StageName,EventDescription " +
            "FROM dbo.DataLog_Blender " +
            "WHERE Batch_ID=@batchId AND (@lotNo IS NULL OR LotNo=@lotNo) " +
            "ORDER BY SampleTimeUtc";

        public string RecipeParametersQuery { get; set; } =
            "SELECT p.ParameterName AS Name,p.Unit AS Units," +
            "MAX(CASE WHEN e.ValueType='Start_Value.' THEN e.Value END) AS StartValue," +
            "MAX(CASE WHEN e.ValueType='End_Value.' THEN e.Value END) AS EndValue " +
            "FROM Parameters p " +
            "LEFT JOIN EquipmentSettings e " +
            "  ON e.ParameterID=p.ParameterId AND e.BatchId=@batchId AND e.LotNo=@lotNo " +
            "WHERE p.Machine=@machine AND p.ParameterId<=@MaxRecipeParameterId " +
            "GROUP BY p.ParameterId,p.ParameterName,p.Unit " +
            "ORDER BY p.ParameterId";

        public string AlarmsQuery { get; set; } =
            "SELECT CONVERT(varchar(10), DATEADD(MINUTE, -@OffsetMinutes, CAST(a.RaisedUtc AS datetime2)), 103) AS [Date]," +
            " CONVERT(varchar(8),  DATEADD(MINUTE, -@OffsetMinutes, CAST(a.RaisedUtc AS datetime2)), 108) AS [Time]," +
            " ISNULL(NULLIF(LTRIM(RTRIM(a.AlarmClass)), ''), 'Alarm') AS [Type]," +
            " CASE WHEN a.ClearedUtc IS NULL THEN '+' ELSE '-' END AS [Status]," +
            " a.Message AS [Message text], a.TagName AS [Source]," +
            " CAST(a.Priority AS varchar(10)) AS [Priority], a.AckedBy AS [User] " +
            "FROM [dbo].[AlarmHistory] a " +
            "WHERE CAST(a.RaisedUtc AS datetime2) >= DATEADD(MINUTE, @OffsetMinutes, @BatchStart) " +
            "AND CAST(a.RaisedUtc AS datetime2) <= DATEADD(MINUTE, @OffsetMinutes, @BatchStop) " +
            "ORDER BY a.RaisedUtc DESC";

        public string TrendsQuery { get; set; } =
            "SELECT t.TagName AS [Tag]," +
            " CONVERT(varchar(19), DATEADD(MINUTE, -@OffsetMinutes, CAST(t.SourceTimestampUtc AS datetime2)), 120) AS [Time]," +
            " t.Value AS [Value], m.Units AS [Units], m.Name AS [Description] " +
            "FROM [dbo].[TagHistory] t " +
            "LEFT JOIN [dbo].[TagMaster] m ON m.TagKey = t.TagName " +
            "WHERE t.Value IS NOT NULL " +
            "AND CAST(t.SourceTimestampUtc AS datetime2) >= DATEADD(MINUTE, @OffsetMinutes, @BatchStart) " +
            "AND CAST(t.SourceTimestampUtc AS datetime2) <= DATEADD(MINUTE, @OffsetMinutes, @BatchStop) " +
            "ORDER BY t.SourceTimestampUtc, t.TagName";

        public string BlenderStagesQuery { get; set; } =
            "SELECT StageNumber,StageName,SetSpeed,ActualSpeed,SetTime,ActualTime,SetTimeMin,ActualTimeMin " +
            "FROM dbo.Blender_Stages " +
            "WHERE Batch_ID=@batchId AND (@lotNo IS NULL OR LotNo=@lotNo) " +
            "ORDER BY SortOrder,Id";

        public bool HasAlarms => !string.IsNullOrWhiteSpace(AlarmsQuery);
        public bool HasTrends => !string.IsNullOrWhiteSpace(TrendsQuery);
    }
}
