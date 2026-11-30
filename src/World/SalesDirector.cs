using System.Collections.Generic;
using System.Linq;
using System.Text;
using Gecko.Actors;
using Gecko.Core;
using Gecko.Economy;
using Gecko.UI;
using Godot;

namespace Gecko.World;

/// <summary>
/// Runs selling in the level: owns the <see cref="SalesState"/>, puts contacts at their meeting spots
/// while a window is open, shows marker beams and the objective line, and reports how deals went.
/// </summary>
public partial class SalesDirector : Node3D
{
    private SalesState _sales = null!;
    private readonly Dictionary<Deal, ContactView> _contacts = new();
    private readonly Dictionary<Deal, MeshInstance3D> _markers = new();
    private const float BeamBottom = 2.6f;
    private const float BeamHeight = 57f;

    public override void _Ready()
    {
        _sales = new SalesState(Contacts.CreateStarting());
        SalesService.Current = _sales;
        SalesService.Now = () => ClockNode.Clock.TotalMinutes;
        _sales.DealChanged += OnDealChanged;
    }

    public override void _ExitTree()
    {
        if (SalesService.Current == _sales)
            SalesService.Current = null;
    }

    public override void _Process(double delta)
    {
        _sales.Tick(ClockNode.Clock.TotalMinutes);
        // Safety net: every open meeting must have its contact standing there.
        foreach (var deal in _sales.ActiveDeals)
        {
            if (deal.Phase == DealPhase.Open && !_contacts.ContainsKey(deal))
                SpawnContact(deal);
        }
        UpdateMarkers();
        GameHud.Instance.SetObjective(ObjectiveText());
    }

    private void OnDealChanged(Deal deal)
    {
        var contact = deal.Contact;
        switch (deal.Phase)
        {
            case DealPhase.Scheduled when deal.BricksSold == 0:
                GameHud.Instance.Notify(
                    $"{contact.Name}: \"{deal.Spot.Name}. Be there between {Clock(deal.WindowStart)} and {Clock(deal.WindowEnd)}.\"");
                break;
            case DealPhase.Open:
                if (!_contacts.ContainsKey(deal))
                    SpawnContact(deal);
                GameHud.Instance.Notify($"{contact.Name} is waiting: {deal.Spot.Name}");
                break;
            case DealPhase.Done when contact.Kind is ContactKind.ArmsDealer or ContactKind.DrugDealer:
                GameHud.Instance.Notify($"{contact.Name} packs up and leaves.");
                break;
            case DealPhase.Missed when contact.Kind is ContactKind.ArmsDealer or ContactKind.DrugDealer:
                GameHud.Instance.Notify($"{contact.Name} waited long enough and left.");
                break;
            case DealPhase.Done:
                GameHud.Instance.Notify($"Deal done with {contact.Name}: {deal.BricksSold} brick(s) for " +
                                        $"{Money.Format(deal.BricksSold * contact.PricePerBrick)}" +
                                        (contact.OnCooldown(ClockNode.Clock.TotalMinutes)
                                            ? $"\n{contact.Name} won't buy again until {SalesState.FormatTime(contact.CooldownUntil)}"
                                            : ""));
                break;
            case DealPhase.Missed:
                GameHud.Instance.Notify($"{contact.Name} got tired of waiting and left.");
                break;
        }
    }

    private void SpawnContact(Deal deal)
    {
        // Position must be set before entering the tree: this is a physics body, and changing its
        // sync mode after placing it snapped it back to the map origin.
        var view = new ContactView
        {
            Name = $"Contact_{deal.Contact.Name.Replace(' ', '_')}",
            SyncToPhysics = false,
            Position = deal.Spot.Position - GlobalPosition,
        };
        AddChild(view);
        view.Setup(deal, _sales);
        _contacts[deal] = view;
        GD.Print($"[Sales] {deal.Contact.Name} arrived at {deal.Spot.Name}: spot {deal.Spot.Position}, actually at {view.GlobalPosition}");
        view.TreeExited += () => _contacts.Remove(deal);
    }

    /// <summary>A tall translucent beam over each meeting spot: amber while waiting, green when they're there.</summary>
    private void UpdateMarkers()
    {
        foreach (var deal in _markers.Keys.Where(d => !d.IsActive).ToList())
        {
            _markers[deal].QueueFree();
            _markers.Remove(deal);
        }
        foreach (var deal in _sales.ActiveDeals)
        {
            if (!_markers.TryGetValue(deal, out var beam))
            {
                beam = new MeshInstance3D
                {
                    // Starts above head height, so it never hides the contact standing under it.
                    Mesh = new CylinderMesh { TopRadius = 0.35f, BottomRadius = 0.35f, Height = BeamHeight },
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                };
                AddChild(beam);
                beam.GlobalPosition = deal.Spot.Position + Vector3.Up * (BeamBottom + BeamHeight / 2f);
                _markers[deal] = beam;
            }
            beam.MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = deal.Phase == DealPhase.Open ? new Color(0.3f, 1f, 0.4f, 0.18f) : new Color(1f, 0.75f, 0.2f, 0.15f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            };
        }
    }

    private string ObjectiveText()
    {
        var deals = _sales.ActiveDeals.OrderBy(d => d.WindowStart).ToList();
        if (deals.Count == 0)
            return "";
        var player = GetTree().GetFirstNodeInGroup(Player.Group) as Node3D;
        var text = new StringBuilder();
        foreach (var deal in deals)
        {
            string distance = player != null ? $"{Mathf.RoundToInt(player.GlobalPosition.DistanceTo(deal.Spot.Position))} m" : "";
            string when = deal.Phase == DealPhase.Open
                ? $"there now, until {Clock(deal.WindowEnd)}"
                : $"{Clock(deal.WindowStart)}-{Clock(deal.WindowEnd)}";
            text.AppendLine($"Meet {deal.Contact.Name}: {deal.Spot.Name} ({when}) - {distance}");
        }
        return text.ToString().TrimEnd();
    }

    private static string Clock(double totalMinutes)
    {
        int minute = (int)(totalMinutes % (24 * 60));
        return $"{minute / 60:00}:{minute % 60:00}";
    }
}
