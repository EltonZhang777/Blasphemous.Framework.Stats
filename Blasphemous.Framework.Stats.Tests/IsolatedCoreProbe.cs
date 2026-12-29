using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.ItemExtensions;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.NewbieEltonLibs.Serialization;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Runs inside a disposable AppDomain whose application base has no ItemFramework.dll.
    /// It is a CLR load/type-resolution probe and a fake-host JSON patch probe, not a game startup.
    /// </summary>
    public sealed class IsolatedCoreProbe : MarshalByRefObject
    {
        public string RunWithoutItemsAssembly()
        {
            return RunScenario(false);
        }

        public string RunWithIncompatibleItemsAssembly()
        {
            return RunScenario(true);
        }

        private static string RunScenario(bool incompatibleItemsInstalled)
        {
            try
            {
                if (IsItemsAssemblyLoaded())
                {
                    return "FAIL: ItemFramework was already loaded before the absence check.";
                }

                if (incompatibleItemsInstalled)
                {
                    Assembly installed = Assembly.Load("ItemFramework");
                    if (installed.GetName().Version != new Version(0, 1, 0, 0))
                    {
                        return "FAIL: The isolated application base did not bind the deliberately incompatible Items identity.";
                    }
                }
                else
                {
                    try
                    {
                        Assembly.Load("ItemFramework");
                        return "FAIL: ItemFramework unexpectedly loaded from this application base.";
                    }
                    catch (FileNotFoundException)
                    {
                        // The isolated application base really has no Items assembly.
                    }
                }

                Assembly statsAssembly = Assembly.Load("StatsFramework");
                Type[] productionTypes = statsAssembly.GetTypes();
                if (productionTypes.Length == 0)
                {
                    return "FAIL: StatsFramework reported no production types.";
                }

                string? coreFailure = ExerciseJsonItemPatchPath();
                if (coreFailure != null)
                {
                    return "FAIL: " + coreFailure;
                }

                string? boundaryFailure = ExerciseUnavailableBoundary();
                if (boundaryFailure != null)
                {
                    return "FAIL: " + boundaryFailure;
                }

                bool unexpectedItemsResolution = incompatibleItemsInstalled
                    ? AppDomain.CurrentDomain.GetAssemblies().Any(
                        assembly => string.Equals(assembly.GetName().Name, "ItemFramework", StringComparison.OrdinalIgnoreCase)
                            && assembly.GetName().Version != new Version(0, 1, 0, 0))
                    : IsItemsAssemblyLoaded();
                if (unexpectedItemsResolution)
                {
                    return "FAIL: An unexpected ItemFramework identity became loaded while exercising core Stats or the unavailable boundary.";
                }

                return "PASS";
            }
            catch (Exception ex)
            {
                return "FAIL: " + ex;
            }
        }

        private static string? ExerciseJsonItemPatchPath()
        {
            JsonSerializerSettings settings = JsonSerializerSettingsFactory.CreateStatsPatchSettings();
            // The generic legacy JSON path is exercised through a non-bead item. Live beads are
            // deliberately routed to BeadRuntime instead of this legacy inheritance writer.
            var data = new InventoryItemData("RE01")
            {
                inheritenceSettings = new BaseInventoryObjectValues { carryOnStart = true },
            };
            var original = new InventoryItemStatsPatch
            {
                name = "isolated-json-probe",
                activeType = BaseStatsPatch.ActiveType.Manually,
                statsPatches = [data],
            };

            string json = JsonConvert.SerializeObject(original, Formatting.None, settings);
            InventoryItemStatsPatch? roundTripped = JsonConvert.DeserializeObject<InventoryItemStatsPatch>(json, settings);
            if (roundTripped == null
                || roundTripped.name != original.name
                || roundTripped.activeType != BaseStatsPatch.ActiveType.Manually
                || roundTripped.statsPatches == null
                || roundTripped.statsPatches.Count != 1)
            {
                return "The JSON patch did not round-trip through the production serializer settings.";
            }

            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE01");
            target.CarryOnStart = false;
            var session = new PatchSession { Host = host, IsGameSceneLoaded = () => true };
            session.Register(roundTripped);
            if (!session.Activate(roundTripped))
            {
                return "The JSON item patch could not be activated in a loaded scene.";
            }

            if (!session.GetApplier(roundTripped.statsPatches[0]).IsApplied || !target.CarryOnStart)
            {
                return "The activated JSON item patch did not apply its inherited flag through the item-patch host seam.";
            }

            return null;
        }

        private static string? ExerciseUnavailableBoundary()
        {
            var diagnostics = new List<string>();
            var boundary = new ItemExtensionBoundary(diagnostics.Add);
            ItemExtensionAvailability availability = boundary.Availability;
            if (availability.IsAvailable || boundary.Adapter != null)
            {
                return "The optional extension accepted an application base with no Items assembly.";
            }

            string? diagnostic = availability.Diagnostic;
            if (string.IsNullOrEmpty(diagnostic)
                || !diagnostic!.Contains("C# item extensions are disabled")
                || !diagnostic.Contains("Install or enable")
                || !diagnostic.Contains("ItemFramework"))
            {
                return "The absent Items assembly did not produce the actionable disabled diagnostic.";
            }

            int factoryCalls = 0;
            bool created = boundary.TryCreateAuthorEffect(
                () =>
                {
                    factoryCalls++;
                    return new object();
                },
                out object? effect);
            if (created || factoryCalls != 0 || effect != null)
            {
                return "The unavailable optional extension invoked or accepted an author factory.";
            }

            if (diagnostics.Count != 1 || diagnostics[0] != diagnostic)
            {
                return "The unavailable extension did not report exactly one diagnostic.";
            }

            return null;
        }

        private static bool IsItemsAssemblyLoaded()
        {
            return AppDomain.CurrentDomain.GetAssemblies().Any(
                assembly => string.Equals(assembly.GetName().Name, "ItemFramework", StringComparison.OrdinalIgnoreCase));
        }
    }
}
