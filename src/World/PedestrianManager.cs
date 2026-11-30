using System;
using System.Collections.Generic;
using System.Linq;
using Gecko.Actors;
using Gecko.AI;
using Godot;

namespace Gecko.World;

/// <summary>
/// Keeps a modest number of pedestrians walking the sidewalks around the player.
/// They only ever appear and disappear out of view (never pop in or out in front of you).
/// </summary>
public partial class PedestrianManager : Node3D
{
    [Export] public int MaxPedestrians { get; set; } = 12;
    private const float SpawnMin = 30f, SpawnMax = 75f, DespawnDistance = 95f;

    private readonly List<PedestrianView> _pedestrians = [];
    private readonly Random _random = new();
    private SidewalkGraph? _graph;
    private float _timer;

    public SidewalkGraph? Graph => _graph;
    public IReadOnlyList<PedestrianView> Pedestrians => _pedestrians;

    public const string Group = "pedestrian_manager";

    public override void _Ready() => AddToGroup(Group);

    public override void _Process(double delta)
    {
        // Built on the first frame, once the stores exist (their doors become path branches).
        _graph ??= SidewalkGraph.Build(GetTree().GetNodesInGroup(StoreNode.Group).OfType<StoreNode>());

        _timer -= (float)delta;
        if (_timer > 0f)
            return;
        _timer = 0.5f;

        if (GetTree().GetFirstNodeInGroup(Player.Group) is not Node3D player)
            return;
        var camera = GetViewport().GetCamera3D();
        _pedestrians.RemoveAll(p => !IsInstanceValid(p));

        foreach (var ped in _pedestrians.ToList())
        {
            if (ped.CanDespawn && ped.GlobalPosition.DistanceTo(player.GlobalPosition) > DespawnDistance && !InView(camera, ped.GlobalPosition))
            {
                _pedestrians.Remove(ped);
                ped.QueueFree();
            }
        }

        if (_pedestrians.Count < MaxPedestrians && _graph.Count > 0)
        {
            // Try a few random sidewalk points at the right distance and out of view.
            for (int attempt = 0; attempt < 8; attempt++)
            {
                int node = _random.Next(_graph.Count);
                var point = _graph.Points[node];
                float distance = point.DistanceTo(player.GlobalPosition);
                if (!_graph.Main.Contains(node) || distance < SpawnMin || distance > SpawnMax || InView(camera, point)
                    || _graph.StoreDoors.ContainsKey(node))
                    continue;
                var ped = new PedestrianView(_graph, node, this) { Position = point };
                AddChild(ped);
                _pedestrians.Add(ped);
                break;
            }
        }
    }

    public void Forget(PedestrianView ped) => _pedestrians.Remove(ped);

    public static bool InView(Camera3D? camera, Vector3 point) =>
        camera != null && camera.IsPositionInFrustum(point + Vector3.Up * 1f);
}

