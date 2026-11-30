using System;
using System.Collections.Generic;
using System.Linq;
using Gecko.Core;
using Gecko.Economy;
using Gecko.Production;
using Gecko.UI;
using Gecko.Vehicles;
using Gecko.World;
using Godot;

namespace Gecko.Actors;

/// <summary>
/// RDR2-style interaction: hold Target (L2 / LT / right mouse) to lock onto what the camera
/// points at, then pick an option from the menu. Tap an option button to move one item,
/// hold it to move as many as possible. Carrying is one item type at a time.
/// Child of the Player scene; needs a "Model/CarryAnchor" node on the player.
/// </summary>
public partial class PlayerInteraction : Node
{
    private const float MaxReach = 1.6f; // metres from the spot where you would stand to use it
    private const float LoseReach = 2.5f; // a locked target is dropped beyond this (on foot)
    private const float VehicleExtraReach = 2.5f; // from a car you reach further (you're sitting inside it)

    /// <summary>How close something must be to target it right now.</summary>
    private float CurrentReach => _player.Vehicle != null ? MaxReach + VehicleExtraReach : MaxReach;

    /// <summary>A locked target is kept until it's this far away (always more than <see cref="CurrentReach"/>,
    /// otherwise a target could be picked and dropped every frame, cancelling held buttons).</summary>
    private float CurrentLoseReach => _player.Vehicle != null ? MaxReach + VehicleExtraReach + 1.5f : LoseReach;
    private const float HoldTime = 0.45f;

    private Player _player = null!;
    private BuildMode _buildMode = null!;
    private Node3D _carryAnchor = null!;
    private Node3D _bagAnchor = null!;
    private Interactor _who = null!;

    private const float WalkTimeout = 3f;
    private const float ArriveDistance = 0.15f;

    private IInteractable? _target; // locked while Target is held
    private ActionTask? _task; // the walk-over-and-do-it action in progress

    /// <summary>An option the player chose: walk to the object, then perform it.</summary>
    private sealed class ActionTask(IInteractable target, string optionLabel, int amount,
        Func<IReadOnlyList<InteractOption>> menu)
    {
        public IInteractable Target { get; } = target;
        /// <summary>The (sub-)menu the option came from, re-read when the action happens.</summary>
        public Func<IReadOnlyList<InteractOption>> Menu { get; } = menu;
        public string OptionLabel { get; } = optionLabel;
        public int Amount { get; } = amount;
        public bool Walking { get; set; } = true;
        public float Timer { get; set; }
        public float Duration { get; set; }
        public bool Applied { get; set; }
    }
    private int _pressedSlot = -1;

    /// <summary>Open sub-menus on the current target (empty = its main menu).</summary>
    private readonly List<Func<IReadOnlyList<InteractOption>>> _menuStack = [];

    /// <summary>The menu being shown: the target's own options, or the open sub-menu plus "Back".</summary>
    private Func<IReadOnlyList<InteractOption>> CurrentMenu()
    {
        var target = _target!;
        if (_menuStack.Count == 0)
            return () => target.GetOptions(_who);
        var submenu = _menuStack[^1];
        return () =>
        {
            var options = new List<InteractOption>(submenu().Take(GameHud.MenuRows - 1))
            {
                new("Back", true, "", _ => 0, Submenu: null),
            };
            return options;
        };
    }
    private float _pressedTime;
    private bool _holdDone;

    public CarryState Carry { get; } = new();

    /// <summary>True while the player holds Target on something. Option buttons are taken then.</summary>
    public bool IsTargeting => _target != null;

    /// <summary>True while the character is walking to an object or performing an action on it.</summary>
    public bool IsBusy => _task != null;

    public override void _Ready()
    {
        _player = GetParent<Player>();
        _buildMode = _player.GetNode<BuildMode>("BuildMode");
        _carryAnchor = _player.GetNode<Node3D>("Model/CarryAnchor");
        _bagAnchor = _player.GetNode<Node3D>("Model/BagAnchor");
        _who = new Interactor(Carry, _player.Wallet);
        Carry.Changed += UpdateCarryVisuals;
        _player.Wallet.Changed += (dirty, clean) => ShowMoney(dirty + clean);
    }

