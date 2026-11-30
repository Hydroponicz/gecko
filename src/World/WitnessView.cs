using System.Collections.Generic;
using Gecko.Actors;
using Gecko.AI;
using Gecko.Production;
using Gecko.UI;
using Godot;

namespace Gecko.World;

public enum WitnessState
{
    Browsing,  // in the store, minding their business
    Panicked,  // the hold-up just started: frozen, hands up, deciding what to do (3-5 s)
    Cowering,  // told to stay down, and scared enough to obey
    Fleeing,   // running for the door to call the police
    Gone,      // made it out
}

/// <summary>
/// A customer in a store during a robbery. They may bolt for the door and call the police;
/// target them with a weapon drawn and tell them to stay down (needs enough intimidation).
/// Follows the NPC never-stuck rules (watchdog) while running.
/// </summary>
public partial class WitnessView : AnimatableBody3D, IInteractable
{
    private const float RunSpeed = 4.5f;
    private const float LeaveDistance = 30f;

    private readonly StoreNode _store;
    private readonly int _nerve;
    private StandardMaterial3D _material = null!;
    private Node3D _body = null!;
    private int _waypoint;
    private readonly StuckWatchdog _watchdog = new(StuckWatchdog.DefaultTimeoutSeconds);
    private float _bestDistance = float.MaxValue;

    public WitnessView(StoreNode store, int nerve)
    {
        _store = store;
        _nerve = nerve;
    }

    public WitnessView()
    {
        _store = null!;
    }

    public WitnessState State { get; private set; } = WitnessState.Browsing;
    private float _panicTimer;
    private Node3D? _hands;

    /// <summary>
    /// The hold-up started: freeze in panic for 3-5 s, then cower if the robber's weapon is scary enough
    /// (intimidation >= nerve), otherwise run for it. "Stay down!" decides it early.
    /// </summary>
    public void Panic(float seconds)
    {
        if (State != WitnessState.Browsing)
            return;
        State = WitnessState.Panicked;
        _panicTimer = seconds;
        _hands ??= MakeHands();
        _hands.Visible = true;
    }

