using System.Collections.Generic;
using UnityEngine;

public enum ItemEffect { None, HealHp, FillStamina, RestoreMana }

/// <summary>Static item definition. A new item is one row in ItemDatabase (plus an ItemEffect case for a new effect).</summary>
public class ItemDef
{
    public readonly string id;
    public readonly string name;
    public readonly string description;
    public readonly int maxStack;
    public readonly ItemEffect effect;
    public readonly int amount;

    public ItemDef(string id, string name, string description, int maxStack, ItemEffect effect, int amount = 0)
    {
        this.id = id; this.name = name; this.description = description;
        this.maxStack = maxStack; this.effect = effect; this.amount = amount;
    }
}

/// <summary>The item table (code only, no assets).</summary>
public static class ItemDatabase
{
    public const string HealingDraught = "healing_draught";
    public const string StaminaTonic = "stamina_tonic";
    public const string ManaPotion = "mana_potion";
    public const string TravelRations = "travel_rations";
    public const string LanternOil = "lantern_oil";

    static readonly ItemDef[] items =
    {
        new ItemDef(HealingDraught, "Healing Draught", "Restores 2 HP.", 9, ItemEffect.HealHp, 2),
        new ItemDef(StaminaTonic, "Stamina Tonic", "Fully restores stamina.", 9, ItemEffect.FillStamina),
        new ItemDef(ManaPotion, "Mana Potion", "Restores 50 mana.", 9, ItemEffect.RestoreMana, 50),
        new ItemDef(TravelRations, "Travel Rations", "Dried fruit and hard bread for the road.", 9, ItemEffect.None),
        new ItemDef(LanternOil, "Lantern Oil", "A small flask of oil for a lantern.", 9, ItemEffect.None),
    };

    static Dictionary<string, ItemDef> byId;

    public static IReadOnlyList<ItemDef> All => items;

    public static ItemDef Get(string id)
    {
        if (byId == null)
        {
            byId = new Dictionary<string, ItemDef>();
            foreach (var d in items) byId[d.id] = d;
        }
        return id != null && byId.TryGetValue(id, out var def) ? def : null;
    }
}

/// <summary>Applies an item's effect to the player. The item is consumed only when Apply returns true.</summary>
public static class ItemEffects
{
    public static bool Apply(ItemDef def, PlayerHealth health, PlayerStamina stamina, PlayerMana mana, out string message)
    {
        switch (def.effect)
        {
            case ItemEffect.HealHp:
                if (health == null) break;
                int healed = health.Heal(def.amount);
                message = healed > 0 ? "Restored " + healed + " HP" : "HP already full";
                return healed > 0;
            case ItemEffect.FillStamina:
                if (stamina == null) break;
                if (stamina.IsFull) { message = "Stamina already full"; return false; }
                stamina.Fill();
                message = "Stamina restored";
                return true;
            case ItemEffect.RestoreMana:
                if (mana == null) break;
                float added = mana.Add(def.amount);
                message = added > 0f ? "Restored " + Mathf.RoundToInt(added) + " mana" : "Mana already full";
                return added > 0f;
            default:
                message = "Cannot be used";
                return false;
        }
        message = "Cannot use that here";
        return false;
    }
}
