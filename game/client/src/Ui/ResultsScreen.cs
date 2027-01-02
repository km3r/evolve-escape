using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Evolve.Core.Telemetry;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;
using CardKind = Evolve.Client.Ui.Kit.CardKind;
using ChipKind = Evolve.Client.Ui.Kit.ChipKind;
using FrameState = Evolve.Client.Ui.Kit.FrameState;
using TileState = Evolve.Client.Ui.Kit.TileState;

namespace Evolve.Client.Ui;

/// <summary>The results exit (ui-ux §19.3, user 2026-11-13): Retry · Character select · Main menu, no hold.</summary>
public enum ResultsAction { None, SameTeam, MainMenu, Retry }

/// <summary>
/// The research row of the results (ui-ux §20.4, M4 Issue 5): what <c>ProfileRules.Apply</c> returned, the balance before
/// and after, and whether it was saved. The lines come from the sim (never UI math).
/// </summary>
/// <param name="Next">The next goal after this run (<c>LabRules.Next</c>; M4 Issue 7), or null (everything unlocked, or read-only).</param>
public sealed record ResearchView(Evolve.Core.Profile.ApplyResult Applied, int Before, int After, bool Saved, bool ReadOnly, Evolve.Core.Profile.NextGoal? Next = null);

/// <summary>
/// The results screen (ui-ux.md §15; look: mockups.md §8, approved 2026-12-22): the outcome, the run track (one glyph per
/// slot), each player's weapons and strains, and the research earned. Ⓨ opens the player's whole build (the Breakdown
/// sheet, with RUN STATS as its last page), Ⓧ the research lines. One player's Ⓐ on an exit starts a named 2 s
/// countdown at 2P+ (Q-100 UQ-4); any Ⓑ cancels.
/// </summary>
public sealed partial class ResultsScreen
{
    private const double Guard = 1.0;

    private readonly CanvasLayer _layer;
    private readonly UiCanvas _canvas;
    private readonly MenuMouse _mouse = new();
    private const int AnywhereSpot = 100; // the exits are spots 0–2
    private readonly MenuEdges[] _e = [new(), new(), new(), new()];
    private World? _w;
    private double _time, _openedAt;
    private int _launchBy = -1;
    private double _launchAt;
    private string _toast = "";
    private double _toastUntil;
    /// <summary>The shared exit focus: 0 Retry, 1 Character select, 2 Main menu (§19.3).</summary>
    private int _focus, _focusBy = -1;
    private ResultsAction _launchKind = ResultsAction.None;
    private static readonly string[] ExitNames = ["RETRY", "CHARACTER SELECT", "MENU"];
    private static readonly ResultsAction[] ExitActions = [ResultsAction.Retry, ResultsAction.SameTeam, ResultsAction.MainMenu];

