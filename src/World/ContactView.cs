using System.Collections.Generic;
using Gecko.Actors;
using Gecko.Economy;
using Gecko.Production;
using Gecko.UI;
using Gecko.Vehicles;
using Godot;

namespace Gecko.World;

/// <summary>
/// A buyer or distributor waiting at a meeting spot. Target them (on foot or from your car) to sell
/// bricks from your hands or from your car's trunk. After the deal they leave once you're out of sight.
/// </summary>
public partial class ContactView : AnimatableBody3D, IInteractable
{
    private const float TrunkReach = 12f; // your car must be parked this close to sell from its trunk
    private const float LeaveDistance = 30f;

    private Deal _deal = null!;
    private SalesState _sales = null!;
    private StandardMaterial3D _material = null!;
    private Label3D _label = null!;

    public Deal Deal => _deal;
    public bool IsAvailable => IsInstanceValid(this) && _deal.Phase == DealPhase.Open;
    public bool RequiresApproach => false; // a person: deal from where you stand (or from the car)
    public Vector3 InteractPosition => GlobalPosition + Vector3.Up * 1.0f;
    public float InteractRadius => 0.35f;
    public string Title => _deal.Contact.Name;

    public string Status
    {
        get
        {
            var c = _deal.Contact;
            if (c.Kind == ContactKind.ArmsDealer)
                return "Unregistered guns at double the shop price. Cash only.";
            if (c.Kind == ContactKind.DrugDealer)
                return "Marijuana and cocaine by the gram. Cash only.";
            string limit = c.Kind == ContactKind.Distributor
                ? $"Takes {c.MinPerDeal}-{c.MaxPerDeal}"
                : $"Takes up to {_deal.Remaining} more";
            return $"{limit} at {Money.Format(c.PricePerBrick)} each";
        }
    }

