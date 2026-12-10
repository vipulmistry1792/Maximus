using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Maximus.Configuration
{
    /// <summary>
    /// Per-machine recipe snapshot configuration.
    /// Loaded from the "Ccs:RecipeMachines" section. One entry per machine key.
    /// The common RecipeService reads these to determine which tags carry the
    /// SV/EV trigger, the batch-name, and the lot-no for every configured machine
    /// independently — so CCS320 (S7, EX_SV_Service), CCS720 (DA, EX_SV_Service)
    /// and CCS1025 (S7, EX_SV_Service) each get the correct leaf-tag matching
    /// without hard-coding machine names anywhere in the service code.
    /// </summary>
    //public sealed class MachineRecipeOptions
    //{
    //    /// <summary>
    //    /// Leaf name of the start-value trigger tag (rising 0→1 fires the SV dump).
    //    /// Example: "EX_SV_Service" (CCS720 DA), "EX_SV_Service" (CCS320 / CCS1025 S7).
    //    /// </summary>
    //    public string StartBit { get; set; } = "EX_SV_Service";

    //    /// <summary>
    //    /// Leaf name of the end-value trigger tag (rising 0→1 fires the EV dump).
    //    /// Example: "EX_EV_Service".
    //    /// </summary>
    //    public string EndBit { get; set; } = "EX_EV_Service";

    //    /// <summary>
    //    /// Leaf name of the tag carrying the current batch name / batch ID.
    //    /// Example: "PLC_BATCH_NAME".
    //    /// </summary>
    //    public string BatchIdTag { get; set; } = "PLC_BATCH_NAME";

    //    /// <summary>
    //    /// Leaf name of the tag carrying the lot number.
    //    /// Example: "Lot_No".
    //    /// </summary>
    //    public string LotNoTag { get; set; } = "Lot_No";

    //    /// <summary>
    //    /// Prefix used by Start-Value recipe tags, e.g. "Start_Value."
    //    /// The sink caches any incoming tag whose leaf begins with this prefix.
    //    /// </summary>
    //    public string StartType { get; set; } = "Start_Value.";

    //    /// <summary>
    //    /// Prefix used by End-Value recipe tags, e.g. "End_Value."
    //    /// </summary>
    //    public string EndType { get; set; } = "End_Value.";
    //}

    ///// <summary>
    ///// Root wrapper bound from appsettings.json "Ccs:RecipeMachines".
    ///// Keys are machine names exactly as they appear in TagReading.Machine
    ///// (e.g. "CCS320", "CCS720", "CCS1025").
    ///// </summary>
    //public sealed class MultiMachineRecipeOptions
    //{
    //    public const string SectionName = "Ccs:RecipeMachines";

    //    /// <summary>Machine key → per-machine recipe config.</summary>
    //    public Dictionary<string, MachineRecipeOptions> Machines { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    //    /// <summary>
    //    /// Returns the options for the given machine, or a default instance if
    //    /// the machine was not explicitly configured. The default covers a machine
    //    /// that happens to use exactly the same tag leaf names as CCS320 / CCS1025.
    //    /// </summary>
    //    public MachineRecipeOptions For(string machine) =>
    //        Machines.TryGetValue(machine, out var m) ? m : new MachineRecipeOptions();
    //}
    /// <summary>
    /// Per-machine recipe snapshot configuration.
    /// Loaded from the "Ccs:RecipeMachines" section. One entry per canonical machine key
    /// (e.g. "CCS320", "CCS720", "CCS1025").
    ///
    /// <para><b>DeviceIds mapping (added 2026-08-14).</b> The OPC layer produces
    /// <c>TagReading.Machine</c> equal to the OPC <b>DeviceId</b> (e.g. "CCS720_S7",
    /// "CCS720_DA") — not the logical machine name used by the <c>Parameters</c> and
    /// <c>EquipmentSettings</c> tables ("CCS720"). Populate <see cref="DeviceIds"/> to map
    /// them explicitly. If empty, <c>CommonRecipeService</c> falls back to stripping
    /// the trailing <c>_S7</c>, <c>_DA</c>, <c>_UA</c> suffix.</para>
    /// </summary>
    public sealed class MachineRecipeOptions
    {
        /// <summary>
        /// Enables or disables recipe snapshot processing for this machine.
        /// Defaults to true so existing configurations remain active unless explicitly disabled.
        /// </summary>
        public bool Enabled { get; set; } = true;

        /// <summary>
        /// Leaf name of the start-value trigger tag (rising 0-&gt;1 fires the SV dump).
        /// <para>NOTE: the shipped DB seeds use the short form <b>EX_SV</b> — not
        /// <c>EX_SV_Service</c>. Verify against your PLC's tag list before changing.</para>
        /// </summary>
        public string StartBit { get; set; } = "EX_SV_Service";

        /// <summary>Leaf name of the end-value trigger tag (rising 0-&gt;1 fires the EV dump).</summary>
        public string EndBit { get; set; } = "EX_EV_Service";

        /// <summary>Leaf name of the tag carrying the current batch name / batch ID.</summary>
        public string BatchIdTag { get; set; } = "PLC_BATCH_NAME";

        /// <summary>Leaf name of the tag carrying the lot number.</summary>
        public string LotNoTag { get; set; } = "Lot_No";

        /// <summary>Prefix used by Start-Value recipe tags, e.g. "Start_Value."</summary>
        public string StartType { get; set; } = "Start_Value.";

        /// <summary>Prefix used by End-Value recipe tags, e.g. "End_Value."</summary>
        public string EndType { get; set; } = "End_Value.";

        /// <summary>
        /// OPC DeviceIds that belong to this canonical machine.
        /// Case-insensitive. Example: <c>["CCS720_S7", "CCS720_DA"]</c>.
        /// </summary>
        public List<string> DeviceIds { get; set; } = new();
    }

    /// <summary>Diagnostic switches for the acquisition + recipe pipeline.</summary>
    public sealed class RecipeDiagnosticsOptions
    {
        public const string SectionName = "Ccs:Diagnostics";

        /// <summary>
        /// When true, S7Provider emits an <c>S7_VALUE_RECEIVED</c> line for every successful
        /// PLC read. This is high volume — leave OFF in production unless investigating a
        /// specific tag disappearance.
        /// </summary>
        public bool PlcDiagnostics { get; set; } = false;

        /// <summary>
        /// When true, CommonRecipeService emits a <c>PLC_VALUE_FOUND</c> line for every
        /// parameter written on every snapshot. Off by default: PLC_VALUE_MISSING and
        /// PARAMETER_NOT_FOUND are always emitted regardless of this flag.
        /// </summary>
        public bool RecipePerParameterDiagnostics { get; set; } = false;

        /// <summary>SQL statement is only logged (at Debug) when this is true.</summary>
        public bool SqlStatementDiagnostics { get; set; } = false;

        /// <summary>Slow-query threshold in ms. Applied by <c>SqlLogger</c>.</summary>
        public int SqlSlowQueryMs { get; set; } = 250;
    }

    /// <summary>
    /// Root wrapper bound from appsettings.json "Ccs:RecipeMachines".
    /// Keys are canonical machine names (Parameters.Machine values), NOT OPC DeviceIds.
    /// </summary>
    public sealed class MultiMachineRecipeOptions
    {
        public const string SectionName = "Ccs:RecipeMachines";

        /// <summary>
        /// Global enable/disable switch for recipe snapshot processing across all machines.
        /// Defaults to true so existing configurations remain active unless explicitly disabled.
        /// </summary>
        public bool Enabled { get; set; } = true;

        /// <summary>Canonical machine key -&gt; per-machine recipe config.</summary>
        public Dictionary<string, MachineRecipeOptions> Machines { get; set; } =
            new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Binds <see cref="Enabled"/>, an optional nested <c>Machines</c> dictionary, and any
        /// direct machine sections (e.g. <c>Ccs:RecipeMachines:CCS720</c>) from configuration.
        /// </summary>
        public void BindFrom(Microsoft.Extensions.Configuration.IConfiguration section)
        {
            Microsoft.Extensions.Configuration.ConfigurationBinder.Bind(section, this);

            foreach (var child in section.GetChildren())
            {
                if (string.Equals(child.Key, nameof(Enabled), StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(child.Key, nameof(Machines), StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                // Only treat child sections with properties as machine entries.
                if (!child.GetChildren().Any())
                    continue;

                var machineOpts = new MachineRecipeOptions();
                Microsoft.Extensions.Configuration.ConfigurationBinder.Bind(child, machineOpts);
                Machines[child.Key] = machineOpts;
            }
        }

        /// <summary>
        /// Resolves a canonical machine name from an incoming OPC DeviceId (e.g. "CCS720_S7").
        /// Precedence:
        ///   1. Explicit <see cref="MachineRecipeOptions.DeviceIds"/> mapping.
        ///   2. Strip trailing <c>_S7</c> / <c>_DA</c> / <c>_UA</c> suffix.
        ///   3. Return the input unchanged.
        /// </summary>
        public string Canonicalize(string deviceIdOrMachine)
        {
            if (string.IsNullOrWhiteSpace(deviceIdOrMachine))
                return string.Empty;

            // 1) Explicit mapping.
            foreach (var (canonical, opts) in Machines)
            {
                foreach (var did in opts.DeviceIds)
                {
                    if (string.Equals(did, deviceIdOrMachine, StringComparison.OrdinalIgnoreCase))
                        return canonical;
                }
                if (string.Equals(canonical, deviceIdOrMachine, StringComparison.OrdinalIgnoreCase))
                    return canonical;
            }

            // 2) Strip protocol suffix.
            foreach (var suffix in new[]
            {
                "_S7", "_DA", "_UA",
                "_MODBUSTCP", "_MODBUSRTU", "_ETHERNETIP", "_EIP", "_MQTT", "_BACNET"
            })
            {
                if (deviceIdOrMachine.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    return deviceIdOrMachine.Substring(0, deviceIdOrMachine.Length - suffix.Length);
            }

            // 3) Fallback.
            return deviceIdOrMachine;
        }

        /// <summary>
        /// Returns the options for the given CANONICAL machine, or a default instance if
        /// none is configured. Callers must Canonicalize first.
        /// </summary>
        public MachineRecipeOptions For(string canonicalMachine) =>
            Machines.TryGetValue(canonicalMachine, out var m) ? m : new MachineRecipeOptions();
    }

    public static class MultiMachineRecipeOptionsExtensions
    {
        /// <summary>
        /// Registers <see cref="MultiMachineRecipeOptions"/> with hot-reload support for both
        /// direct machine keys under <c>Ccs:RecipeMachines</c> and nested <c>Machines</c> entries.
        /// </summary>
        public static Microsoft.Extensions.DependencyInjection.IServiceCollection AddMultiMachineRecipeOptions(
            this Microsoft.Extensions.DependencyInjection.IServiceCollection services,
            Microsoft.Extensions.Configuration.IConfiguration configuration)
        {
            var section = configuration.GetSection(MultiMachineRecipeOptions.SectionName);
            Microsoft.Extensions.DependencyInjection.OptionsConfigurationServiceCollectionExtensions
                .Configure<MultiMachineRecipeOptions>(services, section);
            services.Add(Microsoft.Extensions.DependencyInjection.ServiceDescriptor.Singleton<
                Microsoft.Extensions.Options.IConfigureOptions<MultiMachineRecipeOptions>>(
                new Microsoft.Extensions.Options.ConfigureNamedOptions<MultiMachineRecipeOptions>(
                    Microsoft.Extensions.Options.Options.DefaultName,
                    opts => opts.BindFrom(section))));
            return services;
        }
    }
}
