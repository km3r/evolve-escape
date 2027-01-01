using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;

namespace Evolve.Core.Telemetry;

/// <summary>
/// Turns a playtest session folder into <c>report.md</c> (for /playtest-debrief and agents) and <c>report.html</c> (for
/// people: notes with screenshots first, then per-run numbers and bar charts). Both are rebuilt from the folder's files,
/// so <c>evolve-runner playtest-report</c> can regenerate them anywhere.
/// </summary>
public static class PlaytestReport
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Everything a report reads from one session folder.</summary>
    public sealed record Session(string Dir, PlaytestSessionInfo Info, List<PlaytestEntry> Log, Dictionary<int, TelemetryReport> Runs)
    {
        public IEnumerable<PlaytestEntry> Feedback => Log.Where(e => e.Kind is "note" or "mark");
        public IEnumerable<PlaytestEntry> Surveys => Log.Where(e => e.Kind is "pulse" or "answer" or "rate");
    }

    public static Session Read(string dir)
    {
        PlaytestSessionInfo info = PlaytestSession.LoadInfo(dir) ?? new PlaytestSessionInfo();
        var runs = new Dictionary<int, TelemetryReport>();
        foreach (PlaytestRunInfo r in info.Runs)
            if (r.Telemetry != null && TelemetryReport.Load(Path.Combine(dir, r.Telemetry)) is TelemetryReport t) runs[r.Index] = t;
        return new Session(dir, info, PlaytestSession.LoadLog(dir), runs);
    }

    public static void Write(string dir)
    {
        Session s = Read(dir);
        File.WriteAllText(Path.Combine(dir, "report.md"), Markdown(s));
        File.WriteAllText(Path.Combine(dir, "report.html"), Html(s));
    }

    // ================================================================ Markdown

    public static string Markdown(Session s)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# Playtest session {Path.GetFileName(s.Dir.TrimEnd('/', '\\'))}");
        sb.AppendLine();
        sb.AppendLine($"Build {s.Info.Build} · content {Short(s.Info.ContentFingerprint)} · started {s.Info.StartedUtc.ToLocalTime():yyyy-MM-dd HH:mm} · {s.Info.Runs.Count} run(s) · {s.Feedback.Count()} note(s)/mark(s) · {s.Surveys.Count()} survey answer(s)");
        sb.AppendLine();

        sb.AppendLine("## Feedback (notes and marks, in order)");
        sb.AppendLine();
        if (!s.Feedback.Any()) sb.AppendLine("_No notes this session._");
        else
        {
            sb.AppendLine("| # | When | Who | Kind | Tags | Rating | Note | Context |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|");
            int n = 0;
            foreach (PlaytestEntry e in s.Feedback)
                sb.AppendLine($"| {++n} | {Where(e)} | {Who(e.Slot)} | {e.Kind} | {string.Join(", ", e.Tags ?? [])} | {Rating(e.Rating)} | {Cell(e.Text)} | {Cell(ContextLine(e))}{(e.Screenshot != null ? $" · [shot]({e.Screenshot})" : "")}{(e.Replay != null ? $" · [replay]({e.Replay})" : "")} |");
        }
        sb.AppendLine();

        if (s.Surveys.Any())
        {
            sb.AppendLine("## Surveys");
            sb.AppendLine();
            sb.AppendLine("| When | Who | Answers |");
            sb.AppendLine("|---|---|---|");
            foreach (PlaytestEntry e in s.Surveys)
                sb.AppendLine($"| {Where(e)} | {Who(e.Slot)} | {Cell(string.Join(" · ", (e.Answers ?? []).Select(a => $"{a.Key}: {a.Value}")))} |");
            sb.AppendLine();
            foreach (var g in s.Surveys.SelectMany(e => e.Answers ?? []).GroupBy(a => a.Key))
                sb.AppendLine($"- **{g.Key}**: {string.Join(", ", g.GroupBy(a => a.Value).OrderByDescending(x => x.Count()).Select(x => $"{x.Key} ×{x.Count()}"))}");
            sb.AppendLine();
        }

        foreach (PlaytestRunInfo run in s.Info.Runs)
        {
            sb.AppendLine($"## Run {run.Index}: {run.ScenarioTitle ?? run.RunId ?? "scene"}");
            sb.AppendLine();
            sb.AppendLine($"{run.Players}P · {string.Join(", ", run.Characters.Where(c => c.Length > 0).Select(Short).DefaultIfEmpty("no characters"))} · {run.Difficulty ?? "default difficulty"} · seed {run.Seed}" +
                          (run.Variant != null ? $" · **blind variant {run.Variant}**" : "") + $" · outcome **{run.Outcome ?? "unfinished"}** · {run.Seconds:0}s");
            if (run.Patches.Count > 0) sb.AppendLine($"Tuning: {string.Join("; ", run.Patches)}");
            if (!s.Runs.TryGetValue(run.Index, out TelemetryReport? t)) { sb.AppendLine(); sb.AppendLine("_No telemetry (the run didn't finish writing)._"); sb.AppendLine(); continue; }
            if (t.Tuning.Count > 0) sb.AppendLine($"Live tuning at the end: {string.Join(", ", t.Tuning.Select(k => $"{k.Key} {k.Value:0.##}"))}");
            sb.AppendLine();
            sb.AppendLine("| Wave | Type | Result | Time | Kills | Peak alive | " + string.Join(" | ", t.PlayerStats.Select(p => $"P{p.Slot + 1} dmg taken / min HP / downs")) + " | Pulse |");
            sb.AppendLine("|---|---|---|---|---|---|" + string.Concat(t.PlayerStats.Select(_ => "---|")) + "---|");
            foreach (WaveStats w in t.Waves)
            {
                string pulse = string.Join("; ", s.Log.Where(e => e.Kind == "pulse" && e.Run == run.Index && e.Wave == w.Index)
                    .Select(e => $"{Who(e.Slot)} {string.Join("/", (e.Answers ?? []).Values)}"));
                sb.AppendLine($"| W{w.Index + 1} {Short(w.Id)} | {w.Type} | {w.Result} | {w.Seconds:0}s | {w.Kills}/{w.Spawned} | {w.PeakAlive} | " +
                              string.Join(" | ", t.PlayerStats.Select(p => w.Players.FirstOrDefault(x => x.Slot == p.Slot) is WavePlayerStats wp
                                  ? $"{wp.DamageTaken:0} / {wp.MinHpShare:P0} / {wp.Downs}{(wp.CloseCalls > 0 ? $" ({wp.CloseCalls} close)" : "")}" : "-")) + $" | {pulse} |");
            }
            sb.AppendLine();
            foreach (PlayerStats p in t.PlayerStats)
            {
                sb.AppendLine($"**P{p.Slot + 1} {Short(p.Character ?? "")}** · level {p.Level} · {p.DamageDealt:0} dmg ({p.Dps:0}/s) · {p.Kills} kills · took {p.DamageTaken:0} in {p.HitsTaken} hits ({p.Dodged} dodged) · {p.Downs} downs ({p.Revived} back up) · {p.CloseCalls} close calls · {p.Dashes} dashes · earned {p.Earned}, spent {p.Spent}");
                sb.AppendLine($"- Damage by mode: {Pairs(p.DamageByMode)} · aim time: {string.Join(", ", p.AimShare.Select(a => $"{a.Key} {a.Value:P0}"))}" + (p.AvgTeammateDistance >= 0 ? $" · avg distance to nearest teammate {p.AvgTeammateDistance:0.0} u" : ""));
                sb.AppendLine($"- Weapons: {string.Join(", ", p.Weapons.Take(6).Select(w => $"{Short(w.Id)} {w.Share:P0} ({w.Kills} kills)"))}");
                sb.AppendLine($"- Hurt most by: {Pairs(p.TakenBy, 4)}" + (p.DownedBy.Count > 0 ? $" · downed by: {string.Join(", ", p.DownedBy.Select(d => $"{Short(d.Key)} ×{d.Value}"))}" : ""));
                sb.AppendLine($"- Final build: {string.Join(", ", p.Build.Weapons.Select(Short))} | items: {string.Join(", ", p.Build.Items.Select(Short))} | mutations: {string.Join(", ", p.Build.Mutations.Select(Short))}");
            }
            sb.AppendLine();
            sb.AppendLine("Enemies: " + string.Join(" · ", t.Enemies.Take(8).Select(e => $"{e.Display} {e.Kills}/{e.Spawned} killed, {e.DamageToPlayers:0} dmg to players, {e.AvgLifeSeconds:0.0}s avg life")));
            sb.AppendLine();
        }
        return sb.ToString();
    }

    /// <summary>A digest of every session under <paramref name="root"/> (newest first): the notes and survey tallies only.</summary>
    public static string Digest(string root)
    {
        var sb = new StringBuilder("# Playtest digest\n\n");
        foreach (string dir in Directory.GetDirectories(root).Where(d => File.Exists(Path.Combine(d, "session.json"))).OrderByDescending(d => d, StringComparer.Ordinal))
        {
            Session s = Read(dir);
            sb.AppendLine($"## {Path.GetFileName(dir)} ({s.Info.Runs.Count} runs, {s.Feedback.Count()} notes)");
            foreach (PlaytestEntry e in s.Feedback) sb.AppendLine($"- {Where(e)} {Who(e.Slot)} [{string.Join(", ", e.Tags ?? [])}] {Rating(e.Rating)} {e.Text} ({ContextLine(e)})");
            foreach (var g in s.Surveys.SelectMany(e => e.Answers ?? []).GroupBy(a => a.Key))
                sb.AppendLine($"- survey **{g.Key}**: {string.Join(", ", g.GroupBy(a => a.Value).OrderByDescending(x => x.Count()).Select(x => $"{x.Key} ×{x.Count()}"))}");
            sb.AppendLine();
        }
        return sb.ToString();
    }

    // ================================================================ HTML

    public static string Html(Session s)
    {
        var h = new StringBuilder();
        string title = $"Playtest {Path.GetFileName(s.Dir.TrimEnd('/', '\\'))}";
        h.Append("<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">");
        h.Append($"<title>{E(title)}</title><style>{Css}</style></head><body class=\"viz-root\"><main>");
        h.Append($"<h1>{E(title)}</h1><p class=\"sub\">Build {E(s.Info.Build)} · content {E(Short(s.Info.ContentFingerprint))} · started {s.Info.StartedUtc.ToLocalTime():yyyy-MM-dd HH:mm} · {s.Info.Runs.Count} run(s)</p>");

        // Headline tiles.
        var all = s.Runs.Values.ToList();
        h.Append("<section class=\"tiles\">");
        Tile(h, s.Feedback.Count(e => e.Kind == "note").ToString(Inv), "notes");
        Tile(h, s.Feedback.Count(e => e.Kind == "mark").ToString(Inv), "quick marks");
        Tile(h, s.Info.Runs.Count.ToString(Inv), "runs");
        Tile(h, all.Count(r => r.Outcome == "won").ToString(Inv) + " / " + all.Count.ToString(Inv), "runs won");
        Tile(h, all.Sum(r => r.PlayerStats.Sum(p => p.Downs)).ToString(Inv), "downs");
        Tile(h, Clock(s.Info.Runs.Sum(r => r.Seconds)), "time in runs");
        h.Append("</section>");

        // Feedback first: it's what the session was for.
        h.Append("<h2>Feedback</h2>");
        if (!s.Feedback.Any()) h.Append("<p class=\"muted\">No notes this session. Press F2 (or Start › NOTE) during play to leave one.</p>");
        foreach (PlaytestEntry e in s.Feedback)
        {
            h.Append($"<article class=\"note {(e.Kind == "mark" ? "mark" : "")}\">");
            if (e.Screenshot != null) h.Append($"<a href=\"{E(e.Screenshot)}\"><img src=\"{E(e.Screenshot)}\" alt=\"screenshot at {E(Where(e))}\" loading=\"lazy\"></a>");
            h.Append("<div>");
            h.Append($"<p class=\"meta\">{E(Where(e))} · {E(Who(e.Slot))}{(e.Rating is int r ? $" · <span class=\"rating\">{E(Rating(r))}</span>" : "")}</p>");
            if (e.Tags is { Length: > 0 }) h.Append("<p>" + string.Concat(e.Tags.Select(t => $"<span class=\"chip\">{E(t)}</span>")) + "</p>");
            h.Append($"<p class=\"text\">{E(e.Text ?? (e.Kind == "mark" ? "(quick mark)" : "(no text)"))}</p>");
            h.Append($"<p class=\"muted small\">{E(ContextLine(e))}{(e.Replay != null ? $" · <a href=\"{E(e.Replay)}\">replay snapshot</a>" : "")}</p>");
            h.Append("</div></article>");
        }

        if (s.Surveys.Any())
        {
            h.Append("<h2>Surveys</h2><div class=\"grid\">");
            foreach (var g in s.Surveys.SelectMany(e => e.Answers ?? []).GroupBy(a => a.Key))
            {
                var bars = g.GroupBy(a => a.Value).OrderByDescending(x => x.Count()).Select(x => (x.Key, (float)x.Count())).ToList();
                h.Append($"<figure><figcaption>{E(g.Key)}</figcaption>{Bars(bars, v => v.ToString("0", Inv))}</figure>");
            }
            h.Append("</div><table><thead><tr><th>When</th><th>Who</th><th>Answers</th></tr></thead><tbody>");
            foreach (PlaytestEntry e in s.Surveys)
                h.Append($"<tr><td>{E(Where(e))}</td><td>{E(Who(e.Slot))}</td><td>{E(string.Join(" · ", (e.Answers ?? []).Select(a => $"{a.Key}: {a.Value}")))}</td></tr>");
            h.Append("</tbody></table>");
        }

        foreach (PlaytestRunInfo run in s.Info.Runs)
        {
            h.Append($"<h2>Run {run.Index}: {E(run.ScenarioTitle ?? run.RunId ?? "scene")}</h2>");
            h.Append($"<p class=\"sub\">{run.Players}P · {E(string.Join(", ", run.Characters.Where(c => c.Length > 0).Select(Short).DefaultIfEmpty("no characters")))} · {E(run.Difficulty ?? "default difficulty")} · seed {run.Seed}" +
                     (run.Variant != null ? $" · blind variant <b>{E(run.Variant)}</b>" : "") + $" · <b>{E(run.Outcome ?? "unfinished")}</b> · {Clock(run.Seconds)}</p>");
            if (run.Patches.Count > 0) h.Append($"<p class=\"small\">Tuning: {E(string.Join("; ", run.Patches))}</p>");
            if (!s.Runs.TryGetValue(run.Index, out TelemetryReport? t)) { h.Append("<p class=\"muted\">No telemetry for this run.</p>"); continue; }
            if (t.Tuning.Count > 0) h.Append($"<p class=\"small\">Live tuning at the end: {E(string.Join(", ", t.Tuning.Select(k => $"{k.Key} {k.Value:0.##}")))}</p>");

            // Waves.
            h.Append("<table><thead><tr><th>Wave</th><th>Result</th><th class=\"num\">Time</th><th class=\"num\">Kills</th><th class=\"num\">Peak alive</th>");
            foreach (PlayerStats p in t.PlayerStats) h.Append($"<th class=\"num\">P{p.Slot + 1} taken</th><th class=\"num\">P{p.Slot + 1} min HP</th>");
            h.Append("<th>Pulse</th></tr></thead><tbody>");
            foreach (WaveStats w in t.Waves)
            {
                h.Append($"<tr><td>W{w.Index + 1} {E(Short(w.Id))} <span class=\"muted\">{E(w.Type)}</span></td><td>{E(w.Result)}</td><td class=\"num\">{Clock(w.Seconds)}</td><td class=\"num\">{w.Kills}</td><td class=\"num\">{w.PeakAlive}</td>");
                foreach (PlayerStats p in t.PlayerStats)
                {
                    WavePlayerStats? wp = w.Players.FirstOrDefault(x => x.Slot == p.Slot);
                    h.Append(wp == null ? "<td></td><td></td>" : $"<td class=\"num\">{wp.DamageTaken:0}{(wp.Downs > 0 ? $" <span class=\"warn\">({wp.Downs} down)</span>" : "")}</td><td class=\"num\">{wp.MinHpShare.ToString("P0", Inv)}</td>");
                }
                string pulse = string.Join("; ", s.Log.Where(e => e.Kind == "pulse" && e.Run == run.Index && e.Wave == w.Index).Select(e => $"{Who(e.Slot)} {string.Join("/", (e.Answers ?? []).Values)}"));
                h.Append($"<td>{E(pulse)}</td></tr>");
            }
            h.Append("</tbody></table>");

            h.Append("<div class=\"grid\">");
            var lost = t.Waves.Select(w => ($"W{w.Index + 1} {Short(w.Id)}", w.Players.Sum(p => p.DamageTaken))).ToList();
            if (lost.Count > 0) h.Append($"<figure><figcaption>Damage taken per wave (team)</figcaption>{Bars(lost, v => v.ToString("0", Inv))}</figure>");
            foreach (PlayerStats p in t.PlayerStats)
            {
                h.Append($"<figure><figcaption>P{p.Slot + 1} {E(Short(p.Character ?? ""))}: damage by weapon</figcaption>{Bars(p.Weapons.Take(8).Select(w => (Short(w.Id), w.Damage)).ToList(), v => v.ToString("0", Inv))}</figure>");
                if (p.TakenBy.Count > 0) h.Append($"<figure><figcaption>P{p.Slot + 1}: damage taken by source</figcaption>{Bars(p.TakenBy.Take(8).Select(k => (Short(k.Key), k.Value)).ToList(), v => v.ToString("0", Inv))}</figure>");
            }
            h.Append("</div>");

            // Players.
            h.Append("<table><thead><tr><th>Player</th><th class=\"num\">Level</th><th class=\"num\">Damage</th><th class=\"num\">DPS</th><th class=\"num\">Kills</th><th class=\"num\">Taken</th><th class=\"num\">Dodged</th><th class=\"num\">Downs</th><th class=\"num\">Close calls</th><th class=\"num\">Dashes</th><th>Damage by mode</th><th>Aim time</th></tr></thead><tbody>");
            foreach (PlayerStats p in t.PlayerStats)
                h.Append($"<tr><td>P{p.Slot + 1} {E(Short(p.Character ?? ""))}</td><td class=\"num\">{p.Level}</td><td class=\"num\">{p.DamageDealt:0}</td><td class=\"num\">{p.Dps:0}</td><td class=\"num\">{p.Kills}</td><td class=\"num\">{p.DamageTaken:0}</td><td class=\"num\">{p.Dodged}</td><td class=\"num\">{p.Downs}</td><td class=\"num\">{p.CloseCalls}</td><td class=\"num\">{p.Dashes}</td><td>{E(Pairs(p.DamageByMode))}</td><td>{E(string.Join(", ", p.AimShare.Where(a => a.Value > 0).Select(a => $"{a.Key} {a.Value.ToString("P0", Inv)}")))}</td></tr>");
            h.Append("</tbody></table>");

            // Enemies.
            h.Append("<table><thead><tr><th>Enemy</th><th class=\"num\">Spawned</th><th class=\"num\">Killed</th><th class=\"num\">Elites</th><th class=\"num\">Dmg to players</th><th class=\"num\">Avg life</th></tr></thead><tbody>");
            foreach (EnemyStats e in t.Enemies)
                h.Append($"<tr><td>{E(e.Display)}</td><td class=\"num\">{e.Spawned}</td><td class=\"num\">{e.Kills}</td><td class=\"num\">{e.Elites}</td><td class=\"num\">{e.DamageToPlayers:0}</td><td class=\"num\">{e.AvgLifeSeconds:0.0}s</td></tr>");
            h.Append("</tbody></table>");

            // Timeline, with this run's notes woven in.
            var lines = t.Timeline.Select(x => (x.Tick, Kind: x.Kind, Text: (x.Slot >= 0 ? "" : "") + x.Text))
                .Concat(s.Log.Where(e => e.Run == run.Index && e.Tick >= 0 && e.Kind is "note" or "mark" or "pulse" or "tune" or "console")
                             .Select(e => (e.Tick, Kind: e.Kind, Text: $"{Who(e.Slot)}: {e.Text ?? string.Join(" · ", (e.Answers ?? []).Select(a => $"{a.Key} {a.Value}"))}")))
                .GroupBy(x => (x.Tick, x.Kind, x.Text)).Select(g => g.First()) // a console line can be in both
                .OrderBy(x => x.Tick).ToList();
            h.Append("<details><summary>Timeline (" + lines.Count.ToString(Inv) + " entries)</summary><ol class=\"timeline\">");
            foreach (var x in lines) h.Append($"<li class=\"k-{E(x.Kind)}\"><span class=\"t\">{Clock(x.Tick / (float)Simulation.SimConstants.TickRate)}</span> <span class=\"kind\">{E(x.Kind)}</span> {E(x.Text)}</li>");
            h.Append("</ol></details>");
        }
        h.Append("<p class=\"muted small\">Generated by the playtest tools (docs/tech/playtest-tools.md). Raw data: session.json, log.jsonl, run-NN.telemetry.json, run-NN.replay.json.</p>");
        h.Append("</main></body></html>");
        return h.ToString();
    }

    /// <summary>One-series horizontal bars (inline SVG): ≤ 14 px marks, 4 px rounded data end, value at the tip, a hover title per bar.</summary>
    private static string Bars(IReadOnlyList<(string Label, float Value)> rows, Func<float, string> fmt)
    {
        if (rows.Count == 0) return "<p class=\"muted small\">No data.</p>";
        const float labelW = 130, plotW = 230, row = 22, bar = 14, valueW = 56;
        float max = Math.Max(1e-6f, rows.Max(r => r.Value));
        float height = rows.Count * row + 4;
        var sb = new StringBuilder($"<svg class=\"bars\" viewBox=\"0 0 {labelW + plotW + valueW} {height}\" role=\"img\" aria-label=\"bar chart\">");
        sb.Append($"<line x1=\"{labelW}\" y1=\"0\" x2=\"{labelW}\" y2=\"{height}\" class=\"axis\"/>");
        for (int i = 0; i < rows.Count; i++)
        {
            (string label, float v) = rows[i];
            float y = i * row + (row - bar) / 2 + 2, w = Math.Max(0f, v / max * plotW);
            string tip = $"{label}: {fmt(v)}";
            sb.Append($"<g><title>{E(tip)}</title>");
            sb.Append($"<rect x=\"0\" y=\"{F(i * row)}\" width=\"{F(labelW + plotW + valueW)}\" height=\"{row}\" class=\"hit\"/>");
            sb.Append($"<text x=\"{F(labelW - 6)}\" y=\"{F(y + bar - 3)}\" text-anchor=\"end\" class=\"lbl\">{E(Clip(label, 18))}</text>");
            if (w > 0) sb.Append($"<path d=\"{BarPath(labelW, y, w, bar)}\" class=\"mark\"/>");
            sb.Append($"<text x=\"{F(labelW + w + 4)}\" y=\"{F(y + bar - 3)}\" class=\"val\">{E(fmt(v))}</text></g>");
        }
        return sb.Append("</svg>").ToString();
    }

    /// <summary>A bar square at the baseline with a 4 px rounded data end.</summary>
    private static string BarPath(float x, float y, float w, float h)
    {
        float r = Math.Min(4f, Math.Min(w, h / 2));
        return $"M{F(x)},{F(y)}H{F(x + w - r)}Q{F(x + w)},{F(y)} {F(x + w)},{F(y + r)}V{F(y + h - r)}Q{F(x + w)},{F(y + h)} {F(x + w - r)},{F(y + h)}H{F(x)}Z";
    }

    private static void Tile(StringBuilder h, string value, string label) => h.Append($"<div class=\"tile\"><div class=\"v\">{E(value)}</div><div class=\"l\">{E(label)}</div></div>");

    private const string Css = """
        .viz-root{color-scheme:light;--surface-1:#ffffff;--surface-2:#f5f5f4;--text-primary:#191919;--text-secondary:#666666;--rule:#e2e2e0;--series-1:#257de0;--warn:#b54708;
          font:15px/1.45 system-ui,-apple-system,Segoe UI,sans-serif;background:var(--surface-1);color:var(--text-primary);margin:0}
        @media (prefers-color-scheme:dark){:root:where(:not([data-theme="light"])) .viz-root{color-scheme:dark;--surface-1:#191919;--surface-2:#232322;--text-primary:#efefef;--text-secondary:#9c9c9c;--rule:#3a3a38;--series-1:#338ced;--warn:#f79009}}
        main{max-width:1100px;margin:0 auto;padding:24px}
        h1{font-size:26px;margin:0 0 4px}h2{font-size:20px;margin:32px 0 8px;border-top:1px solid var(--rule);padding-top:16px}
        .sub,.muted{color:var(--text-secondary)}.small{font-size:13px}.warn{color:var(--warn)}
        .tiles{display:flex;flex-wrap:wrap;gap:12px;margin:16px 0}.tile{background:var(--surface-2);border-radius:8px;padding:10px 16px;min-width:110px}
        .tile .v{font-size:24px;font-weight:600;font-variant-numeric:tabular-nums}.tile .l{color:var(--text-secondary);font-size:13px}
        .note{display:flex;gap:16px;background:var(--surface-2);border-radius:8px;padding:12px;margin:10px 0}
        .note img{width:280px;max-width:40vw;border-radius:6px;display:block}.note p{margin:2px 0}.note .text{font-size:16px}
        .note.mark{opacity:.85}.meta{color:var(--text-secondary);font-size:13px}.rating{font-weight:600}
        .chip{display:inline-block;border:1px solid var(--rule);border-radius:999px;padding:0 8px;margin-right:4px;font-size:12px}
        table{border-collapse:collapse;width:100%;margin:12px 0;font-size:13px}th,td{text-align:left;padding:4px 8px;border-bottom:1px solid var(--rule);vertical-align:top}
        th{color:var(--text-secondary);font-weight:500}.num{text-align:right;font-variant-numeric:tabular-nums}
        .grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(420px,1fr));gap:8px 24px}
        figure{margin:8px 0}figcaption{font-size:13px;color:var(--text-secondary);margin-bottom:4px}
        svg.bars{width:100%;max-width:420px;height:auto;display:block}
        svg .mark{fill:var(--series-1)}svg .axis{stroke:var(--rule);stroke-width:1}svg .hit{fill:transparent}
        svg g:hover .hit{fill:var(--surface-2)}svg .lbl,svg .val{fill:var(--text-primary);font-size:11px;font-variant-numeric:tabular-nums}svg .lbl{fill:var(--text-secondary)}
        .timeline{font-size:13px;padding-left:20px}.timeline .t{font-variant-numeric:tabular-nums;color:var(--text-secondary)}
        .timeline .kind{display:inline-block;min-width:76px;color:var(--text-secondary)}.timeline .k-note,.timeline .k-mark{font-weight:600}
        .timeline .k-down{color:var(--warn)}
        """;

    // ================================================================ helpers

    private static string Where(PlaytestEntry e)
    {
        var parts = new List<string>();
        if (e.Run > 0) parts.Add($"run {e.Run}");
        if (e.Wave >= 0) parts.Add($"W{e.Wave + 1}" + (e.WaveId != null ? $" {Short(e.WaveId)}" : ""));
        if (e.Phase is "wave" && e.WaveSeconds > 0) parts.Add(Clock(e.WaveSeconds));
        else if (e.Phase != null) parts.Add(e.Phase);
        if (parts.Count == 0) parts.Add(Clock((float)e.At) + " into the session");
        return string.Join(" ", parts);
    }

    private static string ContextLine(PlaytestEntry e) =>
        e.Context == null ? "" : string.Join(" · ", e.Context.Where(kv => kv.Value.Length > 0).Select(kv => $"{kv.Key} {kv.Value}"));

    private static string Who(int slot) => slot >= 0 ? $"P{slot + 1}" : "team";
    private static string Rating(int? r) => r switch { null => "", -2 => "−− (bad)", -1 => "− (meh)", 0 => "○ (ok)", 1 => "+ (good)", 2 => "++ (great)", _ => r.Value.ToString(Inv) };
    private static string Pairs(Dictionary<string, float> d, int take = 6) => string.Join(", ", d.Take(take).Select(kv => $"{Short(kv.Key)} {kv.Value:0}"));
    private static string Short(string id) => id.Length == 0 ? "" : id[(id.IndexOf('/') + 1)..];
    private static string Clip(string s, int n) => s.Length <= n ? s : s[..(n - 1)] + "…";
    private static string Cell(string? s) => (s ?? "").Replace("|", "\\|").Replace("\n", " ");
    private static string Clock(float seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";
    private static string F(float v) => v.ToString("0.#", Inv);
    private static string E(string s) => WebUtility.HtmlEncode(s);
}
