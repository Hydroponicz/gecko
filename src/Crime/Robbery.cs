using System;

namespace Gecko.Crime;

/// <summary>Per store type: how much is in the register and how brave the clerks are. Placeholders.</summary>
public sealed record StoreProfile(string Name, int MinCash, int MaxCash, int MinNerve, int MaxNerve)
{
    public static readonly StoreProfile Bodega = new("Bodega", 300, 800, 1, 6);
    public static readonly StoreProfile GasStation = new("Gas Station", 400, 1_000, 3, 9);
    public static readonly StoreProfile FastFood = new("Fast Food", 600, 1_500, 2, 7);
}

public enum RobberyPhase
{
    None,       // nothing happening
    Complying,  // clerk is emptying the register into a bag
    Refused,    // clerk won't cooperate: hit them, kill them, or leave
    SelfServe,  // clerk is out of action: you empty the register yourself (same speed)
    Finished,   // you took the bag (or left): the store will close for a while
}

public enum ClerkCondition
{
    Fine,
    Hurt,
    KnockedOut,
    Dead,
}

/// <summary>
/// One hold-up, start to finish. Plain C#: the store node shows it, this decides it.
/// Heat amounts are returned so the caller can apply the registered-gun multiplier.
/// </summary>
public sealed class RobberyState(StoreProfile profile, Random? random = null)
{
    public const float SecondsToEmpty = 12f;  // whoever empties it, clerk or you
    public const float HeatHoldUp = 10f, HeatHit = 8f, HeatKill = 35f, HeatWitnessReport = 25f;
    public const int IntimidationPerHit = 3;
    public const int HitsToKnockOut = 3;

    private readonly Random _random = random ?? new Random();

    public StoreProfile Profile { get; } = profile;
    public RobberyPhase Phase { get; private set; }
    public ClerkCondition Clerk { get; private set; } = ClerkCondition.Fine;
    public int ClerkNerve { get; private set; }
    public int RegisterTotal { get; private set; }
    public float Bagged { get; private set; }
    public int Hits { get; private set; }
    public int BonusIntimidation => Hits * IntimidationPerHit;
    public bool RegisterEmpty => Bagged >= RegisterTotal;

    /// <summary>Starts a hold-up with a weapon of this intimidation. Returns the heat it caused.</summary>
    public float HoldUp(int intimidation)
    {
        if (Phase != RobberyPhase.None)
            return 0f;
        ClerkNerve = _random.Next(Profile.MinNerve, Profile.MaxNerve + 1);
        RegisterTotal = _random.Next(Profile.MinCash, Profile.MaxCash + 1);
        Phase = intimidation >= ClerkNerve ? RobberyPhase.Complying : RobberyPhase.Refused;
        return HeatHoldUp;
    }

    /// <summary>Hit the clerk: they get more scared (or knocked out on the third hit). Returns heat.</summary>
    public float Hit(int intimidation)
    {
        if (Phase is not (RobberyPhase.Refused or RobberyPhase.Complying) || Clerk is ClerkCondition.KnockedOut or ClerkCondition.Dead)
            return 0f;
        Hits++;
        if (Hits >= HitsToKnockOut)
        {
            Clerk = ClerkCondition.KnockedOut;
            Phase = RobberyPhase.SelfServe;
        }
        else
        {
            Clerk = ClerkCondition.Hurt;
            if (intimidation + BonusIntimidation >= ClerkNerve)
                Phase = RobberyPhase.Complying;
        }
        return HeatHit;
    }

    /// <summary>Kill the clerk; you empty the register yourself. Returns heat.</summary>
    public float Kill()
    {
        if (Phase is not (RobberyPhase.Refused or RobberyPhase.Complying or RobberyPhase.SelfServe) || Clerk == ClerkCondition.Dead)
            return 0f;
        Clerk = ClerkCondition.Dead;
        Phase = RobberyPhase.SelfServe;
        return HeatKill;
    }

    /// <summary>Money moves from the register into the bag while someone is emptying it.</summary>
    /// <param name="playerAtRegister">For self-serve: you must be at the counter.</param>
    public void Tick(float seconds, bool playerAtRegister)
    {
        bool emptying = Phase == RobberyPhase.Complying || (Phase == RobberyPhase.SelfServe && playerAtRegister);
        if (!emptying)
            return;
        Bagged = Math.Min(RegisterTotal, Bagged + RegisterTotal / SecondsToEmpty * seconds);
    }

    /// <summary>Take the bag and go. Returns the cash (whole dollars).</summary>
    public int TakeBag()
    {
        if (Phase is RobberyPhase.None or RobberyPhase.Finished)
            return 0;
        Phase = RobberyPhase.Finished;
        return (int)Bagged;
    }

    /// <summary>Leaving without the bag: nothing gained, but it still happened.</summary>
    public void Abandon()
    {
        if (Phase != RobberyPhase.None)
            Phase = RobberyPhase.Finished;
    }
}
