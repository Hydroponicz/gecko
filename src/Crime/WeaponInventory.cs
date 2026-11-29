using System;
using System.Collections.Generic;
using System.Linq;
using Gecko.Production;

namespace Gecko.Crime;

/// <summary>
/// Weapons a person owns (holstered on the body, separate from what's in their hands) and which one is drawn.
/// A weapon can only be drawn with enough free hands: one-handed needs 1, two-handed needs 2.
/// </summary>
public sealed class WeaponInventory
{
    private readonly List<OwnedWeapon> _weapons = [];

    public IReadOnlyList<OwnedWeapon> Weapons => _weapons;

    /// <summary>The drawn weapon, or null when holstered.</summary>
    public OwnedWeapon? Drawn { get; private set; }

    public event Action? Changed;

    public bool Owns(WeaponType type) => _weapons.Any(w => w.Def.Type == type);

    public void Add(OwnedWeapon weapon)
    {
        if (Owns(weapon.Def.Type))
            return; // one of each for now
        _weapons.Add(weapon);
        Changed?.Invoke();
    }

    /// <summary>Hands in use: each hand-carried bag uses one; 1-2 items use one hand, more use both. A back bag uses none.</summary>
    public static int HandsInUse(CarryState carry)
    {
        if (carry.IsEmpty)
            return 0;
        if (carry.Type == ItemType.DuffelBag)
            return carry.Count;
        return carry.Count <= 2 ? 1 : 2;
    }

    public static bool CanUse(WeaponDef def, CarryState carry) => 2 - HandsInUse(carry) >= (def.TwoHanded ? 2 : 1);

    /// <summary>Draws the next usable weapon (or holsters after the last one). Direction +1 / -1.</summary>
    public void Cycle(int direction, CarryState carry)
    {
        var usable = _weapons.Where(w => CanUse(w.Def, carry)).ToList();
        if (usable.Count == 0)
        {
            Holster();
            return;
        }
        // Positions: -1 = holstered, 0..n-1 = weapons.
        int current = Drawn == null ? -1 : usable.IndexOf(Drawn);
        int next = current + direction;
        if (next >= usable.Count)
            next = -1;
        else if (next < -1)
            next = usable.Count - 1;
        Drawn = next < 0 ? null : usable[next];
        Changed?.Invoke();
    }

    public void Holster()
    {
        if (Drawn == null)
            return;
        Drawn = null;
        Changed?.Invoke();
    }

    /// <summary>Picking up more than your free hands allow puts the weapon away.</summary>
    public void CheckHands(CarryState carry)
    {
        if (Drawn != null && !CanUse(Drawn.Def, carry))
            Holster();
    }
}
