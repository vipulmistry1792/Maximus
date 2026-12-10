namespace Maximus.Core.Enums;

/// <summary>Which OPC/PLC/industrial stack a server connection uses.</summary>
public enum OpcProtocol
{
    Simulation = 0,
    Da = 1,
    Ua = 2,
    S7 = 3,
    ModbusTcp = 4,
    ModbusRtu = 5,
    EtherNetIp = 6,
    Mqtt = 7,
    Bacnet = 8
}

/// <summary>OPC data quality, mapped from DA (0xC0 good) and UA StatusCode.</summary>
public enum Quality { Bad = 0, Uncertain = 1, Good = 2 }

/// <summary>Connection/health state of a device or server.</summary>
public enum DeviceStatus { Unknown = 0, Connecting = 1, Online = 2, Degraded = 3, Offline = 4, Faulted = 5 }

/// <summary>How a tag is acquired.</summary>
public enum AcquisitionMode { Subscription = 0, Polling = 1 }

/// <summary>Logical data type of a tag value.</summary>
public enum TagDataType { Bool = 0, Int = 1, Long = 2, Float = 3, Double = 4, String = 5, DateTime = 6 }

/// <summary>Store-and-forward record lifecycle.</summary>
public enum ForwardState { Pending = 0, InFlight = 1, Forwarded = 2, DeadLettered = 3 }

/// <summary>Batch report kind (mirrors the WinCC CCS domain).</summary>
public enum BatchReportType { Production = 0, Cip = 1, Sip = 2, Drain = 3, Cleaning = 4, Custom = 5 }

/// <summary>GAMP 5 regulatory lifecycle state of a report template.</summary>
public enum TemplateStatus { Draft = 0, UnderReview = 1, Approved = 2, Retired = 3 }

/// <summary>Dynamic report section kinds.</summary>
public enum ReportSectionKind
{
    CoverPage = 0,
    HeaderIdentity = 1,
    RecipeParameters = 2,
    ProcessDataLog = 3,
    Alarms = 4,
    AuditTrail = 5,
    TrendCharts = 6,
    Signatures = 7,
    CustomText = 8
}

/// <summary>Chart series visualization kind.</summary>
public enum ChartPlotType { Line = 0, Spline = 1, StepLine = 2, Area = 3 }
