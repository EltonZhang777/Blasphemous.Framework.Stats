using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.StatsPatching.EntitiesStats.EnemyStats;
using Blasphemous.Framework.Stats.StatsPatching.EntitiesStats.PenitentStats;
using Blasphemous.Framework.Stats.StatsPatching.Beads;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.ModdingAPI;
using System.Collections.Generic;
using System.Linq;

namespace Blasphemous.Framework.Stats.StatsPatching;

/// <summary>
/// Register handler for new stats patches. Registrations are forwarded to the active
/// <see cref="PatchSession"/>, which owns the live registration set and the runtime state.
/// </summary>
public static class StatsPatchRegister
{
    private static PatchSession Session => PatchSession.Current;

    internal static IEnumerable<BaseStatsPatch> StatsPatches => Session.Registrations;
    internal static IEnumerable<PenitentStatsPatch> PenitentPatches => Session.Registrations.OfType<PenitentStatsPatch>();
    internal static IEnumerable<EnemyStatsPatch> EnemyPatches => Session.Registrations.OfType<EnemyStatsPatch>();
    internal static IEnumerable<InventoryItemStatsPatch> ItemPatches => Session.Registrations.OfType<InventoryItemStatsPatch>();
    internal static int Total => Session.RegistrationCount;

    /// <summary>
    /// Returns a read-only snapshot of the bead runtime: normalized declarations, canonical identities,
    /// current ownership, logical and physical lifecycle states, diagnostics, and semantic receipts.
    /// Reading it never mutates ownership or performs cleanup. A receipt is runtime evidence only and
    /// is never a gameplay acceptance verdict; in-game acceptance remains a separate verification step.
    /// </summary>
    public static BeadRuntimeObservation BeadObservation => Session.BeadObservation;

    internal static BaseStatsPatch AtIndex(int index) => Session.AtIndex(index);

    internal static BaseStatsPatch AtName(string name)
    {
        BaseStatsPatch result = Session.Contains(name)
            ? Session.Find(name)
            : null;
        if (result == null)
        {
            ModLog.Error($"Failed to access nonexistent stats patch of name `{name}`");
        }
        return result;
    }

    internal static bool Exists(string name) => Session.Contains(name);
    internal static bool Exists(string name, bool active)
    {
        BaseStatsPatch patch = Session.Find(name);
        return patch != null && Session.IsActive(patch) == active;
    }
    internal static bool Exists<T>(string name) where T : BaseStatsPatch => Session.Registrations.OfType<T>().Any(x => x.name == name);
    internal static bool Exists<T>(string name, bool active) where T : BaseStatsPatch => Session.Registrations.OfType<T>().Any(x => x.name == name && Session.IsActive(x) == active);

    /// <summary>
    /// Registers a new stats patch
    /// </summary>
    public static void RegisterStatsPatch(
        this ModServiceProvider provider,
        BaseStatsPatch statsPatch)
    {
        if (provider == null)
            return;

        // prevents repeated registering
        if (!Session.Register(statsPatch))
            return;

        statsPatch.parentModId = provider.RegisteringMod.Id;
        ModLog.Info($"Registered custom stats patch: {statsPatch.name}");
    }
}
