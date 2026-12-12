using Blasphemous.Framework.Stats.Components;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.System;
using Gameplay.GameControllers.Entities;
using Newtonsoft.Json;

namespace Blasphemous.Framework.Stats.StatsPatching.EntitiesStats.SubComponents;

/// <summary>
/// Documenting useful values of a Blasphemous <see cref="EntityStats"/> for <see cref="Enemy"/>
/// </summary>
public class EntityStatsValues_Enemy : IAccessible_Class<EntityStats>
{
    [JsonProperty] public AttributeValues life = new();
    [JsonProperty] public AttributeValues strength = new();
    [JsonProperty] public AttributeValues defense = new();
    [JsonProperty] public AttributeValues physicalDamageReduction = new();
    [JsonProperty] public AttributeValues contactDamageReduction = new();
    [JsonProperty] public AttributeValues magicDamageReduction = new();
    [JsonProperty] public AttributeValues lightningDamageReduction = new();
    [JsonProperty] public AttributeValues fireDamageReduction = new();
    [JsonProperty] public AttributeValues toxicDamageReduction = new();

    /// <inheritdoc/>
    public void GetValueFrom(EntityStats stats)
    {
        if (!ValidationUtils.Validate(stats, x => x != null))
            return;

        life.GetValueFrom(stats.Life);
        strength.GetValueFrom(stats.Strength);
        defense.GetValueFrom(stats.Defense);
        physicalDamageReduction.GetValueFrom(stats.NormalDmgReduction);
        contactDamageReduction.GetValueFrom(stats.ContactDmgReduction);
        magicDamageReduction.GetValueFrom(stats.MagicDmgReduction);
        lightningDamageReduction.GetValueFrom(stats.LightningDmgReduction);
        fireDamageReduction.GetValueFrom(stats.FireDmgReduction);
        toxicDamageReduction.GetValueFrom(stats.ToxicDmgReduction);
    }

    /// <inheritdoc/>
    public void SetValueTo(EntityStats stats)
    {
        if (!ValidationUtils.Validate(stats, x => x != null))
            return;

        life.SetValueTo(stats.Life);
        strength.SetValueTo(stats.Strength);
        defense.SetValueTo(stats.Defense);
        physicalDamageReduction.SetValueTo(stats.NormalDmgReduction);
        contactDamageReduction.SetValueTo(stats.ContactDmgReduction);
        magicDamageReduction.SetValueTo(stats.MagicDmgReduction);
        lightningDamageReduction.SetValueTo(stats.LightningDmgReduction);
        fireDamageReduction.SetValueTo(stats.FireDmgReduction);
        toxicDamageReduction.SetValueTo(stats.ToxicDmgReduction);
    }
}
