using System;
using System.Linq;
using Gecko.Actors;
using Gecko.Core;
using Gecko.Crime;
using Gecko.UI;
using Godot;

namespace Gecko.World;

/// <summary>
/// A street corner where people come to buy. Stand here (on foot) with product in your pockets and
/// passing pedestrians turn into customers every 15-40 s. Each sale uses up demand, which recovers
/// over about a game day.
/// </summary>
public partial class DealingCorner : Node3D
{
    public const string Group = "dealing_corners";

    [Export] public string CornerName { get; set; } = "Corner";
    /// <summary>0..1: share of customers who want marijuana (the rest want cocaine).</summary>
    [Export] public float MarijuanaShare { get; set; } = 0.7f;
    [Export] public int MaxDemand { get; set; } = 8;

    private const float Radius = 5f;               // stand within this of the corner to deal
    private const float CustomerSearchRadius = 40f;
    private const double MinutesPerDemand = 3 * 60; // 1 demand back every 3 game hours (~a day for a full corner)
    private const int MaxCustomersAtOnce = 2;

    private readonly Random _random = new();
    private float _demand;
    private double _lastMinutes = -1;
    private float _nextCustomer = 5f;

    public int Demand => Mathf.FloorToInt(_demand);
    public int ActiveCustomers { get; set; }

    public override void _Ready()
    {
        AddToGroup(Group);
        _demand = MaxDemand;

        // A bent street-sign pole so the corner reads as a place.
        var metal = new StandardMaterial3D { AlbedoColor = new Color(0.35f, 0.4f, 0.35f) };
        AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.05f, Height = 2.8f }, MaterialOverride = metal, Position = Vector3.Up * 1.4f });
        AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.9f, 0.2f, 0.03f) }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.1f, 0.4f, 0.15f) }, Position = new Vector3(0.4f, 2.7f, 0f) });
        AddChild(new Label3D
        {
            Text = CornerName,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 26,
            OutlineSize = 8,
            PixelSize = 0.004f,
            Position = Vector3.Up * 3.2f,
            VisibilityRangeEnd = 25f, // only noticeable up close
        });
        AddChild(new NpcDebugLabel(() =>
            $"Corner: demand {Demand}/{MaxDemand} | customers {ActiveCustomers} | next in {_nextCustomer:0}s\n"
            + $"wants: {MarijuanaShare * 100:0}% marijuana, {(1 - MarijuanaShare) * 100:0}% cocaine", height: 3.6f));
    }

    public bool PlayerIsHere(Player player) =>
        player.Vehicle == null && player.GlobalPosition.DistanceTo(GlobalPosition) <= Radius;

    public override void _Process(double delta)
    {
        // Demand recovers with game time.
        double now = ClockNode.Clock.TotalMinutes;
        if (_lastMinutes >= 0)
            _demand = Mathf.Min(MaxDemand, _demand + (float)((now - _lastMinutes) / MinutesPerDemand));
        _lastMinutes = now;

        if (GetTree().GetFirstNodeInGroup(Player.Group) is not Player player || !PlayerIsHere(player) || player.Pockets.IsEmpty)
            return;
        _nextCustomer -= (float)delta;
        if (_nextCustomer > 0f)
            return;
        _nextCustomer = 15f + (float)_random.NextDouble() * 25f;

        if (Demand < 1 || ActiveCustomers >= MaxCustomersAtOnce)
        {
            if (Demand < 1)
                GameHud.Instance.Notify($"{CornerName} has dried up for now. Try another corner.");
            return;
        }

        // A passer-by nearby decides they want something.
        if (GetTree().GetFirstNodeInGroup(PedestrianManager.Group) is not PedestrianManager peds)
            return;
        var buyer = peds.Pedestrians
            .Where(p => IsInstanceValid(p) && p.State == PedestrianState.Walking
                        && p.GlobalPosition.DistanceTo(GlobalPosition) < CustomerSearchRadius)
            .OrderBy(_ => _random.Next())
            .FirstOrDefault();
        if (buyer == null)
            return;
        var drug = _random.NextDouble() < MarijuanaShare ? DrugType.Marijuana : DrugType.Cocaine;
        buyer.BecomeCustomer(this, drug);
        ActiveCustomers++;
    }

    /// <summary>A sale here: uses up demand and a little heat.</summary>
    public void RecordSale()
    {
        _demand = Mathf.Max(0f, _demand - 1f);
        Heat.Current.Add(1f, "dealing");
    }
}
