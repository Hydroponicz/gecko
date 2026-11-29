using System;
using System.Collections.Generic;
using System.Linq;
using Gecko.Production;

namespace Gecko.Vehicles;

/// <summary>
/// A vehicle's trunk: general storage measured in "space", holding any mix of things.
/// Most items take 1, a duffel bag 4.
/// Built as a general container so weapons can be stored here later.
/// </summary>
public sealed class CargoState(int capacity)
{
    private readonly Dictionary<ItemType, int> _items = new();
    private readonly List<int> _bags = [];

    public int Capacity { get; } = capacity;
    public IReadOnlyDictionary<ItemType, int> Items => _items;
    public IReadOnlyList<int> Bags => _bags;
    public int BagCash => _bags.Sum();

    public event Action? Changed;

    /// <summary>Space one of these takes in a trunk. A duffel bag is bulky: 4 bricks' worth.</summary>
    public static int SpaceOf(ItemType type) => type == ItemType.DuffelBag ? 4 : 1;

    public int SpaceUsed => _items.Sum(kv => kv.Value * SpaceOf(kv.Key)) + _bags.Count * SpaceOf(ItemType.DuffelBag);
    public int RoomFor(ItemType type) => (Capacity - SpaceUsed) / SpaceOf(type);

    /// <summary>
    /// Puts carried things into the trunk: what's in your hands, or (hands empty) the bag on your back.
    /// Returns how many moved.
    /// </summary>
    public int LoadFrom(CarryState carry, int amount)
    {
        var type = carry.Type ?? (carry.BackBag != null ? ItemType.DuffelBag : (ItemType?)null);
        if (type is not { } t)
            return 0;
        if (t == ItemType.DuffelBag)
        {
            // Bags in hand (or, with empty hands, the one on your back).
            int moved = 0;
            while (moved < amount && RoomFor(ItemType.DuffelBag) > 0
                   && (carry.Type == ItemType.DuffelBag || carry.IsEmpty) && carry.TakeBag() is { } cash)
            {
                _bags.Add(cash);
                moved++;
            }
            if (moved > 0)
                Changed?.Invoke();
            return moved;
        }
        int count = Math.Min(Math.Min(amount, carry.Count), RoomFor(t));
        if (count <= 0)
            return 0;
        carry.Remove(count);
        _items[t] = _items.GetValueOrDefault(t) + count;
        Changed?.Invoke();
        return count;
    }

    /// <summary>Puts the bag slung on your back into the trunk (hands can stay full). Returns 1 if it moved.</summary>
    public int LoadBackBag(CarryState carry)
    {
        if (carry.BackBag is not { } cash || RoomFor(ItemType.DuffelBag) <= 0)
            return 0;
        // Take it off the back specifically: temporarily empty-handed bags come first in TakeBag,
        // so read the back slot directly.
        carry.TakeBackBag();
        _bags.Add(cash);
        Changed?.Invoke();
        return 1;
    }

    /// <summary>How much cash could still go into the trunk as new duffel bags.</summary>
    public int CashRoom => RoomFor(ItemType.DuffelBag) * Gecko.Economy.Money.BagCapacity;

    /// <summary>Puts cash into the trunk as new duffel bags (up to $10,000 each). Returns the amount stored.</summary>
    public int AddCash(int amount)
    {
        int added = 0;
        while (added < amount && RoomFor(ItemType.DuffelBag) > 0)
        {
            int bag = Math.Min(Gecko.Economy.Money.BagCapacity, amount - added);
            _bags.Add(bag);
            added += bag;
        }
        if (added > 0)
            Changed?.Invoke();
        return added;
    }

    /// <summary>Removes items for a sale (no hands involved). Returns how many were removed.</summary>
    public int TakeItems(ItemType type, int amount)
    {
        int taken = Math.Min(amount, _items.GetValueOrDefault(type));
        if (taken <= 0)
            return 0;
        _items[type] -= taken;
        if (_items[type] == 0)
            _items.Remove(type);
        Changed?.Invoke();
        return taken;
    }

    /// <summary>Takes items (or bags) out into someone's hands. Returns how many moved.</summary>
    public int UnloadTo(CarryState carry, ItemType type, int amount)
    {
        int moved = 0;
        if (type == ItemType.DuffelBag)
        {
            while (moved < amount && _bags.Count > 0 && carry.AddBag(_bags[^1]))
            {
                _bags.RemoveAt(_bags.Count - 1);
                moved++;
            }
        }
        else
        {
            moved = carry.Add(type, Math.Min(amount, _items.GetValueOrDefault(type)));
            if (moved > 0)
            {
                _items[type] -= moved;
                if (_items[type] == 0)
                    _items.Remove(type);
            }
        }
        if (moved > 0)
            Changed?.Invoke();
        return moved;
    }
}
