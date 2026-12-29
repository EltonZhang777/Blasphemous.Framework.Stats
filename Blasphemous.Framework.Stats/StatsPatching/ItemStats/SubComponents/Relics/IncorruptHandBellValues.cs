using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.System;
using Framework.Inventory;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using Tools.Items;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Relics;

/// <summary>
/// Values of the RE02 Relic effect <see cref="IncorruptHandBell"/>.
/// Only the gameplay-driving detection distance is exposed; the audio identifier,
/// intensity table, and halo presentation fields stay outside the data model. Unmodeled JSON
/// members are captured only so the applier can diagnose them; they are never written.
/// </summary>
public class IncorruptHandBellValues : ObjectEffectValues<IncorruptHandBell>
{
    /// <summary>
    /// Serialized <c>interactionDistance</c> of the bell, in game units. A null value leaves the
    /// live field untouched on write.
    /// </summary>
    public float? interactionDistance;

    /// <summary>
    /// Unknown JSON members captured by the serializer, including the excluded presentation and
    /// identifier fields. They are never exposed as writable values; the applier refuses to use an
    /// override side that carries any of them and reports their names in its diagnostic.
    /// </summary>
    [JsonExtensionData]
    private IDictionary<string, JToken> _unmodeledJsonMembers { get; set; }

    /// <inheritdoc/>
    protected override void Read(IncorruptHandBell obj)
    {
        base.Read((ObjectEffect)obj);

        interactionDistance = TraverseUtils.GetValue<float>(obj, "interactionDistance", TraverseUtils.TraverseAccessType.Field);
    }

    /// <inheritdoc/>
    protected override void Write(IncorruptHandBell obj)
    {
        base.Write((ObjectEffect)obj);

        TraverseUtils.SetValueIfNotNull(ref obj, "interactionDistance", interactionDistance, TraverseUtils.TraverseAccessType.Field);
    }

    /// <summary>
    /// Returns whether the deserialized JSON carried members outside this class's modeled data.
    /// </summary>
    internal bool TryGetUnmodeledJsonMemberNames(out string[] names)
    {
        if (_unmodeledJsonMembers == null || _unmodeledJsonMembers.Count == 0)
        {
            names = new string[0];
            return false;
        }

        names = _unmodeledJsonMembers.Keys.OrderBy(name => name, StringComparer.Ordinal).ToArray();
        return true;
    }
}
