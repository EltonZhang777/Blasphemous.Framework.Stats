using Blasphemous.Framework.Stats.Patches;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.System;
using Framework.Inventory;
using Framework.Managers;
using Gameplay.GameControllers.Bosses.Quirce.Attack;
using Gameplay.GameControllers.Penitent.Abilities;
using HarmonyLib;
using Newtonsoft.Json;
using System;
using Tools.Items;
using UnityEngine;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;

/// <summary>
/// Effect for PR09: Taranto to My Sister
/// </summary>
public class PenitentDivineLightEffectValues : ObjectEffectValues<PenitentDivineLightEffect>
{
    /// <summary>
    /// Total duration of the lightning storm, from start to finish, in seconds. The controller
    /// <c>seconds</c> field is isolated through the scoped PR09 storm route while this input is
    /// active; null omits the override and leaves the captured native value untouched.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? totalPrayerDuration; // seconds

    /// <summary>
    /// Initial offset from the penitent's position at which the first lightning bolt spawns. The
    /// controller <c>offset</c> field is isolated through the scoped PR09 storm route while this
    /// input is active; null omits the override and leaves the captured native value untouched.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? initialXOffsetScale; // offset

    /// <summary>
    /// Number of lightning areas summoned per side. The controller <c>totalAreas</c> field is
    /// isolated through the scoped PR09 storm route while this input is active; null omits the
    /// override and leaves the captured native value untouched. Pool sizing stays derived from
    /// this input by the existing safe formula and is never authored directly.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public int? totalLightningBoltsCount; // totalAreas

    /// <summary>
    /// Spacing between successive lightning areas. The controller <c>distanceBetweenAreas</c>
    /// field is isolated through the scoped PR09 storm route while this input is active; null
    /// omits the override and leaves the captured native value untouched.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? distanceBetweenLightningBolts; // distanceBetweenAreas

    /// <summary>
    /// Explicit hit override for PR09 areas. When supplied, including an explicit zero value or a
    /// multiplier-only override, it masks the raw generated-area <c>damage</c> input for the hit
    /// calculation; when null, the raw input (if any) is the effective damage source.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public HitPatchData hitData;

    /// <summary>
    /// Pool size of the lightning bolt object pool, automatically upscaled from the default 20 based on the total number of lightning bolts to be summoned.
    /// </summary>
    internal int LightningBoltPoolSize
    {
        get
        {
            if (!totalLightningBoltsCount.HasValue)
                return 20;

            return Math.Max(20, 8 + (totalLightningBoltsCount.Value * 2));
        }
    }

    private BossAreaSummonAttack AreaSummonAttack => Core.Logic.Penitent.GetComponentInChildren<PrayerUse>().divineLightPrayer;
    private Traverse AreaSummonAttackTraverse => Traverse.Create(AreaSummonAttack);

    /// <inheritdoc/>
    protected override void Read(PenitentDivineLightEffect obj)
    {
        base.Read((ObjectEffect)obj);

        totalPrayerDuration = TraverseUtils.GetValue<float>(AreaSummonAttackTraverse, "seconds", TraverseUtils.TraverseAccessType.Field);
        initialXOffsetScale = TraverseUtils.GetValue<float>(AreaSummonAttackTraverse, "offset", TraverseUtils.TraverseAccessType.Field);
        totalLightningBoltsCount = TraverseUtils.GetValue<int>(AreaSummonAttackTraverse, "totalAreas", TraverseUtils.TraverseAccessType.Field);
        distanceBetweenLightningBolts = TraverseUtils.GetValue<float>(AreaSummonAttackTraverse, "distanceBetweenAreas", TraverseUtils.TraverseAccessType.Field);

        hitData = new()
        {
            basePrayerDamage = (float)TraverseUtils.GetValue<int>(AreaSummonAttackTraverse, "SpawnedAreaAttackDamage", TraverseUtils.TraverseAccessType.Field),
            prayerBonusEfficiency = 1f
        };
    }

    /// <inheritdoc/>
    protected override void Write(PenitentDivineLightEffect obj)
    {
        base.Write((ObjectEffect)obj);
    }
}
