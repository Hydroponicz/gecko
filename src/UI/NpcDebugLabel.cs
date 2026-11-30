using System;
using Godot;

namespace Gecko.UI;

/// <summary>
/// A small debug readout floating above an NPC: what it's doing and its never-stuck status.
/// Visible while the debug menu is open, or always if "NPC debug labels" is switched on there.
/// </summary>
public partial class NpcDebugLabel : Label3D
{
    private readonly Func<string> _text;

    public NpcDebugLabel(Func<string> text, float height = 2.35f)
    {
        _text = text;
        Billboard = BaseMaterial3D.BillboardModeEnum.Enabled;
        NoDepthTest = true;
        FontSize = 20;
        OutlineSize = 6;
        PixelSize = 0.004f;
        Modulate = new Color(0.6f, 1f, 1f);
        Position = Vector3.Up * height;
        Visible = false;
    }

    public NpcDebugLabel() => _text = () => "";

    public static bool ShouldShow => DebugMenu.IsOpen || DebugMenu.ShowNpcLabels;

    public override void _Process(double delta)
    {
        Visible = ShouldShow;
        if (Visible)
            Text = _text();
    }
}
