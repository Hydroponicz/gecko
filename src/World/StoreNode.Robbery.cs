using System;
using System.Collections.Generic;
using System.Linq;
using Gecko.Actors;
using Gecko.Core;
using Gecko.Crime;
using Gecko.Economy;
using Gecko.Production;
using Gecko.UI;
using Godot;

namespace Gecko.World;

/// <summary>
/// Holding up a store: intimidation vs the clerk's nerve, hit / kill, the register emptying over time,
/// witnesses who may run for the police, and the store closing for 1-3 game days afterwards.
/// </summary>
public partial class StoreNode
{
    private const float LeaveDistance = 14f;       // walking this far away ends the robbery / lets the store close
    private const float RegisterReach = 1.6f;      // must stand this close to empty the register yourself
    private const float WitnessCheckSeconds = 4f;  // staying longer = more chances a witness bolts

    private readonly Random _random = new();
    private RobberyState? _robbery;
    private readonly List<WitnessView> _witnesses = [];
    private readonly List<PedestrianView> _customers = [];

    /// <summary>Open, not being robbed, and not too crowded: pedestrians may come in.</summary>
    public bool AcceptsCustomers => !IsClosed && (_robbery == null || _robbery.Phase == RobberyPhase.None) && _customers.Count < 3;

    public void AddCustomer(PedestrianView customer)
    {
        if (!_customers.Contains(customer))
            _customers.Add(customer);
    }

    public void RemoveCustomer(PedestrianView customer) => _customers.Remove(customer);

    /// <summary>A spot in the shopping area (in front of the counter).</summary>
    public Vector3 RandomBrowseSpot() =>
        ToGlobal(new Vector3((float)(_random.NextDouble() * 7 - 3.5), 0f, (float)(_random.NextDouble() * 3 - 1)));
    private float _witnessTimer;
    private bool _closing;
    private Node3D _barrier = null!;

    public bool IsRobbable => Kind is StoreKind.Bodega or StoreKind.GasStation or StoreKind.FastFood;

    /// <summary>Game minute when the store reopens after a robbery (0 = open).</summary>
    public double ClosedUntil { get; private set; }
    public bool IsClosed => ClockNode.Clock.TotalMinutes < ClosedUntil;

    private StoreProfile Profile => Kind switch
    {
        StoreKind.GasStation => StoreProfile.GasStation,
        StoreKind.FastFood => StoreProfile.FastFood,
        _ => StoreProfile.Bodega,
    };

