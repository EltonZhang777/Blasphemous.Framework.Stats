using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.RelicMechanics;
using Blasphemous.ModdingAPI;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Framework.Inventory;
using Framework.Managers;
using Tools.Level.Actionables;
using UnityEngine;

namespace Blasphemous.Framework.Stats.TestMod.RelicVerification;

/// <summary>
/// Read-only live-game observation for #130 plus one test-only write: assigning the Relic-owned
/// fieldRules list of a manually activated public RelicMechanicsPatch, registered with the existing
/// public provider.RegisterStatsPatch API. It never writes a FaithPlatform field, animator, tween or
/// collider, never edits assets/saves/defaults, and adds no production Harmony hook.
/// </summary>
internal sealed class UnityRelicFieldVerificationIO : IRelicFieldVerificationIO
{
    private RelicMechanicsPatch? _patch;
    private RelicFieldRegistration _registration = new RelicFieldRegistration();

    internal void Register(ModServiceProvider? provider)
    {
        _registration = new RelicFieldRegistration { Attempted = true };
        if (provider == null)
        {
            _registration.Error = "ModServiceProvider-is-null";
            return;
        }
        try
        {
            _patch = new RelicMechanicsPatch
            {
                name = RelicFieldVerificationCatalog.PatchName,
                activeType = BaseStatsPatch.ActiveType.Manually,
                gateRules = new List<RelicGateRule>(),
                bellRules = new List<RelicBellRule>(),
                fieldRules = new List<RelicFieldRule>()
            };
            provider.RegisterStatsPatch(_patch);
            _registration.CallReturned = true;
        }
        catch (Exception ex)
        {
            _registration.Error = ex.GetType().Name + ":" + (ex.Message ?? string.Empty);
        }
    }

    public RelicFieldRegistration ReadRegistration()
    {
        return new RelicFieldRegistration
        {
            Attempted = _registration.Attempted,
            CallReturned = _registration.CallReturned,
            Error = _registration.Error
        };
    }

    public RelicFieldOperationResult Apply(IList<RelicFieldRuleSpec> rules)
    {
        if (_patch == null) return RelicFieldOperationResult.Failed("PatchNotRegistered");
        try
        {
            List<RelicFieldRule> converted = new List<RelicFieldRule>();
            foreach (RelicFieldRuleSpec rule in rules)
            {
                RelicInstanceSelector? selector = null;
                if (rule.Instance != null)
                {
                    selector = new RelicInstanceSelector
                    {
                        scene = rule.Instance.Scene,
                        path = rule.Instance.Path,
                        componentType = rule.Instance.ComponentType,
                        occurrence = rule.Instance.Occurrence
                    };
                }
                converted.Add(new RelicFieldRule
                {
                    family = rule.Family,
                    field = rule.Field,
                    boolValue = rule.BoolValue,
                    floatValue = rule.FloatValue,
                    instance = selector
                });
            }
            // Public RelicMechanicsPatch surface only. The manual patch is reconciled by the
            // existing production lifecycle when the operator runs 'statspatch activate'.
            _patch.fieldRules = converted;
            return RelicFieldOperationResult.Ok();
        }
        catch (Exception ex)
        {
            return RelicFieldOperationResult.Failed(ex.GetType().Name + ":" + (ex.Message ?? string.Empty));
        }
    }

    public RelicFieldOperationResult Revert()
    {
        if (_patch == null) return RelicFieldOperationResult.Failed("PatchNotRegistered");
        try
        {
            _patch.fieldRules = new List<RelicFieldRule>();
            return RelicFieldOperationResult.Ok();
        }
        catch (Exception ex)
        {
            return RelicFieldOperationResult.Failed(ex.GetType().Name + ":" + (ex.Message ?? string.Empty));
        }
    }

