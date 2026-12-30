using Blasphemous.Framework.Stats.Patches;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.System;
using Framework.Inventory;
using Newtonsoft.Json;
using Tools.Items;
using UnityEngine;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;

// WIP
/// <summary>
/// Effect for PR03: Debla of the Lights
/// </summary>
public class PenitentLightBeamEffectValues : ObjectEffectValues<PenitentLightBeamEffect>
{
    public string penitentColorWhileCasting;

    /// <summary>
    /// Optional raw beam damage for the effect's own <c>DamageAmount</c> input. Null omits the
    /// write and leaves the component's native value alone. This is the effective raw source for
    /// PR03; the spawned beam area prefab's own damage is shadowed by the native effect and is not
    /// a second input.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public int? rawDamage;

    public HitPatchData hitData;
    internal const string VanillaCastingColor = "#439AC3FF";

    /// <inheritdoc/>
    protected override void Read(PenitentLightBeamEffect obj)
    {
        base.Read((ObjectEffect)obj);

        penitentColorWhileCasting = VanillaCastingColor;
        rawDamage = TraverseUtils.GetValue<int>(obj, "DamageAmount", TraverseUtils.TraverseAccessType.Field);
        hitData = new()
        {
            basePrayerDamage = (float)TraverseUtils.GetValue<int>(obj, "DamageAmount", TraverseUtils.TraverseAccessType.Field),
            prayerBonusEfficiency = 1f
        };
    }

    /// <inheritdoc/>
    protected override void Write(PenitentLightBeamEffect obj)
    {
        base.Write((ObjectEffect)obj);

        TraverseUtils.SetValueIfNotNull(ref obj, "DamageAmount", rawDamage, TraverseUtils.TraverseAccessType.Field);
    }
}
