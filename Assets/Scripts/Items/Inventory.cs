using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>One inventory slot: an item and how many of it.</summary>
public class ItemStack
{
    public readonly ItemDef def;
    public int count;

    public ItemStack(ItemDef def, int count) { this.def = def; this.count = count; }
}

/// <summary>
/// The player's items. Static (like TravelService), so it carries across scene travel; not saved to disk.
/// Refilled with the starting set on every play-mode start / game launch and on R restart in the arena (GameManager.Restart).
/// </summary>
public static class Inventory
{
    static readonly List<ItemStack> stacks = new List<ItemStack>();

    public static IReadOnlyList<ItemStack> Stacks => stacks;
    public static event Action OnChanged;

    public static int Count(string id)
    {
        int n = 0;
        foreach (var s in stacks) if (s.def.id == id) n += s.count;
        return n;
    }

    /// <summary>Adds items, filling existing stacks up to maxStack before starting new ones. False for an unknown id.</summary>
    public static bool Add(string id, int n)
    {
        var def = ItemDatabase.Get(id);
        if (def == null || n <= 0) return false;
        foreach (var s in stacks)
        {
            if (n <= 0) break;
            if (s.def != def || s.count >= def.maxStack) continue;
            int add = Mathf.Min(n, def.maxStack - s.count);
            s.count += add;
            n -= add;
        }
        while (n > 0)
        {
            int add = Mathf.Min(n, def.maxStack);
            stacks.Add(new ItemStack(def, add));
            n -= add;
        }
        OnChanged?.Invoke();
        return true;
    }

    /// <summary>Applies the item's effect; on success removes one (and the stack when it empties).</summary>
    public static bool TryUse(string id, PlayerHealth health, PlayerStamina stamina, PlayerMana mana, out string message)
    {
        ItemStack stack = null;
        for (int i = stacks.Count - 1; i >= 0 && stack == null; i--) if (stacks[i].def.id == id) stack = stacks[i];
        if (stack == null)
        {
            var def = ItemDatabase.Get(id);
            message = "No " + (def != null ? def.name : id) + " left";
            return false;
        }
        if (!ItemEffects.Apply(stack.def, health, stamina, mana, out message)) return false;
        stack.count--;
        if (stack.count <= 0) stacks.Remove(stack);
        OnChanged?.Invoke();
        return true;
    }

    /// <summary>Removes every item (admin panel).</summary>
    public static void Clear()
    {
        stacks.Clear();
        OnChanged?.Invoke();
    }

    public static void ResetToStartingSet()
    {
        stacks.Clear();
        Add(ItemDatabase.HealingDraught, 3);
        Add(ItemDatabase.StaminaTonic, 2);
        Add(ItemDatabase.ManaPotion, 2);
        Add(ItemDatabase.TravelRations, 2);
        Add(ItemDatabase.LanternOil, 1);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        OnChanged = null;
        ResetToStartingSet();
    }
}