    public RelicFieldObservation Observe()
    {
        RelicFieldObservation observation = new RelicFieldObservation();
        try
        {
            InventoryManager inventory = Core.InventoryManager;
            if (inventory == null)
            {
                observation.Error = "Core.InventoryManager-is-null";
                return observation;
            }
            observation.InventoryReady = true;
            observation.Owned = inventory.IsRelicOwned(RelicFieldVerificationCatalog.RelicId);
            observation.Equipped = inventory.IsRelicEquipped(RelicFieldVerificationCatalog.RelicId);
            BaseInventoryObject? relic = inventory.GetRelic(RelicFieldVerificationCatalog.RelicId);
            if (relic != null)
            {
                InventoryItemData snapshot = new InventoryItemData(RelicFieldVerificationCatalog.RelicId);
                snapshot.GetValueFrom(relic);
                foreach (IItemEffectValues effect in snapshot.vanillaEffects)
                {
                    if (effect is ItemFlagValues) observation.ItemFlagCount++;
                }
            }
            EventManager events = Core.Events;
            if (events == null)
            {
                observation.Error = "Core.Events-is-null";
                return observation;
            }
            observation.RevealFlag = events.GetFlag(RelicFieldVerificationCatalog.RevealFlagName);
            observation.FlagsRead = true;
            observation.Instances = ReadFaithPlatforms();
            return observation;
        }
        catch (Exception ex)
        {
            observation.Error = ex.GetType().Name + ":" + (ex.Message ?? string.Empty);
            return observation;
        }
    }

    private sealed class Candidate
    {
        internal FaithPlatform Platform = null!;
        internal string Scene = string.Empty;
        internal string Path = string.Empty;
        internal string ComponentType = string.Empty;
        internal string SortKey = string.Empty;
        internal string Occurrence = string.Empty;
    }

    /// <summary>
    /// Mirrors the read-only identity heuristic of the production host (valid loaded Resources
    /// objects, normalized scene name, root-to-leaf path, deterministic sibling component ordinal).
    /// It is deliberately local to TestMod and cannot read or write production internals.
    /// </summary>
    private static List<RelicFieldLiveInstance> ReadFaithPlatforms()
    {
        List<RelicFieldLiveInstance> result = new List<RelicFieldLiveInstance>();
        FaithPlatform[] all = Resources.FindObjectsOfTypeAll<FaithPlatform>();
        List<Candidate> candidates = new List<Candidate>();
        foreach (FaithPlatform platform in all)
        {
            if (platform == null || platform.gameObject == null) continue;
            UnityEngine.SceneManagement.Scene scene = platform.gameObject.scene;
            if (!scene.IsValid() || string.IsNullOrEmpty(scene.name)) continue;
            if (string.Equals(scene.name, "DontDestroyOnLoad", StringComparison.Ordinal)) continue;
            string path = BuildPath(platform.transform);
            if (path.Length == 0 || path.IndexOf("(Clone)", StringComparison.Ordinal) >= 0) continue;
            string componentType = platform.GetType().FullName ?? RelicFieldVerificationCatalog.ComponentType;
            if (!string.Equals(componentType, RelicFieldVerificationCatalog.ComponentType, StringComparison.Ordinal)) continue;
            FaithPlatform[] siblings = platform.gameObject.GetComponents<FaithPlatform>();
            int ordinal = 0;
            for (int i = 0; i < siblings.Length; i++)
            {
                if (ReferenceEquals(siblings[i], platform)) { ordinal = i; break; }
            }
            candidates.Add(new Candidate
            {
                Platform = platform,
                Scene = NormalizeScene(scene.name),
                Path = path,
                ComponentType = componentType,
                SortKey = SortKey(platform.transform) + "|" + ordinal.ToString("D4", CultureInfo.InvariantCulture)
            });
        }
        candidates.Sort((a, b) => string.CompareOrdinal(a.Scene + "|" + a.Path + "|" + a.SortKey, b.Scene + "|" + b.Path + "|" + b.SortKey));
        Dictionary<string, List<Candidate>> groups = new Dictionary<string, List<Candidate>>(StringComparer.Ordinal);
        foreach (Candidate candidate in candidates)
        {
            string groupKey = candidate.Scene + "|" + candidate.Path + "|" + candidate.ComponentType;
            List<Candidate>? group;
            if (!groups.TryGetValue(groupKey, out group)) { group = new List<Candidate>(); groups[groupKey] = group; }
            group.Add(candidate);
        }
        foreach (KeyValuePair<string, List<Candidate>> pair in groups)
        {
            bool ambiguous = false;
            for (int i = 1; i < pair.Value.Count; i++)
            {
                if (string.Equals(pair.Value[i - 1].SortKey, pair.Value[i].SortKey, StringComparison.Ordinal)) { ambiguous = true; break; }
            }
            for (int index = 0; index < pair.Value.Count; index++)
            {
                Candidate candidate = pair.Value[index];
                RelicFieldInstanceIdentity identity = new RelicFieldInstanceIdentity
                {
                    Scene = candidate.Scene,
                    Path = candidate.Path,
                    ComponentType = candidate.ComponentType,
                    Occurrence = ambiguous ? "ambiguous" : index.ToString("D3", CultureInfo.InvariantCulture)
                };
                RelicFieldLiveInstance live = new RelicFieldLiveInstance { Identity = identity };
                ReadCandidate(candidate.Platform, live);
                result.Add(live);
            }
        }
        return result;
    }

