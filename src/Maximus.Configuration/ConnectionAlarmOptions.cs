using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Maximus.Configuration
{
    public sealed class ConnectionAlarmOptions
    {
        public bool Enabled { get; set; } = true;

        /// <summary>Milliseconds between evaluation cycles. Minimum enforced: 250 ms.</summary>
        public int EvaluationIntervalMs { get; set; } = 1000;

        public List<ConnectionAlarmRule> Rules { get; set; } = new();
    }



}
