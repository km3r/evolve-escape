using System.Globalization;
using System.Linq;
using System.Text;
using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Simulation;
using Evolve.Core.Stats;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Debug overlay (F3, or start with <c>--overlay</c>): player 1's stats, listed generically from the stat registry so
/// new stats show up with no code change, and the 7-step breakdown of P1's last hit (M0 Issue 7).
/// </summary>
public sealed class DebugOverlay
{
    private readonly Label _label;
    private bool _prevKey;

    public DebugOverlay(Node parent, bool visible)
    {
        var layer = new CanvasLayer();
        parent.AddChild(layer);
        _label = new Label { Position = new Vector2(880, 12), Visible = visible };
        _label.AddThemeFontSizeOverride("font_size", 14);
        _label.AddThemeColorOverride("font_color", new Color(0.85f, 1f, 0.85f));
        _label.AddThemeColorOverride("font_outline_color", Colors.Black);
        _label.AddThemeConstantOverride("outline_size", 4);
        layer.AddChild(_label);

        _log = new Label { Position = new Vector2(12, 560) };
        _log.AddThemeFontSizeOverride("font_size", 13);
        _log.AddThemeColorOverride("font_color", new Color(1f, 0.92f, 0.75f));
        _log.AddThemeColorOverride("font_outline_color", Colors.Black);
        _log.AddThemeConstantOverride("outline_size", 4);
        layer.AddChild(_log);
    }

    private readonly Label _log;

    public void Update(World world)
    {
        bool key = Input.IsPhysicalKeyPressed(Key.F3);
        if (key && !_prevKey) _label.Visible = !_label.Visible;
        _prevKey = key;
        world.ProcLog.Enabled = _label.Visible; // the log only records while someone can read it
        world.ExplainHits = _label.Visible;     // and hit breakdowns are only written for it (perf review)
        _log.Visible = _label.Visible;
        if (!_label.Visible || !world.IsActive(0)) return;

        var sb = new StringBuilder();
        sb.Append($"P1 {world.Character(0)?.Display ?? "(no character)"}   (F3 hides)\n");
        for (int w = 0; w < world.WeaponSlotCount(0); w++)
            sb.Append($"  [{w + 1}] {(w < world.WeaponCount(0) ? world.WeaponId(0, w) : "-")}\n");
        string group = "";
        foreach (StatDef stat in world.Content.Stats.All)
        {
            if (stat.Group != group)
            {
                group = stat.Group;
                sb.Append($"-- {group}\n");
            }
            if (stat.Role == StatRole.Damage)
            {
                // The damage stat is read by the damage formula's own rules (flat points, increased pool, more).
                (float flat, float increased, float more) = world.DamageModifiers(0);
                string extra = (flat != 0f ? $"  +{flat:0.##} flat" : "") + (more != 1f ? $"  ×{more:0.##} more" : "");
                sb.Append($"{stat.Display,-22} {Format(stat, increased)}{extra}{(increased != stat.Default || extra != "" ? " *" : "")}\n");
                continue;
            }
            StatValue v = world.PlayerStat(0, stat);
            sb.Append($"{stat.Display,-22} {Format(stat, v.Value)}{(v.Value != stat.Default ? " *" : "")}\n");
        }

        if (world.LastTaken(0) is PlayerDamageTaken taken)
            sb.Append(CultureInfo.InvariantCulture,
                $"\nLAST TAKEN {taken.Raw:0.#} → {taken.Dealt:0.#}  armor {taken.ArmorReduction:0%}  threat {taken.ThreatReduction:0%}  total {taken.TotalReduction:0%}{(taken.Targeted ? "" : "  (untargeted)")}\n");
        sb.Append($"\nLAST HIT (P1) {world.LastHitWeapon(0)}\n");
        DamageResult? hit = world.LastHit(0);
        sb.Append(hit == null ? "  none yet\n" : hit.Describe());
        // Godot treats '\r' as a line break too, so Windows "\r\n" would double-space.
        _label.Text = sb.ToString().Replace("\r\n", "\n");

        // Proc-chain log, bottom left: who applied, who triggered, who got credit (PRD story 57).
        EffectQueue q = world.EffectQueue;
        var log = new StringBuilder();
        log.Append(CultureInfo.InvariantCulture, $"PROC LOG   queue: {q.Pending} pending, {q.CarriedOver} carried over, dropped {q.DroppedByDepth} (depth) / {q.DroppedByCap} (cap)\n");
        foreach (ProcLogEntry e in world.ProcLog.Entries.TakeLast(10))
            log.Append(CultureInfo.InvariantCulture, $"t{e.Tick,-6} d{e.Depth}  {e.Text}\n");
        _log.Text = log.ToString().Replace("\r\n", "\n");
    }

    private static string Format(StatDef stat, float v) => stat.Format switch
    {
        StatFormat.Percent => v.ToString("+0.#%;-0.#%;0%", CultureInfo.InvariantCulture),
        StatFormat.Multiplier => "×" + v.ToString("0.##", CultureInfo.InvariantCulture),
        StatFormat.PerSecond => v.ToString("0.##", CultureInfo.InvariantCulture) + "/s",
        StatFormat.Seconds => v.ToString("0.##", CultureInfo.InvariantCulture) + "s",
        _ => v.ToString("0.##", CultureInfo.InvariantCulture),
    };
}
