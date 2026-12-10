using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Maximus.Configuration;
using Maximus.Core.Abstractions;
using Microsoft.Extensions.DependencyInjection;
namespace Maximus.Infrastructure.Sql.Sinks
{
    /// <summary>
    /// Extension methods to register the CommonRecipeService in the DI container.
    ///
    /// Usage in Maximus.Worker/DependencyInjection.cs (or Program.cs):
    /// <code>
    /// services.AddCommonRecipeService(configuration);
    /// </code>
    ///
    /// appsettings.json section:
    /// <code>
    /// "Ccs": {
    ///   "RecipeMachines": {
    ///     "CCS320": {
    ///       "StartBit": "EX_SV_Service",
    ///       "EndBit":   "EX_EV_Service",
    ///       "BatchIdTag": "PLC_BATCH_NAME",
    ///       "LotNoTag":   "Lot_No",
    ///       "StartType":  "Start_Value.",
    ///       "EndType":    "End_Value."
    ///     },
    ///     "CCS720": {
    ///       "StartBit": "EX_SV_Service",
    ///       "EndBit":   "EX_EV_Service",
    ///       "BatchIdTag": "PLC_BATCH_NAME",
    ///       "LotNoTag":   "Lot_No",
    ///       "StartType":  "Start_Value.",
    ///       "EndType":    "End_Value."
    ///     },
    ///     "CCS1025": {
    ///       "StartBit": "EX_SV_Service",
    ///       "EndBit":   "EX_EV_Service",
    ///       "BatchIdTag": "PLC_BATCH_NAME",
    ///       "LotNoTag":   "Lot_No",
    ///       "StartType":  "Start_Value.",
    ///       "EndType":    "End_Value."
    ///     }
    ///   }
    /// }
    /// </code>
    /// </summary>
    public static class CommonRecipeServiceExtensions
    {
        /// <summary>
        /// Registers MultiMachineRecipeOptions from configuration and adds
        /// CommonRecipeService as a singleton ITagDataSink.
        ///
        /// IMPORTANT: Remove any registration of the old BatchParameterSnapshotSink
        /// from the DI container before adding this. The two sinks react to the same
        /// trigger tags and running both would double-write EquipmentSettings rows.
        /// </summary>
        public static IServiceCollection AddCommonRecipeService(
            this IServiceCollection services,
            Microsoft.Extensions.Configuration.IConfiguration configuration)
        {
            services.AddMultiMachineRecipeOptions(configuration);

            // Register as singleton so machine state (cached tag values, edge levels)
            // persists across WriteBatchAsync calls — exactly as BatchParameterSnapshotSink did.
            services.AddSingleton<ITagDataSink, CommonRecipeService>();

            return services;
        }
    }
}
