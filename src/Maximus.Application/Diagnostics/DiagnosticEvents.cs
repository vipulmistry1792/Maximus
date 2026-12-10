using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Maximus.Application.Diagnostics
{
    /// <summary>
    /// Canonical event names used across the recipe / PLC diagnostic pipeline.
    ///
    /// These are used as the FIRST token of the log message so operators can grep a single
    /// log file with e.g. <c>grep RECIPE_TRIGGER_RECEIVED info-*.log</c> and get every
    /// occurrence irrespective of the machine, batch, or correlation id. Do NOT rename
    /// without updating the operator run-book.
    /// </summary>
    public static class DiagnosticEvents
    {
        // ---- S7 provider ----
        public const string S7ReadStart = "S7_READ_START";
        public const string S7ReadFailure = "S7_READ_FAILURE";
        public const string S7ValueReceived = "S7_VALUE_RECEIVED";
        public const string S7Connected = "S7_CONNECTED";
        public const string S7Disconnected = "S7_DISCONNECTED";

        // ---- Recipe pipeline ----
        public const string RecipeTriggerReceived = "RECIPE_TRIGGER_RECEIVED";
        public const string RecipeCacheStatus = "RECIPE_CACHE_STATUS";
        public const string RecipeTriggerMisconfig = "RECIPE_TRIGGER_TAG_MISCONFIGURED";
        public const string RecipeMachineUnmapped = "RECIPE_MACHINE_UNMAPPED";

        public const string PlcValueFound = "PLC_VALUE_FOUND";
        public const string PlcValueMissing = "PLC_VALUE_MISSING";
        public const string ParameterNotFound = "PARAMETER_NOT_FOUND";

        // ---- EquipmentSettings write ----
        public const string EquipmentSettingsStart = "EQUIPMENT_SETTINGS_WRITE_START";
        public const string EquipmentSettingsSuccess = "EQUIPMENT_SETTINGS_WRITE_SUCCESS";
        public const string EquipmentSettingsFailure = "EQUIPMENT_SETTINGS_WRITE_FAILURE";

        // ---- SQL ----
        public const string SqlOperation = "SQL_OPERATION";
        public const string SqlSlowQuery = "SQL_SLOW_QUERY";

        /// <summary>
        /// Logger category for the dedicated SQL log file. Both the SqlLogger helper and
        /// the SerilogConfigurator per-file filter reference this constant so they cannot
        /// drift out of sync.
        /// </summary>
        public const string SqlCategory = "Maximus.SQL";

        /// <summary>Structured property carried on every recipe-scoped log event.</summary>
        public const string CorrelationIdProperty = "RecipeCorrelationId";
    }
}
