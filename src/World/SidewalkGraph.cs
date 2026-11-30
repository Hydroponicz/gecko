using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Gecko.World;

/// <summary>
/// Walking paths for pedestrians: points every few metres along the middle of every sidewalk, linked to
/// their neighbours, joined at intersections, plus a branch to each store's front door.
/// </summary>
public sealed class SidewalkGraph
{
    private const float Spacing = 8f;
    private const float JoinDistance = 5f;

    private readonly List<Vector3> _points = [];
    private readonly List<List<int>> _links = [];

    /// <summary>Store doors: node index -> store whose door it is.</summary>
    public Dictionary<int, StoreNode> StoreDoors { get; } = new();

    public IReadOnlyList<Vector3> Points => _points;

    /// <summary>Points in the biggest connected network (stray map-edge pieces are left out).</summary>
    public HashSet<int> Main { get; private set; } = [];
    public IReadOnlyList<int> Neighbors(int node) => _links[node];
    public int Count => _points.Count;

    public static SidewalkGraph Build(IEnumerable<StoreNode> stores)
    {
        var graph = new SidewalkGraph();
        var buildings = CityBlockout.BuildingAreas.ToList();
        float o = CityBlockout.SidewalkOffset;

        foreach (var road in CityBlockout.RoadAreas)
        {
            bool northSouth = road.Size.Y > road.Size.X;
            if (northSouth)
            {
                graph.AddLine(new Vector3(road.Position.X - o, 0, road.Position.Y - o), new Vector3(road.Position.X - o, 0, road.End.Y + o), buildings);
                graph.AddLine(new Vector3(road.End.X + o, 0, road.Position.Y - o), new Vector3(road.End.X + o, 0, road.End.Y + o), buildings);
            }
            else
            {
                graph.AddLine(new Vector3(road.Position.X - o, 0, road.Position.Y - o), new Vector3(road.End.X + o, 0, road.Position.Y - o), buildings);
                graph.AddLine(new Vector3(road.Position.X - o, 0, road.End.Y + o), new Vector3(road.End.X + o, 0, road.End.Y + o), buildings);
            }
        }

        // Join lines where sidewalks meet (intersections, corners).
        for (int a = 0; a < graph.Count; a++)
        {
            for (int b = a + 1; b < graph.Count; b++)
            {
                if (graph._points[a].DistanceTo(graph._points[b]) < JoinDistance && !graph._links[a].Contains(b))
                    graph.Link(a, b);
            }
        }

        // A short branch from the nearest sidewalk point to each store's door.
        foreach (var store in stores)
        {
            // Only sidewalk in FRONT of the door: walking there must never cut through the building.
            var door = store.DoorOutside;
            var facing = store.GlobalBasis.Z;
            facing.Y = 0f;
            int nearest = graph.NearestWhere(door, p => (p - door).Dot(facing) > -0.5f);
            if (nearest < 0 || graph._points[nearest].DistanceTo(door) > 20f)
            {
                GD.PushWarning($"Store '{store.DisplayName}': no sidewalk in front of its door; pedestrians won't visit.");
                continue;
            }
            int doorNode = graph.Add(new Vector3(door.X, 0, door.Z));
            graph.Link(nearest, doorNode);
            graph.StoreDoors[doorNode] = store;
        }
        graph.Main = graph.LargestComponent();
        return graph;
    }

    public int NearestWhere(Vector3 position, Func<Vector3, bool> accept)
    {
        int best = -1;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < _points.Count; i++)
        {
            float d = _points[i].DistanceSquaredTo(position);
            if (d < bestDistance && accept(_points[i]))
            {
                bestDistance = d;
                best = i;
            }
        }
        return best;
    }

    public int Nearest(Vector3 position)
    {
        int best = -1;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < _points.Count; i++)
        {
            float d = _points[i].DistanceSquaredTo(position);
            if (d < bestDistance)
            {
                bestDistance = d;
                best = i;
            }
        }
        return best;
    }

    private HashSet<int> LargestComponent()
    {
        var best = new HashSet<int>();
        var seen = new HashSet<int>();
        for (int start = 0; start < _points.Count; start++)
        {
            if (!seen.Add(start))
                continue;
            var component = new HashSet<int> { start };
            var stack = new Stack<int>();
            stack.Push(start);
            while (stack.Count > 0)
            {
                foreach (int next in _links[stack.Pop()])
                {
                    if (component.Add(next))
                    {
                        seen.Add(next);
                        stack.Push(next);
                    }
                }
            }
            if (component.Count > best.Count)
                best = component;
        }
        return best;
    }

    private void AddLine(Vector3 from, Vector3 to, List<Rect2> buildings)
    {
        float length = from.DistanceTo(to);
        int steps = Math.Max(1, (int)(length / Spacing));
        int previous = -1;
        for (int i = 0; i <= steps; i++)
        {
            var point = from.Lerp(to, i / (float)steps);
            // Skip points inside buildings (and break the line there).
            if (buildings.Any(b => b.HasPoint(new Vector2(point.X, point.Z))))
            {
                previous = -1;
                continue;
            }
            int node = Add(point);
            if (previous >= 0)
                Link(previous, node);
            previous = node;
        }
    }

    private int Add(Vector3 point)
    {
        _points.Add(point);
        _links.Add([]);
        return _points.Count - 1;
    }

    private void Link(int a, int b)
    {
        _links[a].Add(b);
        _links[b].Add(a);
    }
}
