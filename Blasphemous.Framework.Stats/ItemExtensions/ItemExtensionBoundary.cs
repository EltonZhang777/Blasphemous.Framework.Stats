using Blasphemous.ModdingAPI;
using System;
using System.Globalization;
using System.Reflection;

namespace Blasphemous.Framework.Stats.ItemExtensions
{
    /// <summary>
    /// Optional integration boundary for C# item effects. Probing happens only when this boundary
    /// is used; core Stats and JSON item patches neither construct nor inspect it.
    /// </summary>
    internal sealed class ItemExtensionBoundary
    {
        private const string AdapterTypeName = "Blasphemous.Framework.Stats.ItemExtensions.ItemsExtensionAdapter";
        private const string CompatibleRuntime = "Blasphemous.Framework.Items 0.2.0 (assembly ItemFramework, version 0.2.0.0, neutral culture, unsigned)";
        private const string Recovery = " Install or enable " + CompatibleRuntime + " in this profile and remove conflicting Items versions. Stats and JSON Stats Patches remain available, but C# item extensions cannot run until then.";

        private readonly object _sync = new object();
        private readonly Func<Assembly> _resolveContract;
        private readonly Action<string> _reportDiagnostic;
        private ItemExtensionAvailability _availability;
        private IItemExtensionAdapter _adapter;

        internal static readonly ItemExtensionBoundary Current = new ItemExtensionBoundary(LoadContractAssembly, ReportToModLog);

        /// <summary>
        /// Creates an isolated check for the production assembly loader and ModLog sink.
        /// </summary>
        internal ItemExtensionBoundary()
            : this(LoadContractAssembly, ReportToModLog)
        {
        }

        internal ItemExtensionBoundary(Action<string> reportDiagnostic)
            : this(LoadContractAssembly, reportDiagnostic)
        {
        }

        internal ItemExtensionBoundary(Func<Assembly> resolveContract, Action<string> reportDiagnostic)
        {
            _resolveContract = resolveContract;
            _reportDiagnostic = reportDiagnostic;
        }

        internal ItemExtensionAvailability Availability
        {
            get
            {
                lock (_sync)
                {
                    EnsureProbed();
                    return _availability;
                }
            }
        }

        internal bool IsAvailable
        {
            get { return Availability.IsAvailable; }
        }

        /// <summary>
        /// The typed adapter, or null when the extension is disabled. Accessing this member performs the lazy probe.
        /// </summary>
        internal IItemExtensionAdapter Adapter
        {
            get
            {
                lock (_sync)
                {
                    EnsureProbed();
                    return _adapter;
                }
            }
        }

        /// <summary>
        /// Gates creation of an author effect. Unavailable means false and zero author factory calls.
        /// This is an internal foundation gate, not a registration or attachment API.
        /// </summary>
        internal bool TryCreateAuthorEffect<TEffect>(Func<TEffect> authorFactory, out TEffect effect)
        {
            effect = default(TEffect);
            if (authorFactory == null || !IsAvailable)
            {
                return false;
            }

            effect = authorFactory();
            return true;
        }

        private void EnsureProbed()
        {
            if (_availability != null)
            {
                return;
            }

            IItemExtensionAdapter adapter = null;
            string failure;
            try
            {
                adapter = Probe(out failure);
            }
            catch (Exception ex)
            {
                adapter = null;
                failure = "The Items contract probe failed (" + ex.GetType().Name + ").";
            }

            if (adapter == null)
            {
                _availability = ItemExtensionAvailability.Unavailable(
                    "C# item extensions are disabled: " + failure + Recovery);
                _adapter = null;
                ReportSafely(_availability.Diagnostic);
                return;
            }

            _availability = ItemExtensionAvailability.Available();
            _adapter = adapter;
        }

        private IItemExtensionAdapter Probe(out string failure)
        {
            Assembly assembly;
            try
            {
                assembly = _resolveContract == null ? null : _resolveContract();
            }
            catch (Exception ex)
            {
                failure = "Blasphemous.Framework.Items 0.2.0 could not be loaded from the installed mod/profile (" + ex.GetType().Name + ").";
                return null;
            }

            if (!ItemsContractInspector.TryValidateIdentity(assembly, out failure))
            {
                return null;
            }

            Type effectType;
            Type[] triggerTypes;
            Type hostType;
            if (!ItemsContractInspector.TryValidateContract(
                assembly,
                out effectType,
                out triggerTypes,
                out hostType,
                out failure))
            {
                return null;
            }

            return BindProductionAdapter(effectType, triggerTypes, ref failure);
        }

        private static IItemExtensionAdapter BindProductionAdapter(Type effectType, Type[] triggerTypes, ref string failure)
        {
            try
            {
                // Resolve the typed adapter only after the optional contract has passed validation.
                // Reflection keeps its Items-typed members out of the core boundary's load path.
                Type adapterType = typeof(ItemExtensionBoundary).Assembly.GetType(AdapterTypeName, false);
                if (adapterType == null)
                {
                    failure = "The production adapter for strongly typed C# item extensions is missing.";
                    return null;
                }

                IItemExtensionAdapter adapter = Activator.CreateInstance(adapterType, true) as IItemExtensionAdapter;
                if (adapter == null)
                {
                    failure = "The production adapter for strongly typed C# item extensions has an incompatible shape.";
                    return null;
                }

                if (adapter.EffectBaseType != effectType || !SameTypes(adapter.TriggerBaseTypes, triggerTypes))
                {
                    failure = "The production adapter does not match the verified Items authoring contract.";
                    return null;
                }

                failure = null;
                return adapter;
            }
            catch (Exception ex)
            {
                failure = "The strongly typed Items adapter could not be bound (" + ex.GetType().Name + ").";
                return null;
            }
        }

        private static bool SameTypes(Type[] actual, Type[] expected)
        {
            if (actual == null || expected == null || actual.Length != expected.Length)
            {
                return false;
            }

            for (int actualIndex = 0; actualIndex < actual.Length; actualIndex++)
            {
                Type candidate = actual[actualIndex];
                if (candidate == null)
                {
                    return false;
                }

                bool found = false;
                for (int expectedIndex = 0; expectedIndex < expected.Length; expectedIndex++)
                {
                    if (candidate == expected[expectedIndex])
                    {
                        found = true;
                        break;
                    }
                }

                if (!found)
                {
                    return false;
                }
            }

            return true;
        }

        private void ReportSafely(string diagnostic)
        {
            if (_reportDiagnostic == null)
            {
                return;
            }

            try
            {
                _reportDiagnostic(diagnostic);
            }
            catch
            {
                // Diagnostics must never turn an unavailable optional extension into a core failure.
            }
        }

        private static Assembly LoadContractAssembly()
        {
            AssemblyName identity = new AssemblyName
            {
                Name = ItemsContractInspector.ExpectedAssemblyName,
                Version = ItemsContractInspector.ExpectedAssemblyVersion,
                CultureInfo = CultureInfo.InvariantCulture,
            };
            return Assembly.Load(identity);
        }

        private static void ReportToModLog(string diagnostic)
        {
            ModLog.Warn(diagnostic);
        }
    }
}
