using Godot;

namespace Evolve.Client;

/// <summary>Placeholder text HUD (join screen, pause, mode). Real HUD and UI flow come in later milestones.</summary>
public static class Hud
{
    public static Label Create(Node parent, int fontSize = 18)
    {
        var layer = new CanvasLayer();
        parent.AddChild(layer);
        var label = new Label { Position = new Vector2(16, 12) };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", Colors.White);
        label.AddThemeColorOverride("font_outline_color", Colors.Black);
        label.AddThemeConstantOverride("outline_size", 5);
        layer.AddChild(label);
        return label;
    }
}