    private Node3D MakeHands()
    {
        var hands = new Node3D();
        foreach (float x in new[] { -0.28f, 0.28f })
        {
            hands.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.09f, 0.4f, 0.09f) },
                MaterialOverride = _material,
                Position = new Vector3(x, 1.8f, 0f),
            });
        }
        _body.AddChild(hands);
        return hands;
    }

    /// <summary>Scared enough of the player's drawn weapon to obey?</summary>
    private bool Intimidated()
    {
        var weapon = (GetTree().GetFirstNodeInGroup(Player.Group) as Player)?.Weapons.Drawn;
        return weapon != null && weapon.Def.Intimidation >= _nerve;
    }

    private void Cower()
    {
        State = WitnessState.Cowering;
        if (_hands != null)
            _hands.Visible = false;
        _body.Scale = new Vector3(1f, 0.55f, 1f); // crouched on the floor
    }

    /// <summary>While cowering: if the robber puts their weapon away, this one may chance it.</summary>
    public bool IsCoweringButUnimpressed => State == WitnessState.Cowering && !Intimidated();

    public Vector3 InteractPosition => GlobalPosition + Vector3.Up * 1.0f;
    public float InteractRadius => 0.3f;
    public bool IsAvailable => IsInstanceValid(this) && State is WitnessState.Browsing or WitnessState.Panicked or WitnessState.Fleeing or WitnessState.Cowering;
    public bool RequiresApproach => false;
    public string Title => "Customer";
    public string Status => State switch
    {
        WitnessState.Fleeing => "Running for the door!",
        WitnessState.Cowering => "Cowering on the floor",
        WitnessState.Panicked => $"Frozen in panic ({Mathf.CeilToInt(_panicTimer)}s)",
        _ => "Watching nervously",
    };

    public override void _Ready()
    {
        SyncToPhysics = false;
        AddToGroup(PayphoneNode.InteractablesGroup);
        _material = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.5f, 0.75f) };
        _body = new Node3D();
        AddChild(_body);
        _body.AddChild(new MeshInstance3D
        {
            Mesh = new CapsuleMesh { Radius = 0.28f, Height = 1.7f },
            MaterialOverride = _material,
            Position = Vector3.Up * 0.85f,
        });
        AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = 0.28f, Height = 1.7f }, Position = Vector3.Up * 0.85f });
        AddChild(new NpcDebugLabel(() =>
            $"Witness: {State}{(State == WitnessState.Panicked ? $" ({_panicTimer:0.0}s)" : "")}\nnerve {_nerve} (\"Stay down!\" needs intimidation {_nerve}+)\n"
            + $"no progress {_watchdog.SecondsWithoutProgress:0}s / {StuckWatchdog.DefaultTimeoutSeconds:0}s"));
    }

    public void Flee()
    {
        if (State is WitnessState.Fleeing or WitnessState.Gone)
            return;
        State = WitnessState.Fleeing;
        _body.Scale = Vector3.One;
        if (_hands != null)
            _hands.Visible = false;
        _waypoint = 0;
        _bestDistance = float.MaxValue;
        _watchdog.Progress();
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        var player = GetTree().GetFirstNodeInGroup(Player.Group) as Node3D;

        if (State == WitnessState.Gone)
        {
            // Out of view? Then they're truly gone (never vanish in front of the player).
            if (player == null || player.GlobalPosition.DistanceTo(GlobalPosition) > LeaveDistance)
                QueueFree();
            return;
        }
        if (State == WitnessState.Panicked)
        {
            _panicTimer -= dt;
            if (_panicTimer <= 0f)
            {
                if (Intimidated())
                    Cower();
                else
                    Flee();
            }
            return;
        }
        if (State != WitnessState.Fleeing)
            return;

        var target = _waypoint == 0 ? _store.DoorOutside : _store.EscapePoint;
        var to = target - GlobalPosition;
        to.Y = 0f;
        if (to.Length() < 0.4f)
        {
            if (_waypoint == 0)
            {
                _waypoint = 1;
                _bestDistance = float.MaxValue;
            }
            else
            {
                State = WitnessState.Gone;
                _store.WitnessReported();
            }
            return;
        }
        GlobalPosition += to.Normalized() * Mathf.Min(RunSpeed * dt, to.Length());
        Rotation = new Vector3(0f, Mathf.Atan2(-to.X, -to.Z), 0f);

        // Never-stuck rule: progress = getting closer; 2 minutes without it -> teleport to the next waypoint.
        if (to.Length() < _bestDistance - 0.05f)
        {
            _bestDistance = to.Length();
            _watchdog.Progress();
        }
        if (_watchdog.Tick(dt))
            GlobalPosition = target;
    }

    public Vector3 GetAccessPoint(Vector3 from) => GlobalPosition;

    public IReadOnlyList<InteractOption> GetOptions(Interactor who)
    {
        var player = GetTree().GetFirstNodeInGroup(Player.Group) as Player;
        var weapon = player?.Weapons.Drawn;
        bool canOrder = State != WitnessState.Cowering;
        string detail = weapon == null ? "draw a weapon first" : $"{weapon.Def.Name}: intimidation {weapon.Def.Intimidation}";
        return
        [
            new InteractOption("Stay down!", canOrder && weapon != null, State == WitnessState.Cowering ? "already on the floor" : detail, _ =>
            {
                if (weapon != null && weapon.Def.Intimidation >= _nerve)
                {
                    Cower();
                    GameHud.Instance.Notify("The customer drops to the floor.");
                }
                else
                {
                    Flee();
                    GameHud.Instance.Notify("The customer isn't scared enough and runs for it!");
                }
                return 1;
            }),
        ];
    }

    public void SetHighlighted(bool highlighted)
    {
        _material.EmissionEnabled = highlighted;
        _material.Emission = new Color(1f, 0.9f, 0.6f);
        _material.EmissionEnergyMultiplier = 0.35f;
    }
}
