using System.Collections.Generic;
using Gecko.Actors;
using Gecko.Crime;
using Gecko.Economy;
using Gecko.Production;
using Gecko.UI;
using Godot;

namespace Gecko.World;

public enum StoreKind
{
    /// <summary>Sells melee weapons (bats, knives) for cash.</summary>
    Hardware,
    /// <summary>Legit gun shop: cheaper guns, but registered (3x heat when used) and clean money only.</summary>
    GunShop,
    // Robbable stores:
    Bodega,
    GasStation,
    FastFood,
}

/// <summary>
/// A small gray-box store: walls with a doorway, a counter, a sign and a clerk you deal with.
/// The door faces the node's local +Z. Bodegas, gas stations and fast-food places can be held up
/// (see StoreNode.Robbery.cs).
/// </summary>
public partial class StoreNode : Node3D
{
    private const float Width = 10f, Depth = 8f, Height = 3.5f, DoorWidth = 2f, Wall = 0.2f;

    public const string Group = "stores";

    [Export] public StoreKind Kind { get; set; } = StoreKind.Hardware;
    [Export] public string DisplayName { get; set; } = "Hardware";

    public override void _Ready()
    {
        AddToGroup(Group);
        var wallMaterial = new StandardMaterial3D
        {
            AlbedoColor = Kind switch
            {
                StoreKind.GunShop => new Color(0.3f, 0.32f, 0.28f),
                StoreKind.Bodega => new Color(0.4f, 0.45f, 0.55f),
                StoreKind.GasStation => new Color(0.7f, 0.7f, 0.68f),
                StoreKind.FastFood => new Color(0.75f, 0.35f, 0.25f),
                _ => new Color(0.55f, 0.45f, 0.32f),
            },
        };
        AddChild(new MeshInstance3D // floor
        {
            Mesh = new PlaneMesh { Size = new Vector2(Width, Depth) },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.6f, 0.58f, 0.52f) },
            Position = new Vector3(0f, 0.015f, 0f),
        });
        AddBox(new Vector3(0f, Height / 2f, -Depth / 2f), new Vector3(Width, Height, Wall), wallMaterial); // back
        AddBox(new Vector3(-Width / 2f, Height / 2f, 0f), new Vector3(Wall, Height, Depth), wallMaterial); // left
        AddBox(new Vector3(Width / 2f, Height / 2f, 0f), new Vector3(Wall, Height, Depth), wallMaterial); // right
        float side = (Width - DoorWidth) / 2f;
        AddBox(new Vector3(-(DoorWidth + side) / 2f, Height / 2f, Depth / 2f), new Vector3(side, Height, Wall), wallMaterial);
        AddBox(new Vector3((DoorWidth + side) / 2f, Height / 2f, Depth / 2f), new Vector3(side, Height, Wall), wallMaterial);
        AddBox(new Vector3(0f, Height - 0.4f, Depth / 2f), new Vector3(DoorWidth, 0.8f, Wall), wallMaterial); // above door
        AddBox(new Vector3(0f, Height + 0.05f, 0f), new Vector3(Width, 0.1f, Depth), wallMaterial); // roof

        // Counter across the back, clerk behind it.
        AddBox(new Vector3(0f, 0.5f, -Depth / 2f + 2f), new Vector3(Width - 3f, 1f, 0.7f),
            new StandardMaterial3D { AlbedoColor = new Color(0.35f, 0.25f, 0.18f) });
        _clerk = new ClerkView(this) { Position = ClerkSpot };
        AddChild(_clerk);

        AddChild(new Label3D // sign over the door
        {
            Text = DisplayName.ToUpperInvariant(),
            FontSize = 72,
            OutlineSize = 12,
            PixelSize = 0.01f,
            Modulate = Kind == StoreKind.GunShop ? new Color(1f, 0.3f, 0.2f) : new Color(1f, 0.85f, 0.3f),
            Position = new Vector3(0f, Height + 0.6f, Depth / 2f + 0.15f),
        });

        if (IsRobbable)
            SetupRobbery();
    }

    private ClerkView _clerk = null!;
    private static readonly Vector3 ClerkSpot = new(0f, 0f, -Depth / 2f + 1.1f);
    /// <summary>Where you stand to empty the register yourself (in front of the counter).</summary>
    private static readonly Vector3 RegisterFront = new(0f, 0f, -Depth / 2f + 2.9f);

    private void AddBox(Vector3 position, Vector3 size, Material material)
    {
        var body = new StaticBody3D { Position = position };
        body.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = material });
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        AddChild(body);
    }

    /// <summary>What the clerk sells (the robbery options arrive in the next part of step 6).</summary>
    public IReadOnlyList<InteractOption> ShopOptions(Interactor who)
    {
        if (IsRobbable)
            return RobberyOptions(who);
        var options = new List<InteractOption>();
        if (GetTree().GetFirstNodeInGroup(Player.Group) is not Player player)
            return options;

        var stock = Kind == StoreKind.Hardware ? Weapons.Melee : Weapons.Guns;
        foreach (var weapon in stock)
        {
            int price = weapon.LegitPrice;
            bool owned = player.Weapons.Owns(weapon.Type);
            if (Kind == StoreKind.Hardware)
            {
                bool affordable = who.Wallet.Dirty >= price;
                options.Add(new InteractOption($"Buy a {weapon.Name}", !owned && affordable,
                    owned ? "you already have one" : affordable ? Money.Format(price) : $"{Money.Format(price)} - not enough cash",
                    _ =>
                    {
                        if (player.Weapons.Owns(weapon.Type) || !who.Wallet.SpendDirty(price))
                            return 0;
                        player.Weapons.Add(new OwnedWeapon(weapon, Registered: false));
                        return 1;
                    }));
            }
            else
            {
                // Gun shops record every sale: clean money only, and the gun is registered to you.
                bool affordable = who.Wallet.Clean >= price;
                string detail = owned ? "you already have one"
                    : weapon.NeedsLicense ? "needs a firearms license"
                    : affordable ? $"{Money.Format(price)} clean, registered to you"
                    : $"{Money.Format(price)} - clean money only (bank)";
                options.Add(new InteractOption($"Buy a {weapon.Name}", !owned && affordable && !weapon.NeedsLicense, detail,
                    _ =>
                    {
                        if (player.Weapons.Owns(weapon.Type) || !who.Wallet.SpendClean(price))
                            return 0;
                        player.Weapons.Add(new OwnedWeapon(weapon, Registered: true));
                        GameHud.Instance.Notify($"The {weapon.Name} is registered in your name. Using it draws a lot more heat.");
                        return 1;
                    }));
            }
        }
        return options;
    }
}

