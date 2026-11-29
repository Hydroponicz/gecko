using System.Collections.Generic;
using System.Linq;

namespace Gecko.Crime;

public enum WeaponType
{
    BowieKnife,
    BaseballBat,
    Pistol,
    PumpShotgun,
    HuntingRifle,
}

/// <summary>
/// Static weapon data. <see cref="Intimidation"/> is how scary it is (vs a clerk's nerve).
/// Firearms can't fire until combat exists, but they intimidate already.
/// </summary>
public sealed record WeaponDef(
    WeaponType Type,
    string Name,
    int Intimidation,
    bool TwoHanded,
    bool Firearm,
    int LegitPrice,
    bool NeedsLicense = false)
{
    /// <summary>The black market charges double, but its guns are unregistered (less heat when used).</summary>
    public int BlackMarketPrice => LegitPrice * 2;
}

public static class Weapons
{
    /// <summary>Using a registered (legit-bought) gun builds this much more heat.</summary>
    public const float RegisteredHeatMultiplier = 3f;

    private static readonly Dictionary<WeaponType, WeaponDef> Defs = new()
    {
        [WeaponType.BowieKnife] = new(WeaponType.BowieKnife, "Bowie Knife", 5, TwoHanded: false, Firearm: false, LegitPrice: 40),
        [WeaponType.BaseballBat] = new(WeaponType.BaseballBat, "Baseball Bat", 3, TwoHanded: true, Firearm: false, LegitPrice: 30),
        [WeaponType.Pistol] = new(WeaponType.Pistol, "Pistol", 7, TwoHanded: false, Firearm: true, LegitPrice: 400),
        [WeaponType.PumpShotgun] = new(WeaponType.PumpShotgun, "Pump Shotgun", 9, TwoHanded: true, Firearm: true, LegitPrice: 600),
        [WeaponType.HuntingRifle] = new(WeaponType.HuntingRifle, "Hunting Rifle", 6, TwoHanded: true, Firearm: true, LegitPrice: 700),
    };

    public static WeaponDef Get(WeaponType type) => Defs[type];
    public static IEnumerable<WeaponDef> All => Defs.Values;
    public static IEnumerable<WeaponDef> Melee => Defs.Values.Where(d => !d.Firearm);
    public static IEnumerable<WeaponDef> Guns => Defs.Values.Where(d => d.Firearm);
}

/// <summary>A weapon you own. Registered = bought legally (traceable, 3x heat when used).</summary>
public sealed record OwnedWeapon(WeaponDef Def, bool Registered)
{
    public string Label => Def.Firearm ? $"{Def.Name} ({(Registered ? "registered" : "unregistered")})" : Def.Name;
}
