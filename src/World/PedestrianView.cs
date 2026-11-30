using System;
using System.Collections.Generic;
using System.Linq;
using Gecko.Actors;
using Gecko.AI;
using Gecko.UI;
using Godot;

namespace Gecko.World;

public enum PedestrianState
{
    Walking,
    EnteringStore,
    Browsing,
    LeavingStore,
}

/// <summary>
/// A person walking the sidewalks. Wanders from point to point, sometimes pops into an open store to
/// browse for a bit. Solid; waits / steps around the player; never-stuck watchdog (teleports only out of view).
/// </summary>
public partial class PedestrianView : AnimatableBody3D
{
    private const float WalkSpeed = 1.4f;
    private const float StoreVisitChance = 0.35f;

    private static readonly Color[] Clothes =
    [
        new(0.35f, 0.3f, 0.25f), new(0.2f, 0.25f, 0.35f), new(0.45f, 0.2f, 0.2f), new(0.3f, 0.35f, 0.25f),
        new(0.5f, 0.45f, 0.35f), new(0.25f, 0.25f, 0.25f), new(0.4f, 0.35f, 0.45f),
    ];

    private readonly SidewalkGraph _graph;
    private readonly PedestrianManager _manager;
    private readonly Random _random = new();
    private readonly StuckWatchdog _watchdog = new();
    private int _node;
    private int _previous = -1;
    private Vector3 _target;
    private float _bestDistance = float.MaxValue;
    private float _blockedTimer;
    private Vector3? _detour;
    private StoreNode? _store;
    private float _browseTimer;
    private bool _throughDoor;

    public PedestrianView(SidewalkGraph graph, int node, PedestrianManager manager)
    {
        _graph = graph;
        _node = node;
        _manager = manager;
    }

    public PedestrianView()
    {
        _graph = null!;
        _manager = null!;
    }

    public PedestrianState State { get; private set; } = PedestrianState.Walking;

    /// <summary>Inside a store, people stay until they leave on their own (or become witnesses).</summary>
    public bool CanDespawn => State == PedestrianState.Walking;

