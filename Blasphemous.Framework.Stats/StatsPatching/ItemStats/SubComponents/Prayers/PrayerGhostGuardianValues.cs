using Framework.Inventory;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;

// WIP
/// <summary>
/// Effect for PR101: Aubade of the Nameless Guardian
/// </summary>
public class PrayerGhostGuardianValues : ObjectEffectValues<PrayerGhostGuardian>
{
    /// <inheritdoc/>
    protected override void Read(PrayerGhostGuardian obj)
    {
        base.Read((ObjectEffect)obj);
    }

    /// <inheritdoc/>
    protected override void Write(PrayerGhostGuardian obj)
    {
        base.Write((ObjectEffect)obj);
    }
}
