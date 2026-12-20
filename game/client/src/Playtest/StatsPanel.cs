using System;
using System.Linq;
using System.Text;
using Evolve.Core.Simulation;
using Evolve.Core.Telemetry;
using Godot;

namespace Evolve.Client.Playtest;

/// <summary>
/// Live playtest stats (F4; docs/tech/playtest-tools.md): per player, DPS over the last 5 s, damage by mode (hand,
/// fallback, auto, status, reaction), the top weapons, what hurt them this wave and overall, downs and close calls; and
/// the wave's clock, alive count and live tuning. Reads the run's <see cref="RunTelemetry"/>; never touches the sim.
/// </summary>
public sealed class StatsPanel
{
    private readonly Label _label;
    private readonly Panel _bg;
    private bool _prevKey;
    private double _refresh;

    public StatsPanel(Node parent)
    {
        var layer = new CanvasLayer { Layer = 4 };
        parent.AddChild(layer);
        _bg = new Panel { Position = new Vector2(8, 290), Visible = false }; // under the P1 corner panel and the dev lines (scenario, TUNED)
        _bg.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new Color(0.04f, 0.05f, 0.07f, 0.82f), CornerRadiusBottomLeft = 6, CornerRadiusBottomRight = 6, CornerRadiusTopLeft = 6, CornerRadiusTopRight = 6 });
        layer.AddChild(_bg);
        _label = new Label { Position = new Vector2(10, 6) };
        _label.AddThemeFontSizeOverride("font_size", 13);
        _label.AddThemeColorOverride("font_color", new Color(0.9f, 0.95f, 1f));
        _bg.AddChild(_label);
    }

    public bool Visible => _bg.Visible;

    /// <summary>Show or hide (F4 toggles; <c>--stats-panel</c> starts it shown).</summary>
    public bool Shown { get => _bg.Visible; set => _bg.Visible = value; }

    public void Update(World? world, RunTelemetry? t, double delta, bool keyboardSuppressed)
    {
        bool key = !keyboardSuppressed && Input.IsPhysicalKeyPressed(Key.F4);
        if (key && !_prevKey) _bg.Visible = !_bg.Visible;
        _prevKey = key;
        if (!_bg.Visible) return;
        if ((_refresh -= delta) > 0) return;
        _refresh = 0.25;
        if (world == null || t == null)
        {
            _label.Text = "PLAYTEST STATS (F4)\nno run being recorded (start a run; agents' scripted runs record only with --playtest-log)";
            Fit();
            return;
        }
        var sb = new StringBuilder("PLAYTEST STATS (F4 hides)\n");
        if (world.Wave is WaveView wv)
            sb.Append($"{wv.Id[(wv.Id.IndexOf('/') + 1)..]}  {wv.ElapsedTicks / SimConstants.TickRate / 60}:{wv.ElapsedTicks / SimConstants.TickRate % 60:00}  kills {wv.Kills}/{wv.Spawned}  alive {world.Enemies.Length}" +
                      (world.WaveThreatTarget > 0 ? $"  threat {world.WaveThreatSpent:0}/{world.WaveThreatTarget:0}" : "") + "\n");
        if (world.Tuning.Count > 0) sb.Append("live tuning: " + string.Join(", ", world.Tuning.Select(k => $"{k.Key} {k.Value:0.##}")) + "\n");
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!world.IsActive(p)) continue;
            PlayerStats s = t.LivePlayer(p);
            float total = Math.Max(1f, s.DamageDealt);
            sb.Append($"\nP{p + 1} {world.Character(p)?.Display ?? ""}  HP {world.Hp(p):0}/{world.MaxHp(p):0}  DPS(5s) {t.RecentDps(p):0}  avg {s.Dps:0}  kills {s.Kills}\n");
            sb.Append("  damage: " + string.Join("  ", s.DamageByMode.Select(m => $"{m.Key} {m.Value / total:P0}")) + "\n");
            sb.Append("  weapons: " + string.Join("  ", s.Weapons.Take(4).Select(w => $"{w.Id[(w.Id.IndexOf('/') + 1)..]} {w.Share:P0}")) + "\n");
            if (t.LiveWave(p) is var (dealt, taken, minShare))
                sb.Append($"  this wave: dealt {dealt:0}, took {taken:0}, lowest HP {minShare:P0}\n");
            sb.Append($"  run: took {s.DamageTaken:0} ({s.HitsTaken} hits, {s.Dodged} dodged)  downs {s.Downs}  close calls {s.CloseCalls}  dashes {s.Dashes}\n");
            if (s.TakenBy.Count > 0) sb.Append("  hurt by: " + string.Join("  ", s.TakenBy.Take(3).Select(k => $"{k.Key[(k.Key.IndexOf('/') + 1)..]} {k.Value:0}")) + "\n");
            sb.Append("  aim: " + string.Join("  ", s.AimShare.Where(a => a.Value > 0).Select(a => $"{a.Key} {a.Value:P0}")) + "\n");
        }
        _label.Text = sb.ToString().TrimEnd();
        Fit();
    }

    private void Fit()
    {
        _label.ResetSize();
        _bg.Size = _label.GetMinimumSize() + new Vector2(20, 12);
    }
}
