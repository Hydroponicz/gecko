using System;
using System.Collections.Generic;
using System.Linq;

namespace Gecko.Crime;

public enum DrugType
{
    Marijuana,
    Cocaine,
}

/// <summary>
/// Drug data. Everything is bought and sold by the gram; 1 g of anything takes the same pocket space.
/// Prices are placeholders: thin margins compared to your own production later.
/// </summary>
public sealed record DrugDef(DrugType Type, string Name, int BatchGrams, int BatchPrice, int StreetPricePerGram)
{
    public static readonly DrugDef Marijuana = new(DrugType.Marijuana, "marijuana", 20, 120, 10);
    public static readonly DrugDef Cocaine = new(DrugType.Cocaine, "cocaine", 10, 400, 60);
    public static readonly IReadOnlyList<DrugDef> All = [Marijuana, Cocaine];

    public static DrugDef Get(DrugType type) => type == DrugType.Cocaine ? Cocaine : Marijuana;
}

/// <summary>Your pockets: grams of each drug, separate from your hands and bags.</summary>
public sealed class Pockets
{
    public const int CapacityGrams = 40;

    private readonly Dictionary<DrugType, int> _grams = new();

    public event Action? Changed;

    public int Grams(DrugType type) => _grams.GetValueOrDefault(type);
    public int TotalGrams => _grams.Values.Sum();
    public int Room => CapacityGrams - TotalGrams;
    public bool IsEmpty => TotalGrams == 0;

    public int Add(DrugType type, int grams)
    {
        int added = Math.Min(grams, Room);
        if (added <= 0)
            return 0;
        _grams[type] = Grams(type) + added;
        Changed?.Invoke();
        return added;
    }

    public bool Take(DrugType type, int grams)
    {
        if (Grams(type) < grams)
            return false;
        _grams[type] -= grams;
        Changed?.Invoke();
        return true;
    }

    public string Summary() => string.Join(", ",
        DrugDef.All.Where(d => Grams(d.Type) > 0).Select(d => $"{Grams(d.Type)} g {d.Name}"));
}
