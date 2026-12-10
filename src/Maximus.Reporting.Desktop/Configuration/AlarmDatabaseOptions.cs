using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Maximus.Reporting.Desktop.Configuration
{
    public sealed class AlarmDatabaseOptions
    {
        public bool Enabled { get; set; }

        public string Provider { get; set; } = "SqlServer";

        public string ConnectionString { get; set; } = "";

        public string DatabasePattern { get; set; } = "";

        public string AlarmTable { get; set; } = "MsArcLong";

        public string AlarmQuery { get; set; } = "";

        public string ReasonForChangeQuery { get; set; } = "";

        public int CommandTimeoutSeconds { get; set; } = 60;
        public int UtcOffsetMinutes { get; set; } = -330;
    }
}