    private void SetupRobbery()
    {
        // CLOSED barrier across the doorway, shown while the store is closed.
        _barrier = new StaticBody3D { Position = new Vector3(0f, 1.1f, Depth / 2f + 0.05f), Visible = false };
        _barrier.AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(DoorWidth, 2.2f, 0.1f) },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.45f, 0.1f, 0.1f) },
        });
        _barrier.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(DoorWidth, 2.2f, 0.1f) } });
        _barrier.AddChild(new Label3D
        {
            Text = "CLOSED",
            FontSize = 64,
            OutlineSize = 10,
            PixelSize = 0.008f,
            Position = new Vector3(0f, 0.2f, 0.08f),
        });
        AddChild(_barrier);
        SetBarrier(false);
    }

    public override void _Process(double delta)
    {
        if (!IsRobbable)
            return;
        float dt = (float)delta;
        var player = GetTree().GetFirstNodeInGroup(Player.Group) as Player;
        float playerDistance = player != null ? player.GlobalPosition.DistanceTo(GlobalPosition) : 999f;

        // Reopen after the closure, with a new clerk.
        if (!IsClosed && _barrier.Visible)
        {
            SetBarrier(false);
            _clerk.Visible = true;
            _clerk.SetPose(ClerkPose.Normal);
        }

        if (_robbery != null)
        {
            bool atRegister = player != null && player.GlobalPosition.DistanceTo(ToGlobal(RegisterFront)) < RegisterReach;
            _robbery.Tick(dt, atRegister);
            UpdateClerkPose();
            TickWitnesses(dt);

            // Walking away ends it (without the bag if you didn't take it).
            if (_robbery.Phase != RobberyPhase.Finished && playerDistance > LeaveDistance)
            {
                _robbery.Abandon();
                GameHud.Instance.Notify($"You left the {DisplayName} without the money.");
            }
            if (_robbery.Phase == RobberyPhase.Finished)
                _closing = true;
        }

        // Close once you're gone, for 1-3 game days.
        if (_closing && playerDistance > LeaveDistance)
        {
            _closing = false;
            _robbery = null;
            ClosedUntil = ClockNode.Clock.TotalMinutes + _random.Next(1, 4) * GameClock.MinutesPerDay;
            SetBarrier(true);
            _clerk.Visible = false;
            foreach (var witness in _witnesses.Where(IsInstanceValid))
                witness.QueueFree();
            _witnesses.Clear();
        }
    }

    public string ClerkStatus()
    {
        if (!IsRobbable)
            return Kind == StoreKind.GunShop ? "Guns for sale - clean money only" : "Bats and knives for sale";
        if (_robbery == null)
            return $"Register: maybe {Money.Format(Profile.MinCash)}-{Money.Format(Profile.MaxCash)}";
        return _robbery.Phase switch
        {
            RobberyPhase.Complying => $"Emptying the register: {Money.Format((int)_robbery.Bagged)} of {Money.Format(_robbery.RegisterTotal)}",
            RobberyPhase.Refused => "\"Get out of my store!\"",
            RobberyPhase.SelfServe => $"Empty it yourself at the counter: {Money.Format((int)_robbery.Bagged)} of {Money.Format(_robbery.RegisterTotal)}",
            _ => "",
        };
    }

    private IReadOnlyList<InteractOption> RobberyOptions(Interactor who)
    {
        var options = new List<InteractOption>();
        if (GetTree().GetFirstNodeInGroup(Player.Group) is not Player player || IsClosed)
            return options;
        var weapon = player.Weapons.Drawn;
        int intimidation = weapon?.Def.Intimidation ?? 0;

        if (_robbery == null || _robbery.Phase == RobberyPhase.None)
        {
            options.Add(new InteractOption("Hold up the store", weapon != null,
                weapon == null ? "draw a weapon first (wheel / D-pad left-right)" : $"{weapon.Def.Name}: intimidation {intimidation}",
                _ => StartHoldUp(player)));
            return options;
        }

        var robbery = _robbery;
        if (robbery.Phase is RobberyPhase.Complying or RobberyPhase.SelfServe)
        {
            options.Add(new InteractOption("Take the bag", robbery.Bagged >= 1f,
                $"{Money.Format((int)robbery.Bagged)} so far" + (robbery.RegisterEmpty ? " (register empty)" : ""),
                _ => TakeBag(player, who)));
        }
        if (robbery.Phase is RobberyPhase.Refused or RobberyPhase.Complying
            && robbery.Clerk is not (ClerkCondition.KnockedOut or ClerkCondition.Dead))
        {
            options.Add(new InteractOption("Hit them", weapon != null, weapon == null ? "draw a weapon" : "more scared, more heat",
                _ =>
                {
                    AddHeat(robbery.Hit(intimidation), player, "assault");
                    WitnessesReact(0.25f);
                    GameHud.Instance.Notify(robbery.Clerk == ClerkCondition.KnockedOut ? "The clerk is out cold. Empty the register yourself."
                        : robbery.Phase == RobberyPhase.Complying ? "\"Okay, okay! Take it!\"" : "\"You're crazy!\"");
                    return 1;
                }));
        }
        if (robbery.Phase is RobberyPhase.Refused or RobberyPhase.Complying or RobberyPhase.SelfServe
            && robbery.Clerk != ClerkCondition.Dead)
        {
            options.Add(new InteractOption("Kill them", weapon != null, weapon == null ? "draw a weapon" : "a lot of heat; witnesses will run",
                _ =>
                {
                    AddHeat(robbery.Kill(), player, "murder");
                    WitnessesReact(0.6f);
                    GameHud.Instance.Notify("Empty the register yourself at the counter.");
                    return 1;
                }));
        }
        if (robbery.Phase == RobberyPhase.Refused)
        {
            options.Add(new InteractOption("Leave it", true, "walk away empty-handed", _ =>
            {
                robbery.Abandon();
                return 1;
            }));
        }
        return options;
    }

    private int StartHoldUp(Player player)
    {
        if (player.Weapons.Drawn is not { } weapon)
            return 0;
        _robbery = new RobberyState(Profile);
        AddHeat(_robbery.HoldUp(weapon.Def.Intimidation), player, "robbery");
        GameHud.Instance.Notify(_robbery.Phase == RobberyPhase.Complying
            ? "\"Don't shoot! Here, take it!\" The clerk starts emptying the register."
            : "\"Get out of my store!\" The clerk isn't scared of you.");

        // Whoever happens to be in the store becomes a witness.
        foreach (var customer in _customers.ToList())
        {
            if (!IsInstanceValid(customer))
                continue;
            var at = ToLocal(customer.GlobalPosition);
            customer.BecomeWitness(this);
            SpawnWitness(at).Panic(3f + (float)_random.NextDouble() * 2f);
        }
        _witnessTimer = 0f;
        return 1;
    }

    private int TakeBag(Player player, Interactor who)
    {
        if (_robbery == null)
            return 0;
        int cash = _robbery.TakeBag();
        if (cash <= 0)
            return 0;
        int leftover = Payment.Pay(cash, who.Wallet, who.Carry, null);
        if (leftover > 0)
            DroppedBag.Drop(this, player.GlobalPosition, leftover);
        GameHud.Instance.Notify($"You got away with {Money.Format(cash)}. Get out before the cops show up.");
        return 1;
    }

    /// <summary>Heat from this robbery: 3x if the gun you're holding is registered to you.</summary>
    private static void AddHeat(float amount, Player player, string reason)
    {
        if (player.Weapons.Drawn is { Registered: true, Def.Firearm: true })
            amount *= Weapons.RegisteredHeatMultiplier;
        Heat.Current.Add(amount, reason);
    }

    private void UpdateClerkPose()
    {
        if (_robbery == null)
            return;
        _clerk.SetPose(_robbery.Clerk switch
        {
            ClerkCondition.Dead => ClerkPose.Dead,
            ClerkCondition.KnockedOut => ClerkPose.Down,
            ClerkCondition.Hurt when _robbery.Phase != RobberyPhase.Complying => ClerkPose.Hurt,
            _ => _robbery.Phase == RobberyPhase.Complying ? ClerkPose.HandsUp : ClerkPose.Normal,
        });
    }

    // ---- Witnesses ----

    private WitnessView SpawnWitness(Vector3 spot)
    {
        var witness = new WitnessView(this, nerve: _random.Next(1, 9)) { Position = spot };
        AddChild(witness);
        _witnesses.Add(witness);
        return witness;
    }

    /// <summary>Cowering witnesses may still bolt (violence, or you lowering your weapon).</summary>
    private void WitnessesReact(float chance)
    {
        foreach (var witness in _witnesses.Where(w => IsInstanceValid(w) && w.State == WitnessState.Cowering))
        {
            if (_random.NextDouble() < chance)
                witness.Flee();
        }
    }

    private void TickWitnesses(float dt)
    {
        _witnessTimer += dt;
        if (_witnessTimer < WitnessCheckSeconds || _robbery is not { Phase: not RobberyPhase.Finished })
            return;
        _witnessTimer = 0f;
        // The longer you stay the likelier someone runs - much likelier if you've put your weapon away.
        foreach (var witness in _witnesses.Where(w => IsInstanceValid(w) && w.State == WitnessState.Cowering))
        {
            if (_random.NextDouble() < (witness.IsCoweringButUnimpressed ? 0.35f : 0.04f))
                witness.Flee();
        }
    }

    /// <summary>Where witnesses run: out through the door and down the street.</summary>
    public Vector3 DoorOutside => ToGlobal(new Vector3(0f, 0f, Depth / 2f + 1.5f));
    public Vector3 DoorInside => ToGlobal(new Vector3(0f, 0f, Depth / 2f - 1.0f));
    public Vector3 EscapePoint => ToGlobal(new Vector3(0f, 0f, Depth / 2f + 16f));

    /// <summary>A witness got away: police are called (step 7 will send them).</summary>
    public void WitnessReported()
    {
        Heat.Current.Add(RobberyState.HeatWitnessReport, "witness");
        PoliceCalled = true;
        GameHud.Instance.Notify($"A witness ran from the {DisplayName} and called the police!");
    }

    /// <summary>Set when a witness reported a robbery here (police response comes in step 7).</summary>
    public bool PoliceCalled { get; private set; }

    private void SetBarrier(bool closed)
    {
        _barrier.Visible = closed;
        foreach (var shape in _barrier.GetChildren().OfType<CollisionShape3D>())
            shape.SetDeferred(CollisionShape3D.PropertyName.Disabled, !closed);
    }

    /// <summary>Debug: reopen right away.</summary>
    public void ReopenNow()
    {
        ClosedUntil = 0;
        _robbery = null;
        _closing = false;
    }
}