    private static void ReadCandidate(FaithPlatform platform, RelicFieldLiveInstance live)
    {
        try
        {
            SpriteRenderer? renderer = TraverseUtils.GetValue<SpriteRenderer>(platform, "spriteRenderer", TraverseUtils.TraverseAccessType.Field);
            Collider2D? collision = TraverseUtils.GetValue<Collider2D>(platform, "collision", TraverseUtils.TraverseAccessType.Field);
            bool? first = TraverseUtils.GetValue<bool>(platform, "firstPlatform", TraverseUtils.TraverseAccessType.Field);
            float? activation = TraverseUtils.GetValue<float>(platform, "activationDelay", TraverseUtils.TraverseAccessType.Field);
            float? deactivation = TraverseUtils.GetValue<float>(platform, "deactivationDelay", TraverseUtils.TraverseAccessType.Field);
            live.FirstPlatform = first;
            live.ActivationDelay = activation;
            live.DeactivationDelay = deactivation;
            live.ValuesRead = first.HasValue && activation.HasValue && deactivation.HasValue;
            live.ActiveInHierarchy = platform.gameObject.activeInHierarchy;
            live.ComponentEnabled = platform.enabled;
            live.Showing = platform.showing;
            live.HasRenderer = renderer != null;
            live.RendererEnabled = renderer != null && renderer.enabled;
            live.RendererVisible = renderer != null && renderer.enabled && renderer.isVisible;
            live.HasCollision = collision != null;
            live.CollisionEnabled = collision != null && collision.enabled;
        }
        catch (Exception)
        {
            live.ValuesRead = false;
            live.FirstPlatform = null;
            live.ActivationDelay = null;
            live.DeactivationDelay = null;
        }
    }

    private static string NormalizeScene(string scene)
    {
        const string suffix = "_LOGIC";
        return scene.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)
            ? scene.Substring(0, scene.Length - suffix.Length) : scene;
    }

    private static string BuildPath(Transform transform)
    {
        List<string> names = new List<string>();
        Transform? current = transform;
        while (current != null)
        {
            if (string.IsNullOrEmpty(current.name)) return string.Empty;
            names.Add(current.name);
            current = current.parent;
        }
        names.Reverse();
        return string.Join("/", names.ToArray());
    }

    private static string SortKey(Transform transform)
    {
        List<string> indexes = new List<string>();
        Transform? current = transform;
        while (current != null)
        {
            indexes.Add((current.GetSiblingIndex()).ToString("D8", CultureInfo.InvariantCulture));
            current = current.parent;
        }
        indexes.Reverse();
        return string.Join("/", indexes.ToArray());
    }
}