    /// <summary>
    /// Items are carried in front. A duffel bag on your back is slung diagonally (and can be worn while
    /// carrying items); bags in hand hang at your right and left side.
    /// </summary>
    private void UpdateCarryVisuals()
    {
        bool handBags = Carry.Type == ItemType.DuffelBag;
        ItemVisuals.BuildStack(_carryAnchor, handBags ? null : Carry.Type, Carry.Count);

        foreach (var child in _bagAnchor.GetChildren())
            child.QueueFree();
        // Positions are relative to BagAnchor (just behind the player at waist height).
        if (Carry.BackBag != null)
        {
            var back = ItemVisuals.Create(ItemType.DuffelBag);
            back.Position = new Vector3(0f, 0.35f, 0.08f);
            back.Rotation = new Vector3(0f, 0f, Mathf.DegToRad(-30f));
            _bagAnchor.AddChild(back);
            _bagAnchor.AddChild(MakeSling());
        }
        if (!handBags)
            return;
        for (int i = 0; i < Carry.Count; i++)
        {
            var bag = ItemVisuals.Create(ItemType.DuffelBag);
            float side = i == 0 ? 0.5f : -0.5f; // right hand, then left
            bag.Position = new Vector3(side, -0.4f, -0.42f);
            bag.Rotation = new Vector3(0f, Mathf.Pi / 2f, 0f);
            _bagAnchor.AddChild(bag);
        }
    }

