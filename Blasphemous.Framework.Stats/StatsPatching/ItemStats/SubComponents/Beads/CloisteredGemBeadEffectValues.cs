using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.System;
using Framework.Inventory;
using Framework.Managers;
using HarmonyLib;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Beads;

// WIP
/// <summary>
/// Effect for RB105 and RB107: Cloistered Ruby &amp; Cloistered Sapphire
/// </summary>
public class CloisteredGemBeadEffectValues : ObjectEffectValues<CloisteredGemBeadEffect>
{
    /// <summary>
    /// Number of attacks that can spawn blades after the effect is triggered.
    /// </summary>
    public int? maxUses;

    public float? projectileSpeed;

    /// <summary>
    /// Base damage of the Cloistered Gem Bead blades.
    /// </summary>
    public float? baseDamage;

    /// <summary>
    /// Multiples of penitent attack damage that will be added to the Cloistered Gem Bead blades damage.
    /// </summary>
    public float? attackDamageMultiplier;

    /// <summary>
    /// Final damage multiplier of the Cloistered Gem Bead blades, multiplying the total damage after all previous effects are applied.
    /// </summary>
    public float? finalDamageMultiplier;

    public HitValues hitValues;

    protected internal Traverse cloisteredGemProjectileAttack;

    protected internal float CurrentPenitentAttackDamage => Core.Logic.Penitent.Stats.Strength.Final;
    protected internal float? ProjectileFinalDamage => baseDamage + (CurrentPenitentAttackDamage * attackDamageMultiplier);

    /// <inheritdoc/>
    protected override void Read(CloisteredGemBeadEffect obj)
    {
        base.Read((ObjectEffect)obj);

        finalDamageMultiplier = TraverseUtils.GetValue<int>(obj, "DamageAmount", TraverseUtils.TraverseAccessType.Field);
        maxUses = TraverseUtils.GetValue<int>(obj, "MaxUses", TraverseUtils.TraverseAccessType.Field);

        cloisteredGemProjectileAttack = Traverse.Create(obj).Field("projectileAttack");
        if (cloisteredGemProjectileAttack != null)
        {
            // WIP
            projectileSpeed = TraverseUtils.GetValue<float>(cloisteredGemProjectileAttack, "projectileSpeed", TraverseUtils.TraverseAccessType.Field);
            baseDamage = TraverseUtils.GetValue<float>(cloisteredGemProjectileAttack, "ProjectileDamageAmount", TraverseUtils.TraverseAccessType.Field);
        }
    }

    /// <inheritdoc/>
    protected override void Write(CloisteredGemBeadEffect obj)
    {
        base.Write((ObjectEffect)obj);

        // WIP
        TraverseUtils.SetValueIfNotNull(ref obj, "DamageAmount", finalDamageMultiplier, TraverseUtils.TraverseAccessType.Field);
        TraverseUtils.SetValueIfNotNull(ref obj, "MaxUses", maxUses, TraverseUtils.TraverseAccessType.Field);
    }
}
