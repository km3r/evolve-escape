using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;
using static Evolve.Ui.UiTokens;

namespace Evolve.Client.Ui;

/// <summary>
/// The boss block of a fight with linked bosses (brood.md "HUD"): a bar for each side by side, then one bar for the one that's
/// left with the kill window draining above it, then ENRAGED. Works for any number of bosses.
/// </summary>
public sealed partial class ObjectiveHud
{
    private bool _wasEnraged;
    private int _lastStage;
    private double _enragedAt = -99;

    private void UpdateLink(World w)
    {
        int stage = w.BossLink?.Stage?.Stage ?? 0;
        if (stage > _lastStage) _phaseAt = _time;
        _lastStage = stage;
        bool enraged = w.BossLink?.Enraged == true;
        if (enraged && !_wasEnraged) _enragedAt = _time;
        _wasEnraged = enraged;
    }

    /// <summary>The fight's name: bosses that share one go by the wave's.</summary>
    private static string FightName(World w) => w.Wave is WaveView wave ? w.Content.Wave(wave.Id).Def.Display : "";

    private static string LinkGoal(World w, BossLinkView l) => l.Stage != null ? w.Wave is WaveView wave ? w.Content.Wave(wave.Id).Def.HudGoal ?? "" : "" :
        $"kill {(l.Members.Count == 2 ? "both" : "them all")} within {l.WindowSeconds.ToString("0.#", CultureInfo.InvariantCulture)} s of each other";

    private void LinkBlock(UiCanvas c, World w, BossLinkView link, float top)
    {
        if (link.Stage is BossStageView stage) { StageBlock(c, w, stage, top); return; }
        IReadOnlyList<BossBarView> bars = w.BossBars;
        if (bars.Count == 0) return;
        float bw = MathF.Min(Ui.TextScale > 1.2f ? 576 : 590, c.DesignSize.X * 0.46f), x = (c.DesignSize.X - bw) / 2, ix = x + S4, iw = bw - 2 * S4;
        const float hpH = 14, railH = 10;
        bool window = link.WindowLeft >= 0;
        float h = S2 + (window ? railH + S2 : 0) + Line(TLabel) + S1 + hpH + S2 + ChipH + S2;
        Ui.Box(c, new Rect2(x, top, bw, h), Plate, null, 0, RSm);
        _blockEnd = top + h;
        float y = top + S2;
        if (window)
        {
            // The window: it drains, and it pulses in its last three seconds.
            var rail = new Rect2(ix, y, iw, railH);
            float left = Math.Clamp(link.WindowLeft / MathF.Max(1f, link.WindowTotal), 0f, 1f);
            bool last = link.WindowLeft <= 3 * SimConstants.TickRate;
            c.DrawRect(rail.Grow(1.5f), Ui.ScrimBar);
            c.DrawRect(new Rect2(rail.Position, new Vector2(iw * left, railH)), Limit with { A = last ? A11y.Pulse(_time, 0.4f) : 1f });
            c.DrawRect(rail, Theme.C(HudOutline), false, 1.5f);
            y += railH + S2;
        }
        float gap = S4, cw = (iw - gap * (bars.Count - 1)) / bars.Count;
        for (int i = 0; i < bars.Count; i++)
        {
            BossBarView bar = bars[i];
            float cx = ix + i * (cw + gap), share = Math.Clamp(bar.Hp / MathF.Max(1f, bar.MaxHp), 0f, 1f);
            string name = bar.Name.ToUpperInvariant();
            string state = bar.Breather ? "⛨ SHIELDED"
                : window ? $"FINISH IT · {MathF.Ceiling(link.WindowLeft / (float)SimConstants.TickRate):0}"
                : bar.Vulnerable ? $"{w.Content.EnemyList[w.FindEnemy(bar.EnemyId)!.Value.Def].OpeningWord ?? "OPEN"}"
                : link.Enraged ? "ENRAGED" : "";
            if (link.Enraged && state.Length > 0 && state != "ENRAGED") state = $"ENRAGED · {state}";
            if (BossHpPercent) state += $"{(state.Length > 0 ? " · " : "")}{MathF.Ceiling(share * 100f):0}%";
            string head = state.Length == 0 ? name : Ui.First(cw, TLabel, Ui.Bold, $"{name} · {state}", state, name);
            bool loud = window || link.Enraged;
            Ui.TextMid(c, new Vector2(cx, y), Line(TLabel), head, TLabel, loud ? Limit : Ui.Txt, Ui.Bold, cw, HorizontalAlignment.Center);
            HpBar(c, bar, new Rect2(cx, y + Line(TLabel) + S1, cw, hpH), share);
        }
        y += Line(TLabel) + S1 + hpH + S2;
        if (w.WaveLimits is WaveLimitView l) LimitRow(c, l, TypeOf(w, w.Wave!.Value), new Rect2(ix, y, bw - S4 - S3, ChipH), showTarget: false);
        if (_time - _enragedAt < BannerSeconds) Centered(c, c.DesignSize.X / 2, top + h + S2, $"{bars[0].Name.ToUpperInvariant()} IS ENRAGED", TTitle, Limit, Ui.Bold);
    }