/// <summary>The person behind a store counter.</summary>
public partial class ClerkView : AnimatableBody3D, IInteractable
{
    private readonly StoreNode _store;
    private StandardMaterial3D _material = null!;

    public ClerkView(StoreNode store) => _store = store;
    public ClerkView() => _store = null!;

    public Vector3 InteractPosition => GlobalPosition + Vector3.Up * 1.0f;
    public float InteractRadius => 0.3f;
    public bool IsAvailable => IsInstanceValid(this) && Visible && !_store.IsClosed;
    public bool RequiresApproach => false; // talk across the counter
    public string Title => $"{_store.DisplayName} clerk";
    public string Status => _store.ClerkStatus();

    private Node3D _body = null!;
    private Node3D _hands = null!;

    public override void _Ready()
    {
        AddToGroup(PayphoneNode.InteractablesGroup);
        _material = new StandardMaterial3D { AlbedoColor = new Color(0.7f, 0.7f, 0.65f) };
        _body = new Node3D();
        AddChild(_body);
        _body.AddChild(new MeshInstance3D
        {
            Mesh = new CapsuleMesh { Radius = 0.3f, Height = 1.75f },
            MaterialOverride = _material,
            Position = Vector3.Up * 0.875f,
        });
        _hands = new Node3D { Visible = false }; // raised hands during a hold-up
        foreach (float x in new[] { -0.3f, 0.3f })
        {
            _hands.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.1f, 0.45f, 0.1f) },
                MaterialOverride = _material,
                Position = new Vector3(x, 1.85f, 0f),
            });
        }
        _body.AddChild(_hands);
        AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = 0.3f, Height = 1.75f }, Position = Vector3.Up * 0.875f });
    }

    public Vector3 GetAccessPoint(Vector3 from) => GlobalPosition + _store.GlobalBasis.Z * 1.8f;

    /// <summary>Hands up while complying, slumped when hurt, on the floor when knocked out or dead.</summary>
    public void SetPose(ClerkPose pose)
    {
        _hands.Visible = pose == ClerkPose.HandsUp;
        _body.Rotation = pose switch
        {
            ClerkPose.Hurt => new Vector3(0.25f, 0f, 0f),
            ClerkPose.Down => new Vector3(Mathf.Pi / 2f, 0f, 0f),
            _ => Vector3.Zero,
        };
        _body.Position = pose == ClerkPose.Down ? new Vector3(0f, 0.3f, 0f) : Vector3.Zero;
        _material.AlbedoColor = pose == ClerkPose.Dead ? new Color(0.5f, 0.2f, 0.2f) : new Color(0.7f, 0.7f, 0.65f);
        if (pose == ClerkPose.Dead)
        {
            _body.Rotation = new Vector3(Mathf.Pi / 2f, 0f, 0f);
            _body.Position = new Vector3(0f, 0.3f, 0f);
        }
    }

    public IReadOnlyList<InteractOption> GetOptions(Interactor who) => _store.ShopOptions(who);

    public void SetHighlighted(bool highlighted)
    {
        _material.EmissionEnabled = highlighted;
        _material.Emission = new Color(1f, 0.9f, 0.6f);
        _material.EmissionEnergyMultiplier = 0.35f;
    }
}

public enum ClerkPose
{
    Normal,
    HandsUp,
    Hurt,
    Down,
    Dead,
}
