using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.System;
using Framework.Inventory;
using Tools.Items;

namespace Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;

public class ObjectEffect_ChangeItemValues : ObjectEffectValues<ObjectEffect_ChangeItem>
{
    /// <summary>
    /// Whether a new inventory object is added after triggering this effect.
    /// </summary>
    public bool? changeToNewItem;

    /// <summary>
    /// Whether to automatically equip the newly-added item
    /// </summary>
    public bool? autoEquipNewItem;

    public InventoryObjectInspector newItem;

    /// <inheritdoc/>
    protected override void Read(ObjectEffect_ChangeItem obj)
    {
        base.Read((ObjectEffect)obj);

        changeToNewItem = TraverseUtils.GetValue<bool>(obj, "addObject", TraverseUtils.TraverseAccessType.Field);
        autoEquipNewItem = TraverseUtils.GetValue<bool>(obj, "equip", TraverseUtils.TraverseAccessType.Field);
        newItem = TraverseUtils.GetValue<InventoryObjectInspector>(obj, "NewItem", TraverseUtils.TraverseAccessType.Field);
    }

    /// <inheritdoc/>
    protected override void Write(ObjectEffect_ChangeItem obj)
    {
        base.Write((ObjectEffect)obj);

        TraverseUtils.SetValueIfNotNull(ref obj, "addObject", changeToNewItem, TraverseUtils.TraverseAccessType.Field);
        TraverseUtils.SetValueIfNotNull(ref obj, "equip", autoEquipNewItem, TraverseUtils.TraverseAccessType.Field);
        TraverseUtils.SetValueIfNotNull(ref obj, "NewItem", newItem, TraverseUtils.TraverseAccessType.Field);
    }
}
