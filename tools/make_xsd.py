# -*- coding: utf-8 -*-
"""Emits BatchReportDataSet.xsd — the ADO.NET typed-DataSet schema that SAP Crystal
Reports binds to as an 'ADO.NET (XML)' datasource. Mirrors Data/BatchReportDataSet.cs
exactly; regenerate whenever that file's schema changes."""
import io

NS = "http://velox.local/ccs/batchreport.xsd"

T = {"s": "xs:string", "i": "xs:int", "d": "xs:double", "b": "xs:boolean", "t": "xs:dateTime"}

common = [("Sr","i"),("BatchId","s"),("IsPlaceholder","b")]

tables = [
 ("BatchHeader", [
    ("BatchId","s"),
    ("RecipeType","s"),("ReportType","s"),("RecipeName","s"),("ProductName","s"),
    ("BatchNo","i"),("LotNo","d"),("ChargeNo","d"),
    ("StartTime","t"),("EndTime","t"),("StartTimeText","s"),("EndTimeText","s"),("Duration","s"),
    ("ExecStatus","s"),("AlarmStatus","s"),("ReportStatus","s"),
    ("StartUser","s"),("StartUserCaption","s"),
    ("PrintedBy","s"),("PrintDate","t"),("PrintDateText","s"),
    ("CheckedBy","s"),("CheckedDate","t"),("CheckedDateText","s"),
    ("ApprovedBy","s"),("ApprovedDate","t"),("ApprovedDateText","s"),
    ("CompanyName","s"),("EquipmentName","s"),("MachineModel","s"),("ModelCaption","s"),
    ("SerialNumber","s"),("SystemName","s"),("SiteName","s"),("ReportTitle","s"),
    ("TemperatureUnits","s"),("PressureUnits","s"),("FlowUnits","s"),("DurationUnits","s"),
    ("ProcessDataCount","i"),("SetpointCount","i"),("ParameterCount","i"),("PhaseCount","i"),
    ("AlarmCount","i"),("AuditCount","i"),("TrendSeriesCount","i"),("TrendPointCount","i"),
    ("AlarmSource","s"),("AlarmWindowText","s"),("AlarmOffsetMinutes","i"),
    ("AuditSource","s"),("AuditWindowText","s"),("AuditOffsetMinutes","i"),
    ("HasExternalRow","b"),("GeneratedBy","s"),("GeneratedOn","t"),
 ], False),
 ("ProcessData", [
    ("Mode","s"),("DevicePath","s"),("StartTime","t"),("StartTimeText","s"),
    ("Minimum","d"),("Maximum","d"),("Average","d"),
    ("MinimumText","s"),("MaximumText","s"),("AverageText","s"),("Units","s"),
 ], True),
 ("Setpoints", [("Phase","s"),("Label","s"),("Value","s"),("Group","s")], True),
 ("Parameters", [
    ("Phase","s"),("Name","s"),("Units","s"),("SetPoint","d"),
    ("LowLow","d"),("Low","d"),("High","d"),("HighHigh","d"),
    ("Minimum","d"),("Maximum","d"),("Average","d"),("OutOfLimits","b"),
 ], True),
 ("Phases", [
    ("Name","s"),("StartTime","t"),("EndTime","t"),("StartTimeText","s"),("EndTimeText","s"),
    ("ElapsedTime","s"),("ProcessTime","s"),("Duration","s"),
 ], True),
 ("Alarms", [
    ("Date","s"),("Time","s"),("Type","s"),("Status","s"),("MessageText","s"),
    ("Source","s"),("Priority","s"),("User","s"),("TimeStamp","t"),
 ], True),
 ("AuditLogs", [
    ("Date","s"),("Time","s"),("Event","s"),("Action","s"),
    ("OldValue","s"),("NewValue","s"),("User","s"),("TimeStamp","t"),
 ], True),
 ("TrendSeries", [
    ("Tag","s"),("Description","s"),("Title","s"),("Units","s"),("UnitsCaption","s"),
    ("Minimum","d"),("Maximum","d"),("Average","d"),("Peak","d"),
    ("AxisMinimum","d"),("AxisMaximum","d"),("PointCount","i"),
 ], True),
 ("TrendPoints", [
    ("Tag","s"),("TimeText","s"),("TimeStamp","t"),("Value","d"),("Units","s"),
 ], True),
]