    public override void _Ready()
    {
        SyncToPhysics = false;
        var color = Clothes[_random.Next(Clothes.Length)];
        AddChild(new MeshInstance3D
        {
            Mesh = new CapsuleMesh { Radius = 0.28f, Height = 1.72f },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = color },
            Position = Vector3.Up * 0.86f,
        });
        AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = 0.28f, Height = 1.72f }, Position = Vector3.Up * 0.86f });
        AddChild(new NpcDebugLabel(DebugText));
        PickNextNode();
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (State == PedestrianState.Browsing)
        {
            _browseTimer -= dt;
            _watchdog.Progress();
            if (_browseTimer <= 0f || _store == null || !IsInstanceValid(_store))
                LeaveStore();
            return;
        }

        var goal = _detour ?? _target;
        var to = goal - GlobalPosition;
        to.Y = 0f;
        if (to.Length() < 0.25f)
        {
            if (_detour != null)
            {
                _detour = null;
                return;
            }
            Arrive();
            return;
        }

        // Make way for the player: wait, then step around.
        if (GetTree().GetFirstNodeInGroup(Player.Group) is Node3D player)
        {
            var toPlayer = player.GlobalPosition - GlobalPosition;
            toPlayer.Y = 0f;
            if (toPlayer.Length() < 1.0f && toPlayer.Normalized().Dot(to.Normalized()) > 0.5f)
            {
                _blockedTimer += dt;
                if (_blockedTimer > 1.5f && _detour == null)
                {
                    var side = new Vector3(-to.Z, 0f, to.X).Normalized();
                    _detour = GlobalPosition + side * 1.2f + to.Normalized() * 0.8f;
                    _blockedTimer = 0f;
                }
                return;
            }
        }
        _blockedTimer = 0f;

        GlobalPosition += to.Normalized() * Mathf.Min(WalkSpeed * dt, to.Length());
        Rotation = new Vector3(0f, Mathf.Atan2(-to.X, -to.Z), 0f);

        // Never-stuck: progress = getting closer. After 2 minutes, jump to the target, but only out of view.
        if (to.Length() < _bestDistance - 0.05f)
        {
            _bestDistance = to.Length();
            _watchdog.Progress();
        }
        if (_watchdog.Tick(dt) && !PedestrianManager.InView(GetViewport().GetCamera3D(), GlobalPosition))
        {
            GlobalPosition = _target;
            _detour = null;
            _teleports++;
        }
    }

    private void SetTarget(Vector3 target)
    {
        _target = target;
        _bestDistance = float.MaxValue;
        _watchdog.Progress();
    }

    private void Arrive()
    {
        switch (State)
        {
            case PedestrianState.Walking:
                if (_graph.StoreDoors.TryGetValue(_node, out var store) && store.AcceptsCustomers)
                {
                    _store = store;
                    State = PedestrianState.EnteringStore;
                    store.AddCustomer(this);
                    _throughDoor = false;
                    SetTarget(store.DoorInside);
                    return;
                }
                PickNextNode();
                return;
            case PedestrianState.EnteringStore:
                if (_store != null && !_throughDoor)
                {
                    _throughDoor = true; // through the doorway first, then to a spot in the shop
                    SetTarget(_store.RandomBrowseSpot());
                    return;
                }
                State = PedestrianState.Browsing;
                _browseTimer = 20f + (float)_random.NextDouble() * 40f;
                return;
            case PedestrianState.LeavingStore:
                if (_store == null)
                    return;
                if (!_throughDoor)
                {
                    _throughDoor = true;
                    SetTarget(_store.DoorOutside);
                    return;
                }
                _store.RemoveCustomer(this);
                _store = null;
                State = PedestrianState.Walking;
                PickNextNode(); // continue on from the door
                return;
        }
    }

    private void LeaveStore()
    {
        State = PedestrianState.LeavingStore;
        _throughDoor = false;
        if (_store != null && IsInstanceValid(_store))
            SetTarget(_store.DoorInside);
        else
        {
            State = PedestrianState.Walking;
            PickNextNode();
        }
    }

    /// <summary>Wander: next neighbouring point, preferring not to turn back; sometimes head into a store.</summary>
    private void PickNextNode()
    {
        var neighbors = _graph.Neighbors(_node);
        if (neighbors.Count == 0)
            return;
        var choices = neighbors.Where(n => n != _previous).ToList();
        if (choices.Count == 0)
            choices = neighbors.ToList();

        int storeDoor = choices.FirstOrDefault(n => _graph.StoreDoors.TryGetValue(n, out var s) && s.AcceptsCustomers, -1);
        var sidewalk = choices.Where(n => !_graph.StoreDoors.ContainsKey(n)).ToList();
        int next = storeDoor >= 0 && _random.NextDouble() < StoreVisitChance ? storeDoor
            : sidewalk.Count > 0 ? sidewalk[_random.Next(sidewalk.Count)]
            : choices[0];

        _previous = _node;
        _node = next;
        SetTarget(_graph.Points[next]);
    }

    private int _teleports;

    private string DebugText()
    {
        string doing = State switch
        {
            PedestrianState.Walking => _detour != null ? "stepping around you" : _blockedTimer > 0f ? "waiting for you" : "walking",
            PedestrianState.EnteringStore => $"going into {_store?.DisplayName}",
            PedestrianState.Browsing => $"browsing in {_store?.DisplayName} ({Mathf.CeilToInt(_browseTimer)}s left)",
            PedestrianState.LeavingStore => $"leaving {_store?.DisplayName}",
            _ => State.ToString(),
        };
        var to = _target - GlobalPosition;
        to.Y = 0f;
        return $"Pedestrian: {doing}\nnode {_node} | {to.Length():0.0} m to target\n"
               + $"no progress {_watchdog.SecondsWithoutProgress:0}s / {StuckWatchdog.DefaultTimeoutSeconds:0}s | rescues {_teleports}";
    }

    /// <summary>A hold-up started while they were inside: they become a witness on the spot.</summary>
    public void BecomeWitness(StoreNode store)
    {
        store.RemoveCustomer(this);
        _manager.Forget(this);
        QueueFree();
    }
}
