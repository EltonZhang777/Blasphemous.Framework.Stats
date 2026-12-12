using Framework.Inventory;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;

// WIP
/// <summary>
/// Effect for PR08: Zarabanda of the Safe Haven
/// </summary>
public class PrayerShieldEffectValues : ObjectEffect_StatValues<PrayerShieldEffect>
{
    /// <inheritdoc/>
    protected override void Read(PrayerShieldEffect obj)
    {
        base.Read((ObjectEffect_Stat)obj);
    }

    /// <inheritdoc/>
    protected override void Write(PrayerShieldEffect obj)
    {
        base.Write((ObjectEffect_Stat)obj);
    }
}