    public void Setup(Deal deal, SalesState sales)
    {
        _deal = deal;
        _sales = sales;
        AddToGroup(PayphoneNode.InteractablesGroup);
        bool distributor = deal.Contact.Kind == ContactKind.Distributor;
        _material = new StandardMaterial3D
        {
            AlbedoColor = deal.Contact.Kind == ContactKind.ArmsDealer ? new Color(0.35f, 0.15f, 0.15f)
                : deal.Contact.Kind == ContactKind.DrugDealer ? new Color(0.45f, 0.4f, 0.1f)
                : distributor ? new Color(0.25f, 0.3f, 0.4f) : new Color(0.15f, 0.35f, 0.2f),
        };
        AddChild(new MeshInstance3D
        {
            Mesh = new CapsuleMesh { Radius = 0.3f, Height = 1.8f },
            MaterialOverride = _material,
            Position = Vector3.Up * 0.9f,
        });
        AddChild(new MeshInstance3D // hat, so contacts read differently from workers
        {
            Mesh = new CylinderMesh { TopRadius = 0.22f, BottomRadius = 0.28f, Height = 0.14f },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.08f, 0.08f, 0.08f) },
            Position = Vector3.Up * 1.85f,
        });
        AddChild(new CollisionShape3D
        {
            Shape = new CapsuleShape3D { Radius = 0.3f, Height = 1.8f },
            Position = Vector3.Up * 0.9f,
        });
        _label = new Label3D
        {
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 26,
            OutlineSize = 8,
            PixelSize = 0.004f,
            Position = Vector3.Up * 2.3f,
        };
        AddChild(_label);
    }

    public override void _Process(double delta)
    {
        _label.Text = _deal.Phase switch
        {
            DealPhase.Open => _deal.Contact.Name,
            _ => $"{_deal.Contact.Name}\n(leaving)",
        };

        // Gone once the deal is over and you're far enough away not to see them vanish.
        if (!_deal.IsActive && GetTree().GetFirstNodeInGroup(Player.Group) is Node3D player
            && player.GlobalPosition.DistanceTo(GlobalPosition) > LeaveDistance)
            QueueFree();
    }

    public Vector3 GetAccessPoint(Vector3 from)
    {
        var away = from - GlobalPosition;
        away.Y = 0f;
        var point = GlobalPosition + (away.LengthSquared() > 0.0001f ? away.Normalized() : Vector3.Forward) * 0.9f;
        point.Y = from.Y;
        return point;
    }

    public IReadOnlyList<InteractOption> GetOptions(Interactor who)
    {
        if (_deal.Contact.Kind == ContactKind.ArmsDealer)
            return ArmsDealerOptions(who);
        if (_deal.Contact.Kind == ContactKind.DrugDealer)
            return DrugDealerOptions(who);
        var contact = _deal.Contact;
        var options = new List<InteractOption>();
        double now = SalesService.Now();

        // From your hands.
        int inHands = who.Carry.Type == ItemType.CounterfeitBrick ? who.Carry.Count : 0;
        int handMax = System.Math.Min(_deal.Remaining, inHands);
        string handDetail = inHands == 0 ? "no bricks in hand"
            : inHands < _deal.MinimumSale ? $"needs {_deal.MinimumSale}+ - use your trunk"
            : $"up to {handMax} x {Money.Format(contact.PricePerBrick)}";
        options.Add(new InteractOption("Sell bricks you're carrying", handMax >= _deal.MinimumSale, handDetail, units =>
        {
            int have = who.Carry.Type == ItemType.CounterfeitBrick ? who.Carry.Count : 0;
            int max = System.Math.Min(_deal.Remaining, have);
            int count = units == 1 ? _deal.MinimumSale : max;
            return _sales.Sell(_deal, System.Math.Min(count, max), SalesService.Now(),
                n => who.Carry.Remove(n), cash => PayOrDrop(cash, who, null));
        }));

        // From the trunk of your car parked nearby (or the one you're sitting in).
        var car = NearbyCar();
        int inTrunk = car?.Cargo.Items.GetValueOrDefault(ItemType.CounterfeitBrick) ?? 0;
        int trunkMax = car == null ? 0 : System.Math.Min(_deal.Remaining, inTrunk);
        string trunkDetail = car == null ? "no car parked nearby"
            : inTrunk == 0 ? "no bricks in the trunk"
            : trunkMax < _deal.MinimumSale ? $"needs {_deal.MinimumSale}+"
            : $"up to {trunkMax} x {Money.Format(contact.PricePerBrick)}";
        options.Add(new InteractOption($"Sell from the {car?.DisplayName ?? "car"}'s trunk", trunkMax >= _deal.MinimumSale,
            trunkDetail, units =>
            {
                if (NearbyCar() is not { } c)
                    return 0;
                int have = c.Cargo.Items.GetValueOrDefault(ItemType.CounterfeitBrick);
                int max = System.Math.Min(_deal.Remaining, have);
                int count = units == 1 ? _deal.MinimumSale : max;
                return _sales.Sell(_deal, System.Math.Min(count, max), SalesService.Now(),
                    n => c.Cargo.TakeItems(ItemType.CounterfeitBrick, n),
                    cash => PayOrDrop(cash, who, c.Cargo));
            }));
        return options;
    }

    /// <summary>Rico: small batches of product to resell on the corners, paid from your wallet.</summary>
    private IReadOnlyList<InteractOption> DrugDealerOptions(Interactor who)
    {
        var options = new List<InteractOption>();
        if (GetTree().GetFirstNodeInGroup(Player.Group) is not Player player)
            return options;
        foreach (var drug in Gecko.Crime.DrugDef.All)
        {
            bool affordable = who.Wallet.Dirty >= drug.BatchPrice;
            bool room = player.Pockets.Room >= drug.BatchGrams;
            options.Add(new InteractOption($"Buy {drug.BatchGrams} g of {drug.Name}", affordable && room,
                !room ? $"pockets full ({player.Pockets.TotalGrams}/{Gecko.Crime.Pockets.CapacityGrams} g)"
                : affordable ? $"{Money.Format(drug.BatchPrice)} (sells for {Money.Format(drug.StreetPricePerGram)}/g)"
                : $"{Money.Format(drug.BatchPrice)} - not enough in your wallet",
                _ =>
                {
                    if (player.Pockets.Room < drug.BatchGrams || !who.Wallet.SpendDirty(drug.BatchPrice))
                        return 0;
                    player.Pockets.Add(drug.Type, drug.BatchGrams);
                    _deal.BricksSold++;
                    GameHud.Instance.Notify($"{_deal.Contact.Name}: \"Good stuff. Work the corners, don't get pinched.\"");
                    return 1;
                }));
        }
        return options;
    }

    /// <summary>Black market: unregistered guns at double the legit price, paid from your wallet (dirty cash).</summary>
    private IReadOnlyList<InteractOption> ArmsDealerOptions(Interactor who)
    {
        var options = new List<InteractOption>();
        if (GetTree().GetFirstNodeInGroup(Player.Group) is not Player player)
            return options;
        foreach (var gun in Gecko.Crime.Weapons.Guns)
        {
            int price = gun.BlackMarketPrice;
            bool owned = player.Weapons.Owns(gun.Type);
            bool affordable = who.Wallet.Dirty >= price;
            options.Add(new InteractOption($"Buy a {gun.Name}", !owned && affordable,
                owned ? "you already have one" : affordable ? $"{Money.Format(price)}, unregistered" : $"{Money.Format(price)} - not enough in your wallet",
                _ =>
                {
                    if (player.Weapons.Owns(gun.Type) || !who.Wallet.SpendDirty(price))
                        return 0;
                    player.Weapons.Add(new Gecko.Crime.OwnedWeapon(gun, Registered: false));
                    _deal.BricksSold++; // counts as "did business" so the meeting ends well
                    GameHud.Instance.Notify($"{_deal.Contact.Name}: \"Pleasure. You didn't get it from me.\"");
                    return 1;
                }));
        }
        return options;
    }

    /// <summary>Pays you; whatever you can't carry is put down as duffel bags on the ground next to you.</summary>
    private void PayOrDrop(int cash, Interactor who, Gecko.Vehicles.CargoState? trunk)
    {
        int leftover = Payment.Pay(cash, who.Wallet, who.Carry, trunk);
        if (leftover <= 0 || GetTree().GetFirstNodeInGroup(Player.Group) is not Node3D player)
            return;
        // Between you and the contact, on the ground.
        var spot = player.GlobalPosition.Lerp(GlobalPosition, 0.5f);
        DroppedBag.Drop(this, spot, leftover);
        GameHud.Instance.Notify($"{_deal.Contact.Name} puts down {Money.Format(leftover)} in duffel bags. Pick them up.");
    }

    /// <summary>The closest car parked near the meeting (or the one the player is in).</summary>
    private VehicleNode? NearbyCar()
    {
        VehicleNode? best = null;
        float bestDistance = TrunkReach;
        foreach (var node in GetTree().GetNodesInGroup(VehicleNode.Group))
        {
            if (node is not VehicleNode car)
                continue;
            float distance = car.GlobalPosition.DistanceTo(GlobalPosition);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = car;
            }
        }
        return best;
    }

    public void SetHighlighted(bool highlighted)
    {
        _material.EmissionEnabled = highlighted;
        _material.Emission = new Color(1f, 0.9f, 0.6f);
        _material.EmissionEnergyMultiplier = 0.35f;
    }
}
