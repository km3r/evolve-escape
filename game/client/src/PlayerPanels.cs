using System;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Greybox corner panels (ui-ux.md "Corner panel"): player marker, HP bar and number, in the player's color; greyed
/// with OUT when the player is out. 1P uses the top-left corner only. All inside the 5% safe-zone inset.
/// </summary>
public sealed class PlayerPanels
{
    private const int BarCells = 12;
    private static readonly string[] Markers = ["●", "▲", "■", "◆"];
    private readonly Label[] _labels = new Label[SimConstants.MaxPlayers];

    public PlayerPanels(Node parent)
    {
        var layer = new CanvasLayer { Layer = 2 };
        parent.AddChild(layer);
        Vector2[] corners = [new(64, 40), new(1280 - 64 - 300, 40), new(64, 800 - 40 - 56), new(1280 - 64 - 300, 800 - 40 - 56)];
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            _labels[p] = new Label { Position = corners[p], Size = new Vector2(420, 56), Visible = false };
            _labels[p].AddThemeFontSizeOverride("font_size", 20);
            _labels[p].AddThemeColorOverride("font_outline_color", Colors.Black);
            _labels[p].AddThemeConstantOverride("outline_size", 5);
            layer.AddChild(_labels[p]);
        }
    }

    public void Update(World? world)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            Label label = _labels[p];
            label.Visible = world != null && world.IsActive(p);
            if (!label.Visible) continue;
            float hp = world!.Hp(p), max = world.MaxHp(p);
            int filled = (int)MathF.Ceiling(Math.Clamp(hp / max, 0f, 1f) * BarCells);
            string god = world.IsGod(p) ? "  GOD" : "";
            god = (world.DashCooldown(p) == 0 ? "  »" : "  ·") + god; // » = dash ready
            if (world.MechanicView(p) is Evolve.Core.Characters.MechanicView m)
            {
                // Character gauge (heat): 6 cells; flashes from the warning, VENT while active.
                bool blink = (Time.GetTicksMsec() / 120) % 2 == 0;
                int cells = (int)MathF.Round(Math.Clamp(m.Gauge, 0f, 1f) * 6);
                string bar = new string('█', cells) + new string('░', 6 - cells);
                god += m.Active ? $"  {m.Label} VENT" : m.Warning && blink ? $"  {m.Label} !!!!!!" : $"  {m.Label} {bar}";
            }
            // Level, XP and currency (M2 Issue 3); picks waiting for the break show as "+n".
            int xpCells = (int)MathF.Floor(Math.Clamp(world.Xp(p) / world.XpToNext(p), 0f, 1f) * 5);
            int picks = world.PendingPicks(p).Count;
            string prog = $"\n    Lv {world.Level(p)} {new string('█', xpCells)}{new string('░', 5 - xpCells)}{(picks > 0 ? $" +{picks}" : "")}   $ {world.Currency(p)}";
            label.Text = (world.IsOut(p)
                ? $"{Markers[p]} P{p + 1}  OUT"
                : $"{Markers[p]} P{p + 1}  {new string('█', filled)}{new string('░', BarCells - filled)} {MathF.Ceiling(hp):0}{god}") + prog;
            label.AddThemeColorOverride("font_color", world.IsOut(p) ? new Color(0.55f, 0.55f, 0.58f) : WorldView.PlayerColors[p]);
        }
    }
}
