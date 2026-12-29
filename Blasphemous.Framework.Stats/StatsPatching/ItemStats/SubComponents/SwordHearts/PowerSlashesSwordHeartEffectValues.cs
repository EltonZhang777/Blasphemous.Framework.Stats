using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.System;
using Framework.Inventory;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using System;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.SwordHearts;

/// <summary>
/// Values for HE201: Heart of the Single Sword. The base effect fields are inherited; the
/// power-slash color is read from and written to the native component, while the optional attack
/// level selects the native power-slash level used by the Sword Heart runtime override. When an
/// addition omits the color, writing the component selects the registered HE201 default Red.
/// </summary>
public class PowerSlashesSwordHeartEffectValues : ObjectEffectValues<PowerSlashesSwordHeartEffect>
{
    /// <summary>
    /// The registered color used by an addition or runtime selection that omits <see cref="slashColor"/>.
    /// </summary>
    internal const PowerSlashColor DefaultSlashColor = PowerSlashColor.Red;

    /// <summary>
    /// The native power-slash attack level used when an addition omits <see cref="attackLevel"/>.
    /// </summary>
    internal const int DefaultAttackLevel = 2;

    /// <summary>
    /// The registered slash color written to the native power-slash effect's <c>slashColor</c>.
    /// <see cref="PowerSlashColor.Blue"/> and <see cref="PowerSlashColor.Red"/> mirror the native
    /// colors; any other value is rejected before the component is created or written. On an
    /// addition, omission selects the registered HE201 default Red; on a deletion, omission stays a
    /// wildcard and does not constrain the native color.
    /// </summary>
    [JsonConverter(typeof(StringEnumConverter))]
    public PowerSlashColor? slashColor;

    /// <summary>
    /// The native power-slash attack level to select: 1 for the normal slash animation state or
    /// 2 for the power-slash state. When omitted, the vanilla power-slash level (2) is used. This is
    /// a runtime selection only and is never written to the native component or used by deletion.
    /// </summary>
    public int? attackLevel;

    /// <summary>
    /// The effective registered color for an addition or runtime selection: explicit value when
    /// present, otherwise the HE201-native default Red. This does not mutate the JSON field.
    /// </summary>
    internal PowerSlashColor EffectiveSlashColor => slashColor ?? DefaultSlashColor;

    /// <summary>
    /// The effective level for an addition or runtime selection: explicit value when present,
    /// otherwise the native power-slash level 2. This does not mutate the JSON field.
    /// </summary>
    internal int EffectiveAttackLevel => attackLevel ?? DefaultAttackLevel;

    /// <inheritdoc/>
    protected override void Read(PowerSlashesSwordHeartEffect obj)
    {
        base.Read((ObjectEffect)obj);

        PowerSlashesSwordHeartEffect.SlashColors nativeColor =
            TraverseUtils.GetValue<PowerSlashesSwordHeartEffect.SlashColors>(
            obj, "slashColor", TraverseUtils.TraverseAccessType.Field);
        slashColor = (PowerSlashColor)(int)nativeColor;
    }

    /// <inheritdoc/>
    protected override void Write(PowerSlashesSwordHeartEffect obj)
    {
        base.Write((ObjectEffect)obj);

        // An omitted slashColor is the registered HE201 default on write. Do not initialize the
        // nullable JSON field itself: null must stay a wildcard in effectDeletions.
        PowerSlashesSwordHeartEffect.SlashColors? nativeColor =
            (PowerSlashesSwordHeartEffect.SlashColors)(int)EffectiveSlashColor;
        TraverseUtils.SetValueIfNotNull(
            ref obj, "slashColor", nativeColor, TraverseUtils.TraverseAccessType.Field);
    }

    /// <inheritdoc/>
    internal override bool TryValidate(out string diagnostic)
    {
        if (slashColor.HasValue
            && !Enum.IsDefined(typeof(PowerSlashColor), slashColor.Value))
        {
            diagnostic =
                $"Invalid power-slash slashColor value `{(int)slashColor.Value}`. " +
                $"Registered colors are `{PowerSlashColor.Blue}` and `{PowerSlashColor.Red}`.";
            return false;
        }

        if (attackLevel.HasValue && (attackLevel.Value < 1 || attackLevel.Value > 2))
        {
            diagnostic =
                $"Invalid power-slash attackLevel value `{attackLevel.Value}`. " +
                "The native power-slash range is 1..2.";
            return false;
        }

        diagnostic = null;
        return true;
    }
}
