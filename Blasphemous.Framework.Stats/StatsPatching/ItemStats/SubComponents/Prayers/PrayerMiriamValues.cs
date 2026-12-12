using Framework.Inventory;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;

// WIP
/// <summary>
/// Effect for PR201: Cantiña of the Blue Rose
/// </summary>
public class PrayerMiriamValues : ObjectEffectValues<PrayerMiriam>
{
    /// <inheritdoc/>
    protected override void Read(PrayerMiriam obj)
    {
        base.Read((ObjectEffect)obj);
    }

    /// <inheritdoc/>
    protected override void Write(PrayerMiriam obj)
    {
        base.Write((ObjectEffect)obj);
    }
}
