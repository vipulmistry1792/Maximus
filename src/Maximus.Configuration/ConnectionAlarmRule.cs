using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Maximus.Configuration
{
    public sealed class ConnectionAlarmRule
    {
        /// <summary>ServerId of the connection whose health is being monitored (source).</summary>
        public string SourceServerId { get; set; } = string.Empty;

        /// <summary>ServerId of the server that receives the alarm write (target).</summary>
        public string TargetServerId { get; set; } = string.Empty;

        /// <summary>
        /// TagName used to look up the tag in the target server's configured tag list.
        /// Must match a TagName in the OpcServer device tags for the target server.
        /// </summary>
        public string TargetTag { get; set; } = string.Empty;

        /// <summary>
        /// Optional direct node/item ID on the target server.
        /// When set, overrides the tag-config lookup and writes directly to this address.
        ///
        /// OPC DA target → the DA ItemID exposed by the server
        ///   e.g.  "CCS720.S7_CONNECTION_BAD"
        ///
        /// S7 target → the S7 DB address
        ///   e.g.  "DB50.DBX0.0"   (bit 0 of byte 0 in DB50)
        ///
        /// Use this field when the alarm tag is NOT part of the OPC polling tag list
        /// (i.e. you don't want the service to continuously read it, only write to it).
        /// </summary>
        public string? TargetNodeId { get; set; }

        /// <summary>Value written when the source connection is broken (Faulted or Offline).</summary>
        public string TargetValue { get; set; } = "1";

        /// <summary>Value written when the source connection is healthy (Online).</summary>
        public string HealthyValue { get; set; } = "0";
    }
}
