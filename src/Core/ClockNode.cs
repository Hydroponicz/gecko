using Godot;

namespace Gecko.Core;

/// <summary>Autoload that runs the in-game clock (<see cref="Clock"/>). Follows game speed (debug time scale).</summary>
public partial class ClockNode : Node
{
    public static GameClock Clock { get; } = new();

    public override void _Process(double delta)
    {
        double before = Clock.TotalMinutes;
        Clock.Advance(delta);
        Gecko.Crime.Heat.Current.Tick(Clock.TotalMinutes - before); // heat cools off with game time
    }
}