    /// <summary>Retry needs every run player still connected (§19.3: otherwise "use Character select").</summary>
    private bool RetryBlocked(World w, out int who)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (w.IsActive(p) && !IsConnected(p)) { who = p; return true; }
        who = -1;
        return false;
    }
    private readonly bool[] _details = new bool[SimConstants.MaxPlayers]; // Ⓨ Build: the player's Breakdown sheet
    private readonly bool[] _researchModal = new bool[SimConstants.MaxPlayers]; // Ⓧ Research: the lines behind the total (§20.4)

    private readonly BuildSheet[] _sheets = [new(), new(), new(), new()];

    /// <summary>What a player did over the run (damage, kills …), or null when nobody counted; read once, when the screen opens.</summary>
    public Func<int, PlayerStats?> StatsOf { get; set; } = _ => null;
    private readonly PlayerStats?[] _stats = new PlayerStats?[SimConstants.MaxPlayers];

    /// <summary>Where a player left the run ("W4"), for their column ("" = still in). Main notes it and resets it per run.</summary>
    public string[] LeftAt { get; } = ["", "", "", ""];

    public ResultsScreen(Node parent)
    {
        for (int i = 0; i < _sheets.Length; i++)
        {
            int p = i;
            _sheets[i].Extra = ("RUN STATS", (c, body) => StatsPage(c, body, p));
        }
        _layer = new CanvasLayer { Layer = 5, Visible = false };
        parent.AddChild(_layer);
        _canvas = new UiCanvas(c => _mouse.Paint(() => Paint(c)));
        _layer.AddChild(_canvas);
    }

    public bool Visible => _layer.Visible;

    /// <summary>For the self-test (RunMouseCheck).</summary>
    internal MenuMouse Mouse => _mouse;

    /// <summary>The device of each slot, for button glyphs.</summary>
    public Func<int, Evolve.Core.Input.DeviceId?> DeviceOf { get; set; } = _ => null;

    /// <summary>Whether a slot's controller is connected (a disconnect cancels the countdown, §15.4).</summary>
    public Func<int, bool> IsConnected { get; set; } = _ => true;

    /// <summary>The final boss's name as the HUD saw it (results name who withdrew).</summary>
    public string BossName { get; set; } = "";

    private ResearchView? _research;
    /// <summary>The NEW UNLOCK card is up (ui-ux §20.4): the first A or B from any player only closes it.</summary>
    private bool _cardOpen;
    /// <summary>The step of the ladder this run opened has its own window, before the card for anything else (Q-230).</summary>
    private bool _stepOpen;

    /// <summary>
    /// The run's research and challenges (set once the profile has applied the run; null until then). A challenge that
    /// unlocked something opens the NEW UNLOCK card; a new subject moves the exit focus to CHARACTER SELECT (§20.4).
    /// </summary>
    public ResearchView? Research
    {
        get => _research;
        set
        {
            _research = value;
            string[] unlocked = value == null ? [] : [.. value.Applied.NewUnlocks];
            _stepOpen = value?.Applied.OpenedStep != null;
            _cardOpen = unlocked.Length > 0 || _stepOpen;
            if (_stepOpen || _w != null && unlocked.Any(_w.Content.HasCharacter)) _focus = 1; // Retry would play the same step with the same characters
        }
    }

    /// <summary>The challenges the results show (§20.4): 1P up to 2, 2P+ 1.</summary>
    private IReadOnlyList<Evolve.Core.Profile.ChallengeOutcome> ChallengeHighlights(int n) =>
        _research is ResearchView r && r.Applied.NoResearch == null
            ? Evolve.Core.Profile.ChallengeRules.Highlights(r.Applied.Challenges, n == 1 ? 2 : 1)
            : [];

    /// <summary>"Steady Hand ✓ COMPLETE · by P3" (never "failed").</summary>
    private static string ChallengeLine(Evolve.Core.Profile.ChallengeOutcome o, int n) =>
        o.Completed ? $"{o.Display} ✓ COMPLETE" + (o.Slot >= 0 && n > 1 ? $" · by {Ui.ShapeMark(o.Slot)} P{o.Slot + 1}" : "")
        : $"{o.Display} · {o.Text}" + (o.After != o.Before ? " (this run)" : "");

    private static string StepLine(DifficultyDef d) => d.NewHere.Length > 0 ? $"{d.Display} is open: {d.NewHere}" : $"{d.Display} is open";

    private string NewUnlockLine() =>
        _research is ResearchView r && (r.Applied.OpenedStep is DifficultyDef step ? new[] { StepLine(step) } : []).Concat(r.Applied.Challenges.SelectMany(c => c.Lines)).ToArray() is { Length: > 0 } lines
            ? "★ NEW UNLOCK: " + string.Join(" · ", lines)
            : "";

    /// <summary>Why the total isn't what the profile holds (shown in place of the next goal).</summary>
    private static string ResearchNote(ResearchView r) =>
        r.ReadOnly ? "not saved: this profile is from a newer version"
        : !r.Saved ? "couldn't save · will retry at the main menu"
        : "";

    /// <summary>The line under the total: a save problem, else what research buys next (§20.4, M4 Issue 7), else that it's kept.</summary>
    private string NextLine() => _research is not ResearchView r || r.Applied.NoResearch != null ? ""
        : ResearchNote(r) is { Length: > 0 } note ? char.ToUpperInvariant(note[0]) + note[1..]
        : r.Next is Evolve.Core.Profile.NextGoal next ? next.Text
        : _w is World w && w.RunOutcome == RunOutcome.Lost ? "Research is kept, win or lose." : "";

    /// <summary>Ⓧ Research (ui-ux §20.4): where the total came from (≤ 5 lines, the rest merged), before → after, and what's next.</summary>
    private void ResearchLines(UiCanvas c, Rect2 b)
    {
        if (_research is not ResearchView r) return;
        float x = b.Position.X, w = b.Size.X, y = b.Position.Y;
        if (r.Applied.NoResearch is string why) { TextBlock(c, b, why, TBody, Ui.Txt); return; }
        var lines = r.Applied.Lines.ToList();
        if (lines.Count > 5)
            lines = [.. lines.Take(4), new Evolve.Core.Profile.ResearchLine("other", "Other", lines.Skip(4).Sum(l => l.Amount))];
        foreach (Evolve.Core.Profile.ResearchLine l in lines)
        {
            string amount = l.Key == "floor" ? $"→ {r.Applied.Research}" : (l.Amount >= 0 ? "+" : "−") + Math.Abs(l.Amount);
            // The label gets what the amount leaves and wraps (a 295 px column cut "Minimum for a lost run", F5).
            float aw = Ui.Width(amount, TMin, Ui.Bold);
            Ui.Text(c, new Vector2(b.End.X - aw, y), amount, TMin, Ui.Txt, Ui.Bold);
            foreach (string line in Ui.Wrap(l.Label, TMin, w - aw - S3, 2)) { Ui.Text(c, new Vector2(x, y), line, TMin, Ui.Txt2, null, w - aw - S3); y += Line(TMin); }
            y += S1;
        }
        y += S1;
        c.DrawLine(new Vector2(x, y), new Vector2(b.End.X, y), Ui.Rule, 1);
        y += S2;
        Ui.Text(c, new Vector2(x, y), $"Total  {r.Before} → {r.After}", TBody, Ui.Txt, Ui.Bold, w);
        y += Line(TBody) + S2;
        if (NextLine() is { Length: > 0 } next) TextBlock(c, new Rect2(x, y, w, b.End.Y - y), next, TMin, Ui.Txt2);
    }

    /// <summary>The run's numbers, in the order they matter; the 1P screen shows the first three.</summary>
    private List<(string Name, string Value)> RunStats(int p)
    {
        if (_stats[p] is not PlayerStats s || _w is not World w) return [];
        string N(float v) => v.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);
        string best = "—";
        if (s.Weapons.Where(x => x.Damage > 0).MaxBy(x => x.Damage) is WeaponStats top && w.Content.HasWeapon(top.Id))
        {
            best = w.Content.Weapon(top.Id).ShortDisplay;
            for (int i = 0; i < w.WeaponCount(p); i++)
                if (w.Content.WeaponList[w.WeaponAt(p, i).Weapon] is WeaponDef d && d.Id == top.Id) { best += $" {(Ui.IsEvolved(d.Tags) ? "E" : "T")}{w.WeaponAt(p, i).Tier}"; break; }
        }
        return [("Damage dealt", N(s.DamageDealt)), ("Kills", N(s.Kills)), ("Best weapon", best), ("HP healed", N(s.Healed)), ("Revived", N(s.Revived)), ("Money spent", N(s.Spent))];
    }

    /// <summary>One run stat on a line: its name, and its value at the right. Returns the height.</summary>
    private static float StatRow(CanvasItem c, Vector2 at, float w, string name, string value)
    {
        float vw = Ui.Width(value, TMin, Ui.Bold);
        Ui.Text(c, at, name, TMin, Ui.Txt2, null, w - vw - S2);
        Ui.Text(c, at + new Vector2(w - vw, 0), value, TMin, Ui.Txt, Ui.Bold);
        return Line(TMin);
    }

    /// <summary>The build sheet's last page: all six run stats.</summary>
    private void StatsPage(CanvasItem c, Rect2 b, int p)
    {
        List<(string Name, string Value)> stats = RunStats(p);
        if (stats.Count == 0) { TextBlock(c, b, "Nothing was counted this run.", TBody, Ui.Txt2); return; }
        if (b.Size.X < 600) // a player's column: plain rows
        {
            float y = b.Position.Y;
            foreach ((string name, string value) in stats) y += StatRow(c, new Vector2(b.Position.X, y), b.Size.X, name, value) + S1;
            return;
        }
        float tw = (b.Size.X - 2 * S2) / 3, th = Line(TMin) + Line(TNum) + S2;
        for (int i = 0; i < stats.Count; i++)
            StatTile(c, new Rect2(b.Position + new Vector2(i % 3 * (tw + S2), i / 3 * (th + S2)), new Vector2(tw, th)), stats[i].Name, stats[i].Value, false, [], Kit.LinkState.None);
    }

    /// <summary>What the NEW UNLOCK card says per challenge: what it is, who did it, where it shows up.</summary>
    private List<(string Id, string Name, string By, string Where)> CardEntries(World w)
    {
        var list = new List<(string, string, string, string)>();
        if (_research is not ResearchView r) return list;
        foreach (Evolve.Core.Profile.ChallengeOutcome o in r.Applied.Challenges.Where(o => o.Unlocked.Length > 0))
        {
            string by = (o.Slot >= 0 ? $"completed by {Ui.ShapeMark(o.Slot)} P{o.Slot + 1}" : "completed") + $" · {o.Display}";
            string id = o.Unlocked.FirstOrDefault(w.Content.HasCharacter) ?? o.Unlocked[0];
            list.Add((id, string.Join(" · ", o.Lines.Select(l => l.Replace(" unlocked", "", StringComparison.Ordinal))), by,
                w.Content.HasCharacter(id) ? "Playable now in character select" : "In shops and level-ups from your next run"));
        }
        return list;
    }

    /// <summary>The NEW UNLOCK card (mockups.md §8): the subject's portrait when there is one, its name, who did it, Ⓐ OK.</summary>
    private void UnlockCard(UiCanvas c, World w)
    {
        var all = new Rect2(-3000, -3000, Ui.W + 6000, Ui.H + 6000);
        c.DrawRect(all, Ui.ScrimModal);
        _mouse.Cover();
        _mouse.Spot(all, AnywhereSpot); // a click anywhere is OK
        Ui.Probe?.Cover(c, new Rect2(0, 0, Ui.W, Ui.H)); // the screen under the card is out of play (text-fit probe)
        if (_stepOpen && _research?.Applied.OpenedStep is DifficultyDef opened) { StepWindow(c, w.Content, opened); return; }
        var entries = CardEntries(w);
        CharacterDef? subject = entries.Select(e => w.Content.CharacterList.FirstOrDefault(x => x.Id == e.Id)).FirstOrDefault(x => x != null);
        float hintH = HintH, text = 600 - 2 * S4 - (subject != null ? 128 + S4 : 0), need = 0;
        foreach (var e in entries) need += Ui.Wrap(e.Name, TNum, text, 3, Ui.Bold).Count * Line(TNum) + Ui.Wrap(e.By, TMin, text, 2, Ui.Bold).Count * Line(TMin) + S1 + Ui.Wrap(e.Where, TBody, text, 2).Count * Line(TBody) + S3;
        float h = Math.Clamp(need + Line(TLabel) + S5 + hintH + S5, 300, 720);
        var r = new Rect2(340, (Ui.H - h) / 2, 600, h);
        Rect2 b = Modal(c, r, "NEW UNLOCK", 0, 1, true);
        Ticks(c, r);
        float x = b.Position.X, y = b.Position.Y;
        if (subject != null)
        {
            SelectScreen.Figure(c, w.Content, subject, new Rect2(x, y, 128, 128), false);
            x += 128 + S4;
        }
        foreach (var e in entries)
        {
            foreach (string line in Ui.Wrap(e.Name, TNum, text, 3, Ui.Bold)) { Ui.Text(c, new Vector2(x, y), line, TNum, Ui.Txt, Ui.Bold, text); y += Line(TNum); }
            foreach (string line in Ui.Wrap(e.By, TMin, text, 2, Ui.Bold)) { Ui.Text(c, new Vector2(x, y), line, TMin, Ui.Txt2, Ui.Bold, text); y += Line(TMin); }
            y += S1;
            foreach (string line in Ui.Wrap(e.Where, TBody, text, 2)) { Ui.Text(c, new Vector2(x, y), line, TBody, Ui.Txt, null, text); y += Line(TBody); }
            y += S3;
        }
        HintBar(c, new Rect2(b.Position.X, b.End.Y - hintH, b.Size.X, hintH), [("A", "OK")], Ui.IsKeyboard(DeviceOf(0)));
    }

    /// <summary>A new step of the ladder: what it brings, and where to pick it.</summary>
    private void StepWindow(UiCanvas c, ContentSet content, DifficultyDef d)
    {
        const float wide = 720;
        string intro = Evolve.Core.Profile.LadderRules.Beside(content, d, -1) is DifficultyDef beaten ? $"You beat {beaten.Display}. New on {d.Display}:" : "";
        float head = Line(TLabel) + S2 + S3 + S2, foot = HintH + S3, most = Ui.H - 48 - head - foot;
        float need = StepCard.Need(content, d, wide - 2 * S4, most, intro, StepWhere), h = head + need + foot;
        var r = new Rect2((Ui.W - wide) / 2, (Ui.H - h) / 2, wide, h);
        Rect2 b = Modal(c, r, $"{d.Display.ToUpperInvariant()} UNLOCKED", 0, 1, true);
        Ticks(c, r);
        StepCard.Draw(c, content, d, new Rect2(b.Position, new Vector2(b.Size.X, need)), intro, StepWhere);
        HintBar(c, new Rect2(b.Position.X, b.End.Y - HintH, b.Size.X, HintH), [("A", "OK")], Ui.IsKeyboard(DeviceOf(0)));
    }

    private const string StepWhere = "Pick it in Run setup, on character select.";

    /// <summary>The run was abandoned from the pause menu: the header says so (pause-menu §7, Q-132). Main resets it per run.</summary>
    public bool Abandoned { get; set; }

    public void Open(World w)
    {
        _w = w;
        Research = null; // the caller sets it once the profile has applied the run
        (_cardOpen, _stepOpen) = (false, false);
        OpenEnding(w);
        _layer.Visible = true;
        _openedAt = _time;
        _launchBy = -1;
        _focus = RetryBlocked(w, out _) ? 1 : 0;
        _focusBy = -1;
        for (int p = 0; p < SimConstants.MaxPlayers; p++) { _stats[p] = w.IsActive(p) ? StatsOf(p) : null; _sheets[p].Reset(); }
        _launchKind = ResultsAction.None;
        Array.Clear(_details);
        Array.Clear(_researchModal);
        foreach (MenuEdges e in _e) e.Reset();
    }

    public void Close()
    {
        if (_layer.Visible) BuildModels.Release(); // the characters and weapons it showed
        _layer.Visible = false;
    }

    /// <summary>Text-fit probe (self-test): past the input guard, with the NEW UNLOCK card, the research lines or the builds (on a page) up.</summary>
    internal void ProbeState(bool card, bool research, bool details, int page = 0, bool step = false)
    {
        _openedAt = _time - 2 * Guard;
        _ending = null;
        (_cardOpen, _stepOpen) = (card || step, step);
        for (int p = 0; p < SimConstants.MaxPlayers; p++) { _researchModal[p] = research; _details[p] = details; _sheets[p].Reset(); for (int i = 0; i < page; i++) _sheets[p].Page(+1); }
        _canvas.QueueRedraw();
    }

    private readonly Queue<string>[] _script = [new(), new(), new(), new()];

    /// <summary>Scripted presses for a slot after the input guard (agents' screenshots): "Y", "wait:0.5 A".</summary>
    public void Script(int slot, string keys)
    {
        foreach (string k in keys.Split(' ', StringSplitOptions.RemoveEmptyEntries)) _script[slot].Enqueue(k);
    }

    /// <summary>Per frame while open. Returns what the players chose.</summary>
    public ResultsAction Update(double delta, Func<int, MenuButtons> buttons)
    {
        _time += delta;
        if (!Visible || _w is not World w) return ResultsAction.None;
        _canvas.QueueRedraw();
        float launch = w.Run is RunView rv ? w.Content.Run(rv.Id).ResultsLaunchSeconds : 2f;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (_launchBy >= 0 && w.IsActive(p) && !IsConnected(p))
            {
                _launchBy = -1;
                _toast = $"P{p + 1}'s controller disconnected";
                _toastUntil = _time + 2;
            }
        _mouse.Update(_canvas, true);
        Func<int, MenuButtons> keys = buttons;
        buttons = p =>
        {
            MenuButtons held = keys(p);
            if (DeviceOf(p) is { Kind: Evolve.Core.Input.DeviceKind.KeyboardMouse } && !held.Suppressed) _mouse.Press(ref held);
            return held;
        };
        if (_ending != null) { UpdateEnding(w, delta, buttons); return ResultsAction.None; }
        bool cardClosed = false;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!w.IsActive(p)) continue;
            MenuEdges e = _e[p];
            if (_time - _openedAt >= Guard && _script[p].Count > 0 && !_script[p].Peek().StartsWith("wait", StringComparison.Ordinal))
                e.Inject(_script[p].Dequeue().ToLowerInvariant() switch { "a" => Btn.A, "b" => Btn.B, "x" => Btn.X, "y" => Btn.Y, "lb" => Btn.LB, "rb" => Btn.RB, "up" => Btn.Up, "down" => Btn.Down, "left" => Btn.Left, "right" => Btn.Right, _ => Btn.Start });
            else if (_time - _openedAt >= Guard && _script[p].Count > 0) _script[p].Dequeue();
            e.Update(buttons(p), (float)delta);
            if (_mouse.Active && DeviceOf(p) is { Kind: Evolve.Core.Input.DeviceKind.KeyboardMouse })
            {
                if (_details[p]) _sheets[p].Point(_mouse.At);
                else if (!_cardOpen && !_researchModal[p] && _launchBy < 0 && _mouse.Over is >= 0 and < 3 and var exit) (_focus, _focusBy) = (exit, p);
            }
            if (_time - _openedAt < Guard) continue; // mashing from the fight can't skip the screen
            if (_cardOpen)
            {
                if (IsConnected(p) && (e.Pressed(Btn.A) || e.Pressed(Btn.B)) && !cardClosed)
                {
                    cardClosed = true;
                    (_cardOpen, _stepOpen) = (_stepOpen && CardEntries(w).Count > 0, false); // the step first, then what else is new
                }
                continue; // the exits are inert under the card
            }
            if (cardClosed) continue; // the press that closed the card is swallowed for everyone this frame
            if (_details[p]) // the sheet takes this player's input; Ⓨ turns its detail while there is more, else it closes like Ⓑ
            {
                if (e.Pressed(Btn.B) || !_sheets[p].Update(e) && e.Pressed(Btn.Y)) _details[p] = false;
                continue;
            }
            if (_researchModal[p]) { if (e.Pressed(Btn.B) || e.Pressed(Btn.X)) _researchModal[p] = false; continue; }
            if (e.Pressed(Btn.Y)) { _sheets[p].Reset(); _details[p] = true; continue; }
            if (e.Pressed(Btn.X) && _research != null) { _researchModal[p] = true; continue; }
            if (!IsConnected(p)) continue; // a disconnected slot can't start or cancel anything
            if (e.Pressed(Btn.B) && _launchBy >= 0)
            {
                _launchBy = -1;
                _launchKind = ResultsAction.None;
                _toast = $"P{p + 1} cancelled";
                _toastUntil = _time + 2;
                continue;
            }
            if (_launchBy < 0 && e.StepX != 0)
            {
                _focus = Math.Clamp(_focus + e.StepX, 0, 2); // no wrap
                _focusBy = p;
            }
            else if (e.Pressed(Btn.A) && _launchBy < 0)
            {
                ResultsAction chosen = ExitActions[_focus];
                if (chosen == ResultsAction.Retry && RetryBlocked(w, out int who))
                {
                    _toast = $"P{who + 1} left the run · use Character select";
                    _toastUntil = _time + 2;
                    continue;
                }
                if (w.Setup.PlayerCount == 1) return chosen; // solo: at once
                _launchBy = p;
                _launchKind = chosen;
                _launchAt = _time;
            }
        }
        if (_launchBy >= 0 && _time - _launchAt >= launch) return _launchKind;
        return ResultsAction.None;
    }

    /// <summary>Headless check (self-test): the screen builds its text for this world without error. Returns lines drawn.</summary>
    public int Exercise(World w)
    {
        var lines = new List<string> { Outcome(w), string.Join(" ", Track(w).Select(t => t.Text)), NextLine(), NewUnlockLine() };
        lines.AddRange(ChallengeHighlights(w.Setup.PlayerCount).Select(o => ChallengeLine(o, w.Setup.PlayerCount)));
        if (_stepOpen && _research?.Applied.OpenedStep is DifficultyDef d) lines.AddRange(d.Brings.SelectMany(n => new[] { n.Title, n.Text }));
        if (_cardOpen) lines.AddRange(CardEntries(w).SelectMany(e => new[] { e.Name, e.By, e.Where }));
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (w.IsActive(p)) lines.AddRange(Enumerable.Range(0, w.WeaponCount(p)).Select(i => w.Content.WeaponList[w.WeaponAt(p, i).Weapon].ShortDisplay));
        return lines.Count(l => l.Length > 0);
    }

    // ------------------------------------------------------------------ text

    private static string Clock(int ticks)
    {
        int s = ticks / SimConstants.TickRate;
        return $"{s / 60}:{s % 60:00}";
    }

    private string _bossName => BossName;

    private string Outcome(World w)
    {
        RunView run = w.Run!.Value;
        RunSlot last = w.SlotAt(Math.Min(run.WaveIndex, run.WaveCount - 1));
        string biome = last.BiomeId is string b ? w.Content.Biome(b).Display : "the run";
        string boss = _bossName.Length > 0 ? _bossName : "the boss";
        string head = Abandoned ? $"RUN ABANDONED · {ObjectiveHud.SlotLabel(w, Math.Min(run.WaveIndex, run.WaveCount - 1))} of {biome}" : w.RunOutcome switch
        {
            RunOutcome.Cleared => $"{biome.ToUpperInvariant()} CLEARED",
            RunOutcome.Survived => $"{biome.ToUpperInvariant()} SURVIVED · {boss} withdrew",
            _ => $"RUN OVER · lost in {ObjectiveHud.SlotLabel(w, Math.Min(run.WaveIndex, run.WaveCount - 1))} of {biome}",
        };
        string difficulty = ObjectiveHud.DifficultyWord(w);
        return difficulty.Length > 0 ? $"{head} · {Clock(w.RunTicks)} · {difficulty}" : $"{head} · {Clock(w.RunTicks)}";
    }

    /// <summary>"W1 ⧗✓ W2 ✕✓ ◇★◎ W3 ⊛✓ ♜✓ …": wave glyph + ✓ cleared / ✗ failed or lost / · not reached; choice points ◇ + the reward.</summary>
    private static List<(string Text, bool Dim)> Track(World w)
    {
        var parts = new List<(string, bool)>();
        for (int i = 0; i < w.SlotOutcomes.Count; i++)
        {
            RunSlot s = w.SlotAt(i);
            SlotOutcome o = w.SlotOutcomes[i];
            if (o.Result == SlotResult.NotReached) { parts.Add(("·", true)); continue; }
            WaveTypeDef t = w.Content.Wave(w.WaveIdAt(i)).Type;
            string mark = o.Result switch { SlotResult.Cleared => "✓", _ => "✗" };
            if (s.IsChoice && o.Branch >= 0 && w.BranchAt(i, o.Branch).Reward is string rid)
            {
                CompiledBranchReward r = w.Content.BranchReward(rid);
                if (!r.IsNone) parts.Add((r.Def.Icon, false));
            }
            parts.Add((s.Role != null ? $"{t.Icon} {mark}" : $"{ObjectiveHud.SlotLabel(w, i)} {t.Icon}{mark}", o.Result != SlotResult.Cleared));
        }
        return parts;
    }

    // ------------------------------------------------------------------ drawing (mockups.md §8)

    private const float X0 = 38, X1 = 1242, ExitY = 688;
    private static float HintH => MathF.Max(32, Line(TMin) + 8);

    private void Paint(UiCanvas c)
    {
        if (_w is not World w || !Visible) return;
        int n = w.Setup.PlayerCount;
        using var text = Ui.TextFor(n); // Q-182
        if (_ending is Evolve.Core.Content.EndingDef ending) { PaintEnding(c, w, ending); return; }
        Backdrop(c, new Vector2(Ui.W, Ui.H));
        // Header: the outcome, then the run track (it wraps at large text).
        float titleW = X1 - X0;
        Ui.Block title = Ui.Layout(Outcome(w), TTitle, titleW, Line(TTitle), Ui.Bold, 1);
        Ui.Draw(c, new Vector2(X0, 24), title, Ui.Txt, titleW);
        float trackH = MathF.Max(36, Line(TMin) + 10), rowY = 24 + Line(TTitle) + S1, tx = X0;
        foreach ((string part, bool dim) in Track(w))
        {
            float tw = Ui.Width(part, TMin, Ui.Bold) + S5;
            if (tx + tw - S5 > X1) { tx = X0; rowY += Line(TMin); }
            Ui.TextMid(c, new Vector2(tx, rowY), trackH, part, TMin, dim ? Ui.Txt2 : Ui.Txt, Ui.Bold);
            tx += tw;
        }
        float top = MathF.Max(124, rowY + trackH + S3), bottom = ExitY - S4;
        if (n == 1) Solo(c, w, top, bottom); else Team(c, w, n, top, bottom);
        Exits(c, w, n);
        if (n == 1 && _details[0])
        {
            // The whole build, over everything but its own hints.
            Backdrop(c, new Vector2(Ui.W, Ui.H));
            _mouse.Cover();
            Ui.Probe?.Cover(c, new Rect2(0, 0, Ui.W, Ui.H));
            _sheets[0].Draw(c, new Rect2(X0, 24, X1 - X0, 776 - HintH - S3 - 24), w, 0, SheetSize.Wide);
            HintBar(c, new Rect2(X0, 776 - HintH, X1 - X0, HintH), _sheets[0].Hints(), Ui.IsKeyboard(DeviceOf(0)));
        }
        if (_cardOpen && _time - _openedAt >= Guard) UnlockCard(c, w);
    }

    /// <summary>1P: the weapons and strain rings; the research total and three run stats on the right.</summary>
    private void Solo(UiCanvas c, World w, float top, float bottom)
    {
        // Who you were and what you built: your character in its implants, the weapons, strains, then every serum and item.
        const float width = 768, bodyW = 236;
        Body(c, w, 0, new Rect2(X0, top, bodyW, MathF.Min(bottom - top, bodyW / BuildModels.BodyAspect)));
        float bx0 = X0 + bodyW + S5, bw0 = width - bodyW - S5, y = top, tw = (bw0 - S2) / 2, rows0 = Math.Max(2, (w.WeaponCount(0) + 1) / 2);
        y += Caps(c, new Vector2(bx0, y), "WEAPONS", bw0) + S1;
        float th = MathF.Min(168, (bottom - y - 2 * (IconCard + S4) - IconCard - (rows0 - 1) * S2) / rows0);
        y += Tiles(c, w, 0, new Vector2(bx0, y), tw, th, S2) + S4;
        if (w.Mutations(0).Count > 0) { Rings(c, w, 0, new Vector2(bx0, y), IconCard, S5, bw0, 99); y += IconCard + S4; }
        Owned(c, w, 0, new Rect2(bx0, y, bw0, bottom - y));

        float rx = 830, rw = X1 - 830, ry = top;
        if (_researchModal[0])
        {
            var r = new Rect2(rx, top, rw, bottom - top);
            Rect2 b = Modal(c, r, "RESEARCH DATA", 0, 1, false);
            ResearchLines(c, new Rect2(b.Position, new Vector2(b.Size.X, b.Size.Y - HintH - S1)));
            HintBar(c, new Rect2(b.Position.X, b.End.Y - HintH, b.Size.X, HintH), [("B", "Back")], Ui.IsKeyboard(DeviceOf(0)));
            return;
        }
        Chip(c, new Vector2(rx, ry), ChipKind.Research, "RESEARCH DATA", G.Chip);
        ry += ChipH + S1;
        if (_research is ResearchView res)
        {
            if (res.Applied.NoResearch is string why) ry += TextBlock(c, new Rect2(rx, ry, rw, Line(TBody) * 3), why, TBody, Ui.Txt) + S2;
            else
            {
                Ui.Text(c, new Vector2(rx, ry), $"+{res.Applied.Research}", TDisplay, Ui.Txt, Ui.Bold, rw);
                ry += Line(TDisplay) + S1;
                if (NextLine() is { Length: > 0 } next) ry += TextBlock(c, new Rect2(rx, ry, rw, Line(TMin) * 2), next, TMin, Ui.Txt, Ui.Bold) + S2;
                foreach (Evolve.Core.Profile.ChallengeOutcome o in ChallengeHighlights(1))
                    ry += TextBlock(c, new Rect2(rx, ry, rw, Line(TMin) * 2), ChallengeLine(o, 1), TMin, o.Completed ? Ui.Txt : Ui.Txt2) + S1;
                if (!_cardOpen && NewUnlockLine() is { Length: > 0 } nu) ry += TextBlock(c, new Rect2(rx, ry, rw, Line(TMin) * 3), nu, TMin, Ui.Txt, Ui.Bold) + S1;
            }
        }
        List<(string Name, string Value)> stats = [.. RunStats(0).Take(3)];
        if (stats.Count == 0) return;
        ry += S5;
        var box = new Rect2(rx, ry, rw, (Line(TMin) + S1) * (stats.Count + 1) + S3 * 2);
        Ui.Box(c, box, Ui.Panel, Ui.LineFrame, Hair, RMd);
        float yy = box.Position.Y + S3, bx = rx + S3, bw = rw - 2 * S3;
        yy += Caps(c, new Vector2(bx, yy), "RUN STATS", bw) + S1;
        foreach ((string name, string value) in stats) yy += StatRow(c, new Vector2(bx, yy), bw, name, value) + S1;
    }

    /// <summary>2P+: the research band, then a column per player with their weapons and top strains; Ⓨ and Ⓧ open in it.</summary>
    private void Team(UiCanvas c, World w, int n, float top, float bottom)
    {
        float bandH = MathF.Max(Line(TMin) * 2 + S3, 68), right = X1 - S3;
        Ui.Box(c, new Rect2(X0, top, X1 - X0, bandH), Ui.Strip, Ui.LineFrame, Hair, RSm);
        if (_research is ResearchView res)
        {
            string? why = res.Applied.NoResearch;
            float bx = X0 + S3 + Chip(c, new Vector2(X0 + S3, top + (bandH - ChipH) / 2), ChipKind.Research, why != null ? "RESEARCH DATA" : $"+{res.Applied.Research}", G.Chip) + S4;
            var highlights = ChallengeHighlights(n);
            string one = why ?? NextLine();
            string two = !_cardOpen && NewUnlockLine() is { Length: > 0 } nu ? nu : highlights.Count > 0 ? ChallengeLine(highlights[0], n) : "";
            int rows = (one.Length > 0 ? 1 : 0) + (two.Length > 0 ? 1 : 0);
            float by = top + (bandH - Line(TMin) * rows) / 2;
            if (one.Length > 0) { Ui.Text(c, new Vector2(bx, by), one, TMin, Ui.Txt, Ui.Bold, right - bx); by += Line(TMin); }
            if (two.Length > 0) Ui.Text(c, new Vector2(bx, by), two, TMin, Ui.Txt2, null, right - bx);
        }
        float cy = top + bandH + S3;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!w.IsActive(p)) continue;
            var col = new Rect2(X0 + p * 303, cy, 295, bottom - cy);
            bool kb = Ui.IsKeyboard(DeviceOf(p)), left = w.HasLeft(p), gone = !IsConnected(p);
            if (_details[p] || _researchModal[p])
            {
                // Over the player's own column, down to its hint row.
                Ui.Box(c, col, Ui.Panel, Ui.PlayerColor(p), FrameW, RMd);
                var hint = new Rect2(col.Position.X + S3, col.End.Y - S2 - HintH, col.Size.X - 2 * S3, HintH);
                var r = new Rect2(col.Position + new Vector2(FrameW, FrameW), new Vector2(col.Size.X - 2 * FrameW, hint.Position.Y - S1 - col.Position.Y - FrameW));
                if (_details[p]) _sheets[p].Draw(c, r, w, p, SheetSize.Column);
                else ResearchLines(c, Modal(c, r, "RESEARCH DATA", 0, 1, false));
                HintBar(c, hint, _details[p] ? _sheets[p].Hints() : [("B", "Back")], kb);
                continue;
            }
            string words = left ? LeftAt[p].Length > 0 ? $"Left at {LeftAt[p]}" : "Left the run" : gone ? "Controller disconnected" : "";
            Rect2 b = PlayerFrame(c, col, p, words.Length > 0 ? FrameState.Disconnected : FrameState.Active, BuildSheet.CharacterName(w.Character(p)?.Display ?? ""), _time, kb, words: words);
            float x = b.Position.X, y = b.Position.Y + (words.Length > 0 ? Line(TBody) + S2 : 0), tw = (b.Size.X - S1) / 2;
            int rows = Math.Max(2, (w.WeaponCount(p) + 1) / 2);
            float th = TMinTile, foot = b.End.Y - HintH - S2 - IconMin - S3 - rows * (th + S1);
            if (foot - y >= 90) Body(c, w, p, new Rect2(x, y, b.Size.X, foot - y - S2));
            else foot = y;
            y = foot;
            y += Tiles(c, w, p, new Vector2(x, y), tw, th, S1) + S3;
            Rings(c, w, p, new Vector2(x, y), IconMin, S2, b.Size.X, 3);
            if (!gone) HintBar(c, new Rect2(x, b.End.Y - HintH, b.Size.X, HintH), _research != null ? [("Y", "Full build"), ("X", "Research")] : [("Y", "Full build")], kb);
        }
    }

    private static float TMinTile => 62 + Line(TMin);

    /// <summary>The player's own character wearing their implants, as large as <paramref name="r"/> takes (its portrait where there is no such picture).</summary>
    private static void Body(CanvasItem c, World w, int p, Rect2 r)
    {
        float h = MathF.Min(r.Size.Y, r.Size.X / BuildModels.BodyAspect);
        var at = new Rect2(r.Position.X + (r.Size.X - h * BuildModels.BodyAspect) / 2, r.Position.Y + (r.Size.Y - h) / 2, h * BuildModels.BodyAspect, h);
        if (BuildModels.BodyOf(w, p, false) is BuildModels.Body body) c.DrawTextureRect(body.Picture(c, at.Size), at, false);
    }

    /// <summary>A player's weapons as pictures, 2 across, with name, tier and element; a slot they didn't fill draws nothing. Returns the height (at least two rows).</summary>
    private static float Tiles(CanvasItem c, World w, int p, Vector2 at, float tw, float th, float gap)
    {
        float line = Line(TMin);
        for (int i = 0; i < w.WeaponCount(p); i++)
        {
            var r = new Rect2(at + new Vector2(i % 2 * (tw + gap), i / 2 * (th + gap)), new Vector2(tw, th));
            WeaponSlot ws = w.WeaponAt(p, i);
            WeaponDef d = w.Content.WeaponList[ws.Weapon];
            bool evolved = Ui.IsEvolved(d.Tags);
            string tier = $"{(evolved ? "E" : "T")}{ws.Tier}";
            Ui.Box(c, r, Ui.Tile, Ui.LineIdle, Hair, RSm);
            if (evolved) Ui.Frame(c, r.Grow(-3), Ui.Txt2, 1, RSm);
            float ph = MathF.Min(th - line - S2, (tw - 2 * S2) / BuildModels.WeaponAspect), room = tw - 2 * S2;
            if (ph > 16 && BuildModels.Weapon(d.Id, c, ph) is Texture2D pic)
                c.DrawTextureRect(pic, new Rect2(r.Position + new Vector2((tw - ph * BuildModels.WeaponAspect) / 2, 4), new Vector2(ph * BuildModels.WeaponAspect, ph)), false);
            string name = Ui.First(room, TMin, Ui.Bold, $"{d.Display} {tier}", $"{d.ShortDisplay} {tier}", $"{d.ShortDisplay.Split(' ')[0]} {tier}", tier);
            Ui.Text(c, new Vector2(r.Position.X + S2, r.End.Y - line - 2), name, TMin, Ui.Txt, Ui.Bold, room, HorizontalAlignment.Center);
            if (w.WeaponElement(p, ws.Weapon) is ElementDef el) // striped = given by a mutation
                Ui.Element(c, el.Tag, new Vector2(r.End.X - S1 - IconMin, r.Position.Y + S1), IconMin, w.FillSourceOf(p, ws.Weapon) != null);
        }
        int rows = Math.Max(2, (w.WeaponCount(p) + 1) / 2);
        return rows * th + (rows - 1) * gap;
    }

    /// <summary>Every serum and item you ended with, as its picture ("×2" for copies), as many rows as fit, then "+n".</summary>
    private static void Owned(CanvasItem c, World w, int p, Rect2 r)
    {
        var own = w.Mutations(p).ToArray().Where(id => w.Content.Mutation(id).Kind == MutationKind.Serum).Select(id => (Id: id, Picture: Ui.PictureOf(w.Content.Mutation(id))))
            .Concat(w.Items(p).ToArray().Select(id => (Id: id, Picture: Ui.PictureOf(w.Content.Item(id))))).GroupBy(x => x).Select(g => (g.Key.Picture, Count: g.Count())).ToList();
        float x = r.Position.X, y = r.Position.Y, s = IconCard + S1;
        for (int i = 0; i < own.Count; i++)
        {
            string times = own[i].Count > 1 ? $"×{own[i].Count}" : "";
            float wide = s + (times.Length > 0 ? Ui.Width(times, TMin) + 2 : 0);
            if (x + wide > r.End.X) { x = r.Position.X; y += s + S2; }
            if (y + s > r.End.Y + 0.5f) return;
            if (y + 2 * s + S2 > r.End.Y && i < own.Count - 1 && x + wide + S3 + Ui.Width("+99", TMin) > r.End.X) { Ui.TextMid(c, new Vector2(x, y), s, $"+{own.Count - i}", TMin, Ui.Txt2, Ui.Bold); return; }
            Ui.Draw(c, own[i].Picture, new Vector2(x, y), s, Ui.Txt2);
            if (times.Length > 0) Ui.TextMid(c, new Vector2(x + s + 2, y), s, times, TMin, Ui.Txt2);
            x += wide + S3;
        }
    }

    /// <summary>The player's strains, most complete first: ring and pips each, "+n" for what doesn't fit.</summary>
    private static void Rings(CanvasItem c, World w, int p, Vector2 at, float s, float gap, float width, int most)
    {
        var strains = w.Content.StrainList.Select(d => (Def: d, Count: w.StrainCount(p, d.Tag))).Where(x => x.Count > 0).OrderByDescending(x => x.Count).ToList();
        float x = at.X, end = at.X + width;
        for (int i = 0; i < strains.Count; i++)
        {
            float pips = 3 * MathF.Max(4f, s * 0.24f) + 2 * MathF.Max(2f, s * 0.12f), rest = i + 1 < strains.Count ? gap + Ui.Width($"+{strains.Count}", TMin, Ui.Bold) : 0;
            if (i >= most || x + s + S1 + pips + rest > end) { Ui.TextMid(c, new Vector2(x, at.Y), s, $"+{strains.Count - i}", TMin, Ui.Txt2, Ui.Bold); return; }
            Ui.TagMark(c, strains[i].Def.Tag, new Vector2(x, at.Y), s);
            x += s + S1;
            x += Ui.Pips(c, new Vector2(x, at.Y), s, Math.Min(strains[i].Count, 3), 3, Ui.Txt) + gap;
        }
    }

    /// <summary>§19.3: three plain exits, one shared focus (◀▶, Ⓐ); 2P+ confirms with a short cancelable countdown on the line under them.</summary>
    private void Exits(UiCanvas c, World w, int n)
    {
        bool open = _time - _openedAt >= Guard, blocked = RetryBlocked(w, out int gone);
        float bh = MathF.Max(56, Line(TLabel) + 20), hy = 792 - HintH;
        for (int i = 0; i < 3; i++)
        {
            var r = new Rect2(X0 + i * 422, ExitY, 360, bh);
            bool on = open && i == _focus, off = i == 0 && blocked;
            ListRow(c, r, ExitNames[i], focus: on, disabled: off, reason: off ? $"{Ui.ShapeMark(gone)} P{gone + 1} left" : "");
            if (open) _mouse.Spot(r, i);
            int by = n == 1 ? 0 : _focusBy;
            if (on && by >= 0) Ui.Draw(c, Ui.Shape(by), r.Position - new Vector2(IconMin, IconMin) * 0.5f, IconMin, Ui.PlayerColor(by));
        }
        bool kb = Ui.IsKeyboard(DeviceOf(_focusBy >= 0 ? _focusBy : 0));
        if (_launchBy >= 0)
        {
            float launch = w.Content.Run(w.Run!.Value.Id).ResultsLaunchSeconds;
            int left = Math.Max(0, (int)MathF.Ceiling(launch - (float)(_time - _launchAt)));
            string what = _launchKind switch { ResultsAction.Retry => "Retry", ResultsAction.MainMenu => "Menu", _ => "Character select" };
            Ui.Draw(c, Ui.Shape(_launchBy), new Vector2(X0, hy + (HintH - IconMin) / 2), IconMin, Ui.PlayerColor(_launchBy));
            Ui.TextMid(c, new Vector2(X0 + IconMin + S2, hy), HintH, $"P{_launchBy + 1}: {what} in {left} · {(Ui.IsKeyboard(DeviceOf(_launchBy)) ? "Bksp" : "Ⓑ")} cancels", TMin, Ui.Txt, Ui.Bold, 700);
        }
        else if (open && !(n == 1 && (_details[0] || _researchModal[0])))
            HintBar(c, new Rect2(X0, hy, 640, HintH), n > 1 ? [("A", "Select")] : _research != null ? [("A", "Select"), ("Y", "Full build"), ("X", "Research")] : [("A", "Select"), ("Y", "Full build")], kb);
        if (_time < _toastUntil)
        {
            float tw = Ui.Width(_toast, TMin, Ui.Bold);
            Ui.TextMid(c, new Vector2(X1 - tw, hy), HintH, _toast, TMin, Ui.Txt, Ui.Bold);
        }
    }
}