o = io.StringIO()
w = o.write
w('<?xml version="1.0" encoding="utf-8"?>\n')
w('<!--\n')
w('  BatchReportDataSet.xsd\n')
w('  =============================================================================\n')
w('  Schema of the single DataSet that carries EVERY value printed on an CCS batch\n')
w('  report. Generated to match src/Maximus.Reporting.Desktop/Data/BatchReportDataSet.cs.\n')
w('\n')
w('  SAP Crystal Reports binds to this file directly:\n')
w('      Database Expert > Create New Connection > ADO.NET (XML)\n')
w('      File Path: Datasets\\BatchReportDataSet.xsd\n')
w('  At run time the .rpt is fed the live DataSet instance with\n')
w('      report.SetDataSource(model.DataSet);\n')
w('  so the design-time schema and the run-time data are the same shape.\n')
w('\n')
w('  Every table carries Sr / BatchId / IsPlaceholder. When a section has no rows a\n')
w('  single row with IsPlaceholder = true is injected so the section still prints its\n')
w('  title and column headers, exactly as the legacy WinCC reports do. Suppress the\n')
w('  detail band on {IsPlaceholder} and print the "No data available" line instead.\n')
w('\n')
w('  Regenerate with tools/make_xsd.py after any schema change.\n')
w('-->\n')
w('<xs:schema id="BatchReportDataSet"\n')
w('           targetNamespace="%s"\n' % NS)
w('           xmlns="%s"\n' % NS)
w('           xmlns:mstns="%s"\n' % NS)
w('           xmlns:xs="http://www.w3.org/2001/XMLSchema"\n')
w('           xmlns:msdata="urn:schemas-microsoft-com:xml-msdata"\n')
w('           attributeFormDefault="qualified"\n')
w('           elementFormDefault="qualified">\n')
w('  <xs:element name="BatchReportDataSet" msdata:IsDataSet="true" msdata:UseCurrentLocale="true">\n')
w('    <xs:complexType>\n')
w('      <xs:choice minOccurs="0" maxOccurs="unbounded">\n')

for name, cols, has_common in tables:
    allcols = (common + cols) if has_common else cols
    w('        <xs:element name="%s">\n' % name)
    w('          <xs:complexType>\n')
    w('            <xs:sequence>\n')
    for cn, ct in allcols:
        extra = ''
        if cn == "IsPlaceholder":
            extra = ' default="false"'
            w('              <xs:element name="%s" type="%s"%s />\n' % (cn, T[ct], extra))
        elif cn == "OutOfLimits":
            w('              <xs:element name="%s" type="%s" default="false" />\n' % (cn, T[ct]))
        else:
            w('              <xs:element name="%s" type="%s" minOccurs="0" />\n' % (cn, T[ct]))
    w('            </xs:sequence>\n')
    w('          </xs:complexType>\n')
    w('        </xs:element>\n')

w('      </xs:choice>\n')
w('    </xs:complexType>\n')

# header -> detail relations, matching BuildRelations() in BatchReportDataSet.cs
w('    <!-- Header -> detail relations on BatchId. Constraints are OFF so placeholder\n')
w('         rows with a blank BatchId remain legal; Crystal uses them only to pre-link\n')
w('         the tables in the Database Expert. -->\n')
for name, _, has_common in tables:
    if not has_common:
        continue
    w('    <xs:annotation>\n')
    w('      <xs:appinfo>\n')
    w('        <msdata:Relationship name="FK_BatchHeader_%s"\n' % name)
    w('                             msdata:parent="BatchHeader"\n')
    w('                             msdata:child="%s"\n' % name)
    w('                             msdata:parentkey="BatchId"\n')
    w('                             msdata:childkey="BatchId"\n')
    w('                             msdata:isNested="false" />\n')
    w('      </xs:appinfo>\n')
    w('    </xs:annotation>\n')
w('  </xs:element>\n')
w('</xs:schema>\n')

open(os.path.join(os.path.dirname(__file__),"..","src","Maximus.Reporting.Desktop","Reports","Datasets","BatchReportDataSet.xsd"),"w",encoding="utf-8").write(o.getvalue())
print("wrote", len(o.getvalue()), "bytes")
