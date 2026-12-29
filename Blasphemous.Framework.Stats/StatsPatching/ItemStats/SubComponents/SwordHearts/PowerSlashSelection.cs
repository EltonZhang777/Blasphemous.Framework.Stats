namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.SwordHearts;

/// <summary>
/// The validated power-slash selection of an active Sword Heart override: one registered color and
/// one native attack level within the 1..2 range.
/// </summary>
internal sealed class PowerSlashSelection
{
    internal PowerSlashSelection(string itemId, int attackLevel, PowerSlashColor attackColor)
    {
        ItemId = itemId;
        AttackLevel = attackLevel;
        AttackColor = attackColor;
    }

    /// <summary>
    /// The inventory item that owns the selection.
    /// </summary>
    internal string ItemId { get; }

    /// <summary>
    /// The selected native attack level, 1 or 2.
    /// </summary>
    internal int AttackLevel { get; }

    /// <summary>
    /// The selected registered power-slash color.
    /// </summary>
    internal PowerSlashColor AttackColor { get; }
}
