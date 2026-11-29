using System.Collections.Generic;
using Gecko.Economy;
using Gecko.Production;
using Godot;

namespace Gecko.World;

/// <summary>
/// A duffel bag of cash lying on the ground (e.g. a deal paid more than you could carry).
/// It's a physics object; target it to pick it up (onto your back, or into your hands).
/// </summary>
public partial class DroppedBag : RigidBody3D, IInteractable
{
    private StandardMaterial3D _material = null!;

    public int Cash { get; private set; }

    /// <summary>Drops <paramref name="cash"/> as bags of up to $10,000 around <paramref name="position"/>.</summary>
    public static void Drop(Node anyNodeInScene, Vector3 position, int cash)
    {
        var parent = anyNodeInScene.GetTree().CurrentScene;
        int index = 0;
        while (cash > 0)
        {
            int amount = Mathf.Min(cash, Money.BagCapacity);
            cash -= amount;
            float angle = index * 1.2f;
            var bag = new DroppedBag
            {
                Cash = amount,
                Position = position + new Vector3(Mathf.Cos(angle) * 0.8f, 0.4f + index * 0.3f, Mathf.Sin(angle) * 0.8f),
            };
            parent.AddChild(bag);
            index++;
        }
    }

    public override void _Ready()
    {
        AddToGroup(PayphoneNode.InteractablesGroup);
        Mass = 12f;
        var def = Items.Get(ItemType.DuffelBag);
        _material = new StandardMaterial3D { AlbedoColor = def.Color };
        AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = def.Size }, MaterialOverride = _material });
        AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = def.Size } });
    }

    public Vector3 InteractPosition => GlobalPosition;
    public float InteractRadius => 0.3f;
    public bool IsAvailable => IsInstanceValid(this) && !IsQueuedForDeletion();
    public string Title => "Duffel bag";
    public string Status => $"{Money.Format(Cash)} inside";

    public Vector3 GetAccessPoint(Vector3 from)
    {
        var away = from - GlobalPosition;
        away.Y = 0f;
        var point = GlobalPosition + (away.LengthSquared() > 0.0001f ? away.Normalized() : Vector3.Forward) * 0.7f;
        point.Y = from.Y;
        return point;
    }

    public IReadOnlyList<InteractOption> GetOptions(Interactor who) =>
    [
        new InteractOption("Pick up the bag", who.Carry.CanTakeBag,
            who.Carry.CanTakeBag ? Money.Format(Cash) : "no room: already carrying 3 bags (or hands full)",
            _ =>
            {
                if (!who.Carry.AddBag(Cash))
                    return 0;
                QueueFree();
                return 1;
            }),
    ];

    public void SetHighlighted(bool highlighted)
    {
        _material.EmissionEnabled = highlighted;
        _material.Emission = new Color(1f, 0.9f, 0.6f);
        _material.EmissionEnergyMultiplier = 0.5f;
    }
}