    /// <summary>The strap across the chest holding the back bag.</summary>
    private static MeshInstance3D MakeSling() => new()
    {
        Mesh = new BoxMesh { Size = new Vector3(0.05f, 0.95f, 0.03f) },
        MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.08f, 0.08f, 0.08f) },
        // Runs from the right shoulder to the left hip, across the front of the body.
        Position = new Vector3(0f, 0.35f, -0.78f),
        Rotation = new Vector3(0f, 0f, Mathf.DegToRad(35f)),
    };

    /// <summary>Shows balances for a few seconds (on change, or when the player asks).</summary>
    private void ShowMoney(int change = 0)
    {
        var lines = new List<string>
        {
            ClockNode.Clock.TimeText,
            Money.Format(_player.Wallet.Dirty),
            $"Bank  {Money.Format(_player.Wallet.Clean)}",
        };
        if (Carry.BagCount > 0)
            lines.Add($"Bags  {Money.Format(Carry.TotalBagCash)}");
        if (change != 0)
            lines.Add(change > 0 ? $"+{Money.Format(change)}" : Money.Format(change));
        GameHud.Instance.ShowMoney(string.Join("\n", lines));
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Input.IsActionJustPressed(Actions.ShowBalance))
            ShowMoney();

        if (_buildMode.Active && _task == null)
        {
            _player.LookAtTarget = null;
            SetTarget(null);
            GameHud.Instance.SetMenu(null);
            return;
        }

        if (_walkingToCar != null)
        {
            UpdateWalkToCar((float)delta);
            if (_walkingToCar != null)
                GameHud.Instance.SetPrompt(_usingPassengerDoor
                    ? $"Getting in the {_walkingToCar.DisplayName} (passenger side)..."
                    : $"Getting in the {_walkingToCar.DisplayName}...");
            return;
        }

        if (_task != null)
        {
            _player.LookAtTarget = _task.Target.IsAvailable ? _task.Target.InteractPosition : null;
            UpdateTask((float)delta);
            return;
        }

        // Draw / holster weapons (on foot, not while building or in a menu).
        if (_player.Vehicle == null && !_buildMode.Active && !DebugMenu.IsOpen && _target == null)
        {
            if (Input.IsActionJustPressed(Actions.WeaponNext))
                _player.Weapons.Cycle(1, Carry);
            if (Input.IsActionJustPressed(Actions.WeaponPrev))
                _player.Weapons.Cycle(-1, Carry);
        }

        UpdateTarget();
        // RDR2-style: the camera locks onto (and follows) whatever you're targeting.
        var lookAt = _target?.InteractPosition;
        if (_player.Vehicle is { } car)
            car.LookAtTarget = lookAt;
        else
            _player.LookAtTarget = lookAt;
        if (_target != null)
            HandleOptions((float)delta);
        else
            HandleVehicleEnterExit();
        UpdateHud();
    }

    /// <summary>Triangle / F: get into a nearby car, or out of the one you're driving.</summary>
    private void HandleVehicleEnterExit()
    {
        if (!Input.IsActionJustPressed(Actions.VehicleEnterExit))
            return;
        if (_player.Vehicle is { } car)
        {
            if (Mathf.Abs(car.ForwardSpeed) < 3f || car.IsFlipped)
                _player.ExitVehicle(); // crawl out of a flipped car too
        }
        else if (NearbyTrunk() is { } trunkCar)
        {
            trunkCar.SetTrunkOpen(!trunkCar.TrunkOpen); // at the back: open / close the trunk
        }
        else if (NearbyVehicle() is { } vehicle)
        {
            // GTA-style: walk to the driver's door yourself (around the car if needed), then get in.
            // If the driver's door is blocked, use the passenger door and slide across.
            StartWalkToCar(vehicle);
        }
    }

    private VehicleNode? _walkingToCar;
    private float _walkToCarTimer;
    private bool _usingPassengerDoor;
    private readonly List<Vector3> _carWaypoints = []; // in the car's local space, so they follow it
    private float _stuckTimer;
    private Vector3 _lastWalkPosition;
    private const float EnterVehicleRadius = 6f;

    private void StartWalkToCar(VehicleNode car)
    {
        bool driverClear = _player.IsSpotClear(car, car.DriverDoorPosition);
        bool passengerClear = _player.IsSpotClear(car, car.PassengerDoorPosition);
        _usingPassengerDoor = !driverClear && passengerClear;
        _walkingToCar = car;
        _walkToCarTimer = 0f;
        _stuckTimer = 0f;
        _lastWalkPosition = _player.GlobalPosition;
        _player.IsLocked = true;
        PlanRouteToDoor(car);
    }

    /// <summary>
    /// Route to the chosen door in the car's own space: if you're on the other side of the car,
    /// go round the nearer end (front or back) first instead of walking into it.
    /// </summary>
    private void PlanRouteToDoor(VehicleNode car)
    {
        _carWaypoints.Clear();
        var door = _usingPassengerDoor ? VehicleNode.PassengerDoorLocal : VehicleNode.DriverDoorLocal;
        var me = car.ToLocal(_player.GlobalPosition);
        const float sideX = 1.7f;  // just outside the car's sides
        const float endZ = 3.1f;   // just past the bumpers
        bool sameSide = Mathf.Sign(me.X) == Mathf.Sign(door.X) && Mathf.Abs(me.X) > 1.0f;
        if (!sameSide)
        {
            // Pick the front or the back, whichever is the shorter way round.
            float endZChoice = me.Z >= 0f ? endZ : -endZ;
            if (Mathf.Abs(me.X) > 1.0f) // standing beside the far side
                _carWaypoints.Add(new Vector3(Mathf.Sign(me.X) * sideX, 0f, endZChoice));
            _carWaypoints.Add(new Vector3(Mathf.Sign(door.X) * sideX, 0f, endZChoice));
        }
        _carWaypoints.Add(door);
    }

    /// <summary>Walking over to get in a car. Moving the stick cancels it.</summary>
    private void UpdateWalkToCar(float delta)
    {
        var car = _walkingToCar!;
        _walkToCarTimer += delta;
        var move = Input.GetVector(Actions.MoveLeft, Actions.MoveRight, Actions.MoveForward, Actions.MoveBack);
        bool cancelled = move.Length() > 0.6f && _walkToCarTimer > 0.2f;
        if (cancelled || !IsInstanceValid(car) || car.Driver != null || car.IsFlipped || _carWaypoints.Count == 0)
        {
            StopWalkToCar();
            return;
        }

        var waypoint = car.ToGlobal(_carWaypoints[0]);
        _player.ScriptedMoveTarget = waypoint;
        var offset = waypoint - _player.GlobalPosition;
        offset.Y = 0f;
        bool lastStop = _carWaypoints.Count == 1;
        if (offset.Length() < (lastStop ? 0.45f : 0.6f))
        {
            _carWaypoints.RemoveAt(0);
            _stuckTimer = 0f;
            if (lastStop)
            {
                StopWalkToCar();
                _player.EnterVehicle(car, viaPassengerSide: _usingPassengerDoor);
            }
            return;
        }

        // Not getting anywhere (something in the way)?
        _stuckTimer = _player.GlobalPosition.DistanceTo(_lastWalkPosition) < 0.02f ? _stuckTimer + delta : 0f;
        _lastWalkPosition = _player.GlobalPosition;
        if (_stuckTimer > 1.2f)
        {
            if (!_usingPassengerDoor && _player.IsSpotClear(car, car.PassengerDoorPosition))
            {
                _usingPassengerDoor = true; // can't reach the driver's door: go in the other side
                _stuckTimer = 0f;
                PlanRouteToDoor(car);
                return;
            }
            // Right next to a door already? Just get in.
            float toDriver = _player.GlobalPosition.DistanceTo(car.DriverDoorPosition);
            float toPassenger = _player.GlobalPosition.DistanceTo(car.PassengerDoorPosition);
            StopWalkToCar();
            if (Mathf.Min(toDriver, toPassenger) < 1.5f)
                _player.EnterVehicle(car, viaPassengerSide: toPassenger < toDriver);
            return;
        }
        if (_walkToCarTimer > 8f)
            StopWalkToCar(); // couldn't get there
    }

    private void StopWalkToCar()
    {
        _walkingToCar = null;
        _player.ScriptedMoveTarget = null;
        _player.IsLocked = false;
    }

    /// <summary>A car whose trunk you're standing behind (and nearer to than its driver's door).</summary>
    private VehicleNode? NearbyTrunk()
    {
        foreach (var node in GetTree().GetNodesInGroup(VehicleNode.Group))
        {
            if (node is not VehicleNode vehicle || vehicle == _player.Vehicle)
                continue;
            var behind = vehicle.GlobalTransform * new Vector3(0f, 0f, -2.9f);
            var offset = behind - _player.GlobalPosition;
            offset.Y = 0f;
            if (offset.Length() < 1.6f && offset.Length() < vehicle.DriverDoorPosition.DistanceTo(_player.GlobalPosition))
                return vehicle;
        }
        return null;
    }

    /// <summary>The nearest free, upright car within a few metres (you walk to its door to get in).</summary>
    private VehicleNode? NearbyVehicle()
    {
        VehicleNode? best = null;
        float bestDistance = EnterVehicleRadius;
        foreach (var node in GetTree().GetNodesInGroup(VehicleNode.Group))
        {
            if (node is not VehicleNode { Driver: null, IsFlipped: false } vehicle)
                continue;
            float distance = vehicle.GlobalPosition.DistanceTo(_player.GlobalPosition);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = vehicle;
            }
        }
        return best;
    }

    /// <summary>On foot you target with L2 / LT; in a vehicle L2 is the brake, so it's D-pad up.</summary>
    private StringName TargetAction => _player.Vehicle != null ? Actions.VehicleTarget : Actions.Target;

    private void UpdateTarget()
    {
        if (!Input.IsActionPressed(TargetAction))
        {
            SetTarget(null);
            return;
        }
        if (_target != null && (!_target.IsAvailable || DistanceTo(_target) > CurrentLoseReach))
            SetTarget(null);
        if (_target == null)
            SetTarget(FindTarget()); // keeps looking while held, until something is in reach
    }

    private void SetTarget(IInteractable? target)
    {
        if (target == _target)
            return;
        if (_target is { IsAvailable: true })
            _target.SetHighlighted(false);
        _target = target;
        _target?.SetHighlighted(true);
        _pressedSlot = -1;
        _menuStack.Clear();
    }

    /// <summary>Tap = 1 item (on release), hold = as many as possible (once the bar fills).</summary>
    private void HandleOptions(float delta)
    {
        for (int i = 0; i < Actions.Options.Length; i++)
        {
            if (Input.IsActionJustPressed(Actions.Options[i]))
            {
                _pressedSlot = i;
                _pressedTime = 0f;
                _holdDone = false;
            }
        }
        if (_pressedSlot < 0)
            return;

        var action = Actions.Options[_pressedSlot];
        if (Input.IsActionPressed(action))
        {
            _pressedTime += delta;
            if (!_holdDone && _pressedTime >= HoldTime)
            {
                _holdDone = true;
                Execute(_pressedSlot, int.MaxValue);
            }
            return;
        }

        // Released
        if (!_holdDone)
            Execute(_pressedSlot, 1);
        _pressedSlot = -1;
    }

    /// <summary>Starts the chosen option: the player is locked, walks over (objects only), then performs it.</summary>
    private void Execute(int slot, int amount)
    {
        if (_target == null)
            return;
        var menu = CurrentMenu();
        var options = menu();
        if (slot >= options.Count)
            return;
        if (!options[slot].Enabled)
        {
            // Say why instead of silently doing nothing.
            GameHud.Instance.Notify($"Can't {options[slot].Label.ToLowerInvariant()}: {options[slot].Detail}");
            Gamepad.Instance.Rumble(0.4f, 0.2f, 0.12f);
            return;
        }

        // Sub-menu navigation happens instantly, no walking over.
        if (_menuStack.Count > 0 && slot == options.Count - 1 && options[slot].Label == "Back")
        {
            _menuStack.RemoveAt(_menuStack.Count - 1);
            return;
        }
        if (options[slot].Submenu is { } submenu)
        {
            _menuStack.Add(submenu);
            return;
        }

        var target = _target;
        SetTarget(null);
        target.SetHighlighted(true);
        _task = new ActionTask(target, options[slot].Label, amount, menu);
        _player.IsLocked = true;
        if (target.RequiresApproach)
        {
            _player.ScriptedMoveTarget = target.GetAccessPoint(_player.GlobalPosition);
        }
        else
        {
            // People: no walking over, just a short gesture from where you stand.
            _player.ScriptedMoveTarget = null;
            _task.Walking = false;
            _task.Duration = 0.4f;
        }
        GameHud.Instance.SetMenu(null);
        GameHud.Instance.SetPrompt($"{options[slot].Label}...");
    }

    private void UpdateTask(float delta)
    {
        var task = _task!;
        if (!task.Target.IsAvailable)
        {
            EndTask();
            return;
        }
        task.Timer += delta;

        if (task.Walking)
        {
            var toSpot = _player.ScriptedMoveTarget!.Value - _player.GlobalPosition;
            toSpot.Y = 0f;
            bool arrived = toSpot.Length() < ArriveDistance;
            // Blocked on the way: if we're still close enough to reach it, just do it from here.
            bool stuck = task.Timer > WalkTimeout;
            if (stuck && DistanceTo(task.Target) > MaxReach)
            {
                EndTask();
                return;
            }
            if (arrived || stuck)
            {
                task.Walking = false;
                task.Timer = 0f;
                // Placeholder timing until real animations: longer when moving more items.
                int moving = Mathf.Min(task.Amount, 5);
                task.Duration = task.Target.ActionSeconds ?? 0.6f + 0.15f * (moving - 1);
                _player.ScriptedMoveTarget = null;
            }
            return;
        }

        // Performing: face the object, lean in, items move at the halfway point.
        _player.FaceTowards(task.Target.InteractPosition, delta);
        float t = Mathf.Clamp(task.Timer / task.Duration, 0f, 1f);
        _player.SetLean(Mathf.Sin(t * Mathf.Pi));
        if (!task.Applied && t >= 0.5f)
        {
            task.Applied = true;
            foreach (var option in task.Menu())
            {
                if (option.Label == task.OptionLabel && option.Enabled)
                {
                    if (option.Execute(task.Amount) > 0)
                        Gamepad.Instance.Rumble(0.15f, 0f, 0.05f);
                    break;
                }
            }
        }
        if (t >= 1f)
            EndTask();
    }

    private void EndTask()
    {
        if (_task is { Target.IsAvailable: true })
            _task.Target.SetHighlighted(false);
        _task = null;
        _player.SetLean(0f);
        _player.ScriptedMoveTarget = null;
        _player.IsLocked = false;
        _pressedSlot = -1;
    }

    private void UpdateHud()
    {
        var carryingParts = new List<string>();
        if (Carry.Type is { } handType && handType != ItemType.DuffelBag)
            carryingParts.Add($"{Items.Get(handType).Name} x{Carry.Count}");
        if (Carry.BagCount > 0)
            carryingParts.Add($"{Carry.BagCount} duffel bag(s), {Money.Format(Carry.TotalBagCash)}"
                              + (Carry.IsEncumbered ? " (weighed down)" : ""));
        string carrying = carryingParts.Count > 0 ? "Carrying: " + string.Join(" + ", carryingParts) : "";
        if (!_player.Pockets.IsEmpty)
            carrying = (carrying.Length > 0 ? carrying + "\n" : "") + $"Pockets: {_player.Pockets.Summary()}";
        if (_player.Weapons.Drawn is { } drawn)
            carrying = (carrying.Length > 0 ? carrying + "\n" : "") + $"Weapon: {drawn.Label}";

        if (_target != null)
        {
            var options = CurrentMenu()();
            var rows = new GameHud.MenuRow[Mathf.Min(options.Count, GameHud.MenuRows)];
            for (int i = 0; i < rows.Length; i++)
            {
                var option = options[i];
                float hold = i == _pressedSlot && !_holdDone ? Mathf.Clamp(_pressedTime / HoldTime, 0f, 1f) : 0f;
                rows[i] = new GameHud.MenuRow(Prompts.ButtonName(Actions.Options[i]), option.Label, option.Detail,
                    option.Enabled, hold);
            }
            GameHud.Instance.SetMenu(_target.Title, _target.Status, rows, "Tap: 1   Hold: all");
            GameHud.Instance.SetPrompt(carrying);
            return;
        }

        GameHud.Instance.SetMenu(null);
        string hint = FindTarget() != null ? Prompts.For(TargetAction, "Interact") : "";
        string build = _buildMode.CanEnter() ? Prompts.For(Actions.BuildToggle, "Build mode") : "";
        string vehicle = _player.Vehicle is { } car
            ? car.ShuffleTimeLeft > 0f ? "Sliding over to the driver's seat..."
            : car.IsFlipped ? Prompts.For(Actions.VehicleEnterExit, "Crawl out")
            : Mathf.Abs(car.ForwardSpeed) < 3f ? Prompts.For(Actions.VehicleEnterExit, "Get out") : ""
            : NearbyTrunk() is { } trunkCar
                ? Prompts.For(Actions.VehicleEnterExit, trunkCar.TrunkOpen ? "Close trunk" : "Open trunk")
                : NearbyVehicle() is { } parked ? Prompts.For(Actions.VehicleEnterExit, $"Get in the {parked.DisplayName}") : "";
        // Temporary speedometer while tuning car handling.
        string speed = _player.Vehicle is { } driving ? $"{Mathf.RoundToInt(Mathf.Abs(driving.ForwardSpeed) * 3.6f)} km/h" : "";
        GameHud.Instance.SetPrompt(string.Join("\n", new[] { speed, carrying, hint, vehicle, build }).Trim('\n'));
    }

    /// <summary>
    /// Distance from the player to the object's nearest edge (its access spot), so long machines
    /// count as close when you stand by any side. Ties go to the nearer centre.
    /// </summary>
    private float DistanceTo(IInteractable target)
    {
        var pos = _player.GlobalPosition;
        var toEdge = target.GetAccessPoint(pos) - pos;
        toEdge.Y = 0f;
        var toCenter = target.InteractPosition - pos;
        toCenter.Y = 0f;
        return toEdge.Length() + toCenter.Length() * 0.01f;
    }

    /// <summary>Picks the interactable closest to the player, within reach.</summary>
    private IInteractable? FindTarget()
    {
        IInteractable? best = null;
        float bestDistance = float.MaxValue;
        foreach (var node in GetTree().GetNodesInGroup(FacilityNode.Group))
        {
            if (node is not FacilityNode facility)
                continue;
            foreach (var candidate in facility.Interactables())
                Consider(candidate);
        }
        foreach (var node in GetTree().GetNodesInGroup(PayphoneNode.InteractablesGroup))
        {
            if (node is IInteractable candidate)
                Consider(candidate);
        }
        return best;

        void Consider(IInteractable candidate)
        {
            // From a vehicle you can only deal with people (no walking over to things), with a bit more reach.
            bool inVehicle = _player.Vehicle != null;
            if (!candidate.IsAvailable || (inVehicle && candidate.RequiresApproach))
                return;
            float distance = DistanceTo(candidate);
            if (distance <= CurrentReach && distance < bestDistance)
            {
                bestDistance = distance;
                best = candidate;
            }
        }
    }
}