    /// <summary>A fight in shared stages (retriever.md): one bar for all its parts, with a mark where each stage still to come ends.</summary>
    private void StageBlock(UiCanvas c, World w, BossStageView s, float top)
    {
        float bw = MathF.Min(Ui.TextScale > 1.2f ? 576 : 590, c.DesignSize.X * 0.46f), x = (c.DesignSize.X - bw) / 2, ix = x + S4, iw = bw - 2 * S4;
        const float hpH = 14;
        float h = S2 + Line(TLabel) + S1 + hpH + S2 + ChipH + S2, y = top + S2, share = Math.Clamp(s.Hp / MathF.Max(1f, s.MaxHp), 0f, 1f);
        Ui.Box(c, new Rect2(x, top, bw, h), Plate, null, 0, RSm);
        _blockEnd = top + h;
        string name = FightName(w).ToUpperInvariant(), phase = $"PHASE {s.Stage + 1} / {s.Count}";
        string state = s.OpenPart >= 0 && w.FindEnemy(s.OpenPart) is EnemyState e && w.Content.EnemyList[e.Def] is var d ? $" · {d.Display.ToUpperInvariant()} {d.OpeningWord ?? "OPEN"}" : "";
        if (BossHpPercent) state += $" · {MathF.Ceiling(share * 100f):0}%";
        string head = Ui.First(iw, TLabel, Ui.Bold, $"{name} · {phase}{state}", $"{phase}{state}", $"{s.Stage + 1} / {s.Count}{state}", phase);
        Ui.TextMid(c, new Vector2(ix, y), Line(TLabel), head, TLabel, Ui.Txt, Ui.Bold, iw, HorizontalAlignment.Center);
        y += Line(TLabel) + S1;
        HpBar(c, new BossBarView(-1, name, s.Hp, s.MaxHp, s.Marks, 0, s.Breather), new Rect2(ix, y, iw, hpH), share);
        y += hpH + S2;
        if (w.WaveLimits is WaveLimitView l) LimitRow(c, l, TypeOf(w, w.Wave!.Value), new Rect2(ix, y, bw - S4 - S3, ChipH), showTarget: false);
        if (_time - _phaseAt < BannerSeconds) Centered(c, c.DesignSize.X / 2, top + h + S2, $"PHASE {s.Stage + 1}", TTitle, Ui.Txt, Ui.Bold);
    }

    private static void HpBar(CanvasItem c, BossBarView bar, Rect2 hp, float share)
    {
        c.DrawRect(hp, Ui.ScrimBar);
        var left = new Rect2(hp.Position, new Vector2(hp.Size.X * share, hp.Size.Y));
        c.DrawRect(left, bar.Sealed ? Theme.C(HudSealed) : Ui.Txt); // dimmed while sealed
        if (bar.Breather) Hatch(c, left, Theme.C(HudBreather));
        c.DrawRect(hp, Theme.C(HudOutline), false, 1.5f);
        for (int i = 0; i < bar.Thresholds.Count; i++)
        {
            float tx = hp.Position.X + hp.Size.X * bar.Thresholds[i];
            bool next = i == bar.Phase; // the next threshold below the current phase
            c.DrawRect(new Rect2(tx - 1.5f, hp.Position.Y - (next ? 4 : 2), 3, hp.Size.Y + (next ? 8 : 4)), next ? Ui.Focus : Theme.C(HudTick));
        }
    }
}
