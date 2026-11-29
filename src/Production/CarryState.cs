using System;
using System.Collections.Generic;
using System.Linq;
using Gecko.Economy;

namespace Gecko.Production;

/// <summary>
/// What someone is carrying.
/// - <b>Hands:</b> one item type at a time (<see cref="Type"/> x <see cref="Count"/>), or up to 2 duffel bags.
/// - <b>Back:</b> one duffel bag slung on your back (<see cref="BackBag"/>), worn even while your hands carry items.
/// So the most cash you can carry is 3 bags: one on your back and one in each hand.
/// </summary>
public sealed class CarryState
{
    public const int MaxHandBags = 2;
    public const int MaxBags = 1 + MaxHandBags;

    private readonly List<int> _handBags = [];

    /// <summary>What the hands hold (DuffelBag when carrying bags in hand), or null.</summary>
    public ItemType? Type { get; private set; }

    /// <summary>How many of <see cref="Type"/> the hands hold.</summary>
    public int Count { get; private set; }

    /// <summary>Hands are empty (a bag on your back doesn't count).</summary>
    public bool IsEmpty => Count == 0;

    /// <summary>Cash in the bag slung on your back, or null if there's none.</summary>
    public int? BackBag { get; private set; }

    /// <summary>Cash in every bag carried: back bag first, then hand bags.</summary>
    public IReadOnlyList<int> BagCash => (BackBag is { } back ? new[] { back } : []).Concat(_handBags).ToList();

    public int BagCount => (BackBag != null ? 1 : 0) + _handBags.Count;
    public int TotalBagCash => (BackBag ?? 0) + _handBags.Sum();

    /// <summary>Carrying all 3 bags: no sprinting, jumping or (later) shooting.</summary>
    public bool IsEncumbered => BagCount >= MaxBags;

    /// <summary>Room for one more whole bag (back slot, or hands if they're free for bags).</summary>
    public bool CanTakeBag => BackBag == null || HandsFreeForBags && _handBags.Count < MaxHandBags;

    private bool HandsFreeForBags => IsEmpty || Type == ItemType.DuffelBag;

    public event Action? Changed;

    /// <summary>Room in the hands for this item type (duffel bags: see <see cref="CanTakeBag"/>).</summary>
    public int RoomFor(ItemType type)
    {
        if (type == ItemType.DuffelBag)
            return CanTakeBag ? 1 : 0;
        if (IsEmpty)
            return Items.Get(type).MaxCarry;
        return Type == type ? Items.Get(type).MaxCarry - Count : 0;
    }

    /// <summary>Adds items to the hands. Duffel bags can't be added this way: use <see cref="AddBag"/> / <see cref="AddCashToBags"/>.</summary>
    public int Add(ItemType type, int amount)
    {
        if (type == ItemType.DuffelBag)
            return 0;
        int added = Math.Min(amount, RoomFor(type));
        if (added <= 0)
            return 0;
        Type = type;
        Count += added;
        Changed?.Invoke();
        return added;
    }

    /// <summary>Removes items (or hand bags) from the hands.</summary>
    public int Remove(int amount)
    {
        int removed = Math.Min(amount, Count);
        if (removed <= 0)
            return 0;
        if (Type == ItemType.DuffelBag)
            _handBags.RemoveRange(_handBags.Count - removed, removed);
        Count -= removed;
        if (Count == 0)
            Type = null;
        Changed?.Invoke();
        return removed;
    }

    /// <summary>Drops everything: hands and the back bag.</summary>
    public void Clear()
    {
        _handBags.Clear();
        Type = null;
        Count = 0;
        BackBag = null;
        Changed?.Invoke();
    }

    /// <summary>
    /// Puts cash into bags: tops up carried bags, then slings a new bag on your back (even with items in hand),
    /// then new bags in hand (only if the hands are free). Returns the amount added.
    /// </summary>
    public int AddCashToBags(int amount)
    {
        if (amount <= 0)
            return 0;
        int added = 0;

        if (BackBag is { } back && added < amount)
        {
            int put = Math.Min(Money.BagCapacity - back, amount - added);
            BackBag = back + put;
            added += put;
        }
        for (int i = 0; i < _handBags.Count && added < amount; i++)
        {
            int put = Math.Min(Money.BagCapacity - _handBags[i], amount - added);
            _handBags[i] += put;
            added += put;
        }
        if (BackBag == null && added < amount)
        {
            int put = Math.Min(Money.BagCapacity, amount - added);
            BackBag = put;
            added += put;
        }
        while (added < amount && HandsFreeForBags && _handBags.Count < MaxHandBags)
        {
            int put = Math.Min(Money.BagCapacity, amount - added);
            _handBags.Add(put);
            Type = ItemType.DuffelBag;
            Count = _handBags.Count;
            added += put;
        }
        if (added > 0)
            Changed?.Invoke();
        return added;
    }

    /// <summary>How much more cash could go into bags right now (top-ups plus new bags).</summary>
    public int AddCashToBagsRoom()
    {
        int room = BackBag is { } back ? Money.BagCapacity - back : Money.BagCapacity;
        room += _handBags.Sum(b => Money.BagCapacity - b);
        if (HandsFreeForBags)
            room += (MaxHandBags - _handBags.Count) * Money.BagCapacity;
        return room;
    }

    /// <summary>Picks up one whole duffel bag (trunk, ground): back slot first, then hands. False if there's no room.</summary>
    public bool AddBag(int cash)
    {
        if (BackBag == null)
        {
            BackBag = cash;
        }
        else if (HandsFreeForBags && _handBags.Count < MaxHandBags)
        {
            _handBags.Add(cash);
            Type = ItemType.DuffelBag;
            Count = _handBags.Count;
        }
        else
        {
            return false;
        }
        Changed?.Invoke();
        return true;
    }

    /// <summary>Takes the bag off your back (leaves your hands alone). Returns its cash, or null if none.</summary>
    public int? TakeBackBag()
    {
        if (BackBag is not { } back)
            return null;
        BackBag = null;
        Changed?.Invoke();
        return back;
    }

    /// <summary>Puts down one duffel bag (hand bags first, then the back bag). Returns its cash, or null if none.</summary>
    public int? TakeBag()
    {
        if (Type == ItemType.DuffelBag && _handBags.Count > 0)
        {
            int cash = _handBags[^1];
            Remove(1);
            return cash;
        }
        if (BackBag is { } back)
        {
            BackBag = null;
            Changed?.Invoke();
            return back;
        }
        return null;
    }
}
