using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Godot;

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
/// The results screen (ui-ux.md §15, M3 Issue 16): outcome + where it ended, the run track (one glyph per slot), each
/// player's build, time and waves cleared, and the research-data row (M4 Issue 5). One player's Ⓐ starts a
/// named 2 s countdown back to select with the same team (Q-100 UQ-4); any Ⓑ cancels. Start opens the menu (hold Ⓐ:
/// main menu).
/// </summary>
public sealed class ResultsScreen
{
    private const double Guard = 1.0;

    private readonly CanvasLayer _layer;
    private readonly UiCanvas _canvas;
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
    private static readonly string[] ExitNames = ["RETRY", "CHARACTER SELECT", "MAIN MENU"];
    private static readonly ResultsAction[] ExitActions = [ResultsAction.Retry, ResultsAction.SameTeam, ResultsAction.MainMenu];

    /// <summary>Retry needs every run player still connected (§19.3: otherwise "use Character select").</summary>
    private bool RetryBlocked(World w, out int who)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (w.IsActive(p) && !IsConnected(p)) { who = p; return true; }
        who = -1;
        return false;
    }
    private readonly bool[] _details = new bool[SimConstants.MaxPlayers]; // the Build details view, per player (§15.3)
    private readonly bool[] _researchModal = new bool[SimConstants.MaxPlayers]; // 2P+: the research breakdown in the player's column (§20.4, X)

    public ResultsScreen(Node parent)
    {
        _layer = new CanvasLayer { Layer = 5, Visible = false };
        parent.AddChild(_layer);
        _canvas = new UiCanvas(Paint);
        _layer.AddChild(_canvas);
    }

    public bool Visible => _layer.Visible;

    /// <summary>The device of each slot, for button glyphs.</summary>
    public Func<int, Evolve.Core.Input.DeviceId?> DeviceOf { get; set; } = _ => null;

    /// <summary>Whether a slot's controller is connected (a disconnect cancels the countdown, §15.4).</summary>
    public Func<int, bool> IsConnected { get; set; } = _ => true;

    /// <summary>The final boss's name as the HUD saw it (results name who withdrew).</summary>
    public string BossName { get; set; } = "";

    private ResearchView? _research;
    /// <summary>The NEW UNLOCK card is up (ui-ux §20.4): the first A or B from any player only closes it.</summary>
    private bool _cardOpen;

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
            _cardOpen = unlocked.Length > 0;
            if (_w != null && unlocked.Any(_w.Content.HasCharacter)) _focus = 1;
        }
    }

    /// <summary>The challenges the results show (§20.4): 1P up to 2, 2P+ 1.</summary>
    private IReadOnlyList<Evolve.Core.Profile.ChallengeOutcome> ChallengeHighlights(int n) =>
        _research is ResearchView r && r.Applied.NoResearch == null
            ? Evolve.Core.Profile.ChallengeRules.Highlights(r.Applied.Challenges, n == 1 ? 2 : 1)
            : [];

    /// <summary>"Cold Storage · Best: Cryo 2/2 ✔ COMPLETE · by P3" (never "failed").</summary>
    private static string ChallengeLine(Evolve.Core.Profile.ChallengeOutcome o, int n) =>
        $"⚑ {o.Display} · {o.Text}" + (o.Completed ? "  ✔ COMPLETE" : o.After != o.Before ? " (this run)" : "")
        + (o.Completed && o.Slot >= 0 && n > 1 ? $" · by P{o.Slot + 1}" : "");

    private string NewUnlockLine() =>
        _research is ResearchView r && r.Applied.Challenges.SelectMany(c => c.Lines).ToArray() is { Length: > 0 } lines
            ? "★ NEW UNLOCK: " + string.Join(" · ", lines)
            : "";

    /// <summary>The 2P+ band line / the 1P note under the total ("{rd}" = the research token, §20.1).</summary>
    private static string ResearchNote(ResearchView r) =>
        r.ReadOnly ? "not saved: this profile is from a newer version"
        : !r.Saved ? "couldn't save · will retry at the main menu"
        : "";

    /// <summary>
    /// 1P panel (ui-ux §20.4): +earned, the breakdown (≤ 5 lines, the rest merged), the total, the next goal, then the
    /// challenges. The 2P+ X modal draws the same research lines (<paramref name="challenges"/> false).
    /// </summary>
    private void ResearchPanel(UiCanvas c, Rect2 res, bool challenges = true)
    {
        Ui.Text(c, res.Position + new Vector2(16, 14), "▣ RESEARCH DATA", 26, Ui.Txt2, Ui.Bold);
        if (Research is not ResearchView r) return;
        if (r.Applied.NoResearch is string why)
        {
            Ui.Text(c, res.Position + new Vector2(16, 52), why, 24, Ui.Off, null, res.Size.X - 32);
            return;
        }
        Ui.Text(c, res.Position + new Vector2(16, 48), $"+{r.Applied.Research}", 49, Ui.Txt, Ui.Bold);
        var lines = r.Applied.Lines.ToList();
        if (lines.Count > 5)
            lines = [.. lines.Take(4), new Evolve.Core.Profile.ResearchLine("other", "Other", lines.Skip(4).Sum(l => l.Amount))];
        float y = res.Position.Y + 120;
        foreach (Evolve.Core.Profile.ResearchLine l in lines)
        {
            string amount = l.Key == "floor" ? $"→ {r.Applied.Research}" : (l.Amount >= 0 ? "+" : "−") + Math.Abs(l.Amount);
            // The label gets what the amount leaves and wraps (the 295 px 2P+ modal cut "Minimum for a lost run", F5).
            float aw = Ui.Width(amount, 24);
            Ui.Text(c, new Vector2(res.End.X - 16 - aw, y), amount, 24, Ui.Txt2);
            float lh = Ui.Para(c, new Vector2(res.Position.X + 16, y), l.Label, 24, Ui.Txt2, res.Size.X - 44 - aw, 2 * Ui.LineH(24));
            y += MathF.Max(28, lh + 2);
        }
        float rule = MathF.Max(res.Position.Y + 264, y + 4); // wrapped labels push the total down instead of under it
        c.DrawLine(new Vector2(res.Position.X + 16, rule), new Vector2(res.End.X - 16, rule), Ui.Rule, 1);
        Ui.Text(c, new Vector2(res.Position.X + 16, rule + 12), $"Total  {r.Before} → {r.After}", 26, Ui.Txt, Ui.Bold);
        float ny = rule + 48;
        if (ResearchNote(r) is { Length: > 0 } note)
            foreach (string line in Ui.Wrap(note, 22, res.Size.X - 32, 2)) { Ui.Text(c, new Vector2(res.Position.X + 16, ny), line, 22, Ui.Txt2); ny += 26; }
        // The next goal (§20.4, M4 Issue 7): hidden on a read-only profile and when everything is unlocked.
        if (r.Next is Evolve.Core.Profile.NextGoal next && !r.ReadOnly)
            foreach (string line in Ui.Wrap(next.Text, 22, res.Size.X - 32, 2)) { Ui.Text(c, new Vector2(res.Position.X + 16, ny), line, 22, Ui.Txt2); ny += 26; }
        if (!challenges) return;
        // Challenges (§20.4, M4 Issue 8): up to 2 lines, then the unlock once the card has docked.
        var highlights = ChallengeHighlights(1);
        if (highlights.Count == 0) return;
        float hy = Math.Max(res.Position.Y + 362, ny + 10);
        Ui.Text(c, new Vector2(res.Position.X + 16, hy), "⚑ CHALLENGE", 22, Ui.Txt2, Ui.Bold);
        float cy = hy + 30;
        foreach (Evolve.Core.Profile.ChallengeOutcome o in highlights)
            cy += Ui.Para(c, new Vector2(res.Position.X + 16, cy), ChallengeLine(o, 1), 22, o.Completed ? Ui.Txt : Ui.Txt2, res.Size.X - 32, 3 * Ui.LineH(22), o.Completed ? Ui.Bold : Ui.Body);
        if (!_cardOpen && NewUnlockLine() is { Length: > 0 } nu)
            Ui.Para(c, new Vector2(res.Position.X + 16, cy + 4), nu, 22, Ui.Txt, res.Size.X - 32, 3 * Ui.LineH(22), Ui.Bold);
    }

    /// <summary>The NEW UNLOCK card's text: names, where they show up, who completed it.</summary>
    private List<string> CardLines(World w)
    {
        var lines = new List<string>();
        if (_research is not ResearchView r) return lines;
        foreach (Evolve.Core.Profile.ChallengeOutcome o in r.Applied.Challenges.Where(o => o.Unlocked.Length > 0))
        {
            lines.AddRange(o.Lines);
            lines.Add(o.Unlocked.Any(w.Content.HasCharacter) ? "Playable now in character select" : "In shops and level-ups from your next run");
            lines.Add($"⚑ {o.Display}" + (o.Slot >= 0 && w.Setup.PlayerCount > 1 ? $" · completed by P{o.Slot + 1}" : " · completed"));
        }
        return lines;
    }

    /// <summary>The NEW UNLOCK card (§20.4, minimal): dim, a centred box, the unlock lines, Ⓐ OK.</summary>
    private void UnlockCard(UiCanvas c, World w)
    {
        c.DrawRect(new Rect2(0, 112, Ui.W, Ui.H - 112), new Color(0, 0, 0, 0.6f)); // the header stays readable
        Ui.Probe?.Cover(c, new Rect2(0, 112, Ui.W, Ui.H - 112)); // the screen under the card is out of play (text-fit probe)
        var box = new Rect2(340, 250, 600, 300);
        Ui.Box(c, box, Ui.ModalBg with { A = 1f }, Ui.Txt, 2, 8);
        Ui.Text(c, box.Position + new Vector2(0, 18), "NEW UNLOCK", 36, Ui.Txt, Ui.Bold, box.Size.X, HorizontalAlignment.Center);
        float y = box.Position.Y + 80;
        List<string> lines = CardLines(w);
        for (int i = 0; i < lines.Count && y < box.End.Y - 60; i++)
        {
            bool head = lines[i].Contains(" unlocked", StringComparison.Ordinal);
            Ui.Text(c, new Vector2(box.Position.X + 20, y), lines[i], head ? 30 : 22, head ? Ui.Txt : Ui.Txt2, head ? Ui.Bold : null, box.Size.X - 40, HorizontalAlignment.Center);
            y += head ? 44 : 30;
        }
        bool kb = Ui.IsKeyboard(DeviceOf(0));
        Ui.Text(c, new Vector2(box.End.X - 120, box.End.Y - 40), kb ? "Enter OK" : "Ⓐ OK", 22, Ui.Txt);
    }

    /// <summary>2P+ band (ui-ux §20.4): one line, "+32 research data · total 64 → 96".</summary>
    private string ResearchBand()
    {
        if (Research is not ResearchView r) return "";
        if (r.Applied.NoResearch is string why) return "▣ " + why;
        string note = ResearchNote(r);
        string next = r.Next is Evolve.Core.Profile.NextGoal g && !r.ReadOnly ? " · " + char.ToLowerInvariant(g.Text[0]) + g.Text[1..] : "";
        return $"▣ +{r.Applied.Research} research data · total {r.Before} → {r.After}" + (note.Length > 0 ? " · " + note : next);
    }

    /// <summary>The run was abandoned from the pause menu: the header says so (pause-menu §7, Q-132). Main resets it per run.</summary>
    public bool Abandoned { get; set; }

    public void Open(World w)
    {
        _w = w;
        Research = null; // the caller sets it once the profile has applied the run
        _cardOpen = false;
        _layer.Visible = true;
        _openedAt = _time;
        _launchBy = -1;
        _focus = 0;
        _focusBy = -1;
        _launchKind = ResultsAction.None;
        Array.Clear(_details);
        Array.Clear(_researchModal);
        foreach (MenuEdges e in _e) e.Reset();
    }

    public void Close() => _layer.Visible = false;

    /// <summary>Text-fit probe (self-test): past the input guard, with the NEW UNLOCK card, a research modal or build details up.</summary>
    internal void ProbeState(bool card, bool research, bool details)
    {
        _openedAt = _time - 2 * Guard;
        _cardOpen = card;
        for (int p = 0; p < SimConstants.MaxPlayers; p++) { _researchModal[p] = research; _details[p] = details; }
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
        bool cardClosed = false;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!w.IsActive(p)) continue;
            MenuEdges e = _e[p];
            if (_time - _openedAt >= Guard && _script[p].Count > 0 && !_script[p].Peek().StartsWith("wait", StringComparison.Ordinal))
                e.Inject(_script[p].Dequeue().ToLowerInvariant() switch { "a" => Btn.A, "b" => Btn.B, "x" => Btn.X, "y" => Btn.Y, "left" => Btn.Left, "right" => Btn.Right, _ => Btn.Start });
            else if (_time - _openedAt >= Guard && _script[p].Count > 0) _script[p].Dequeue();
            e.Update(buttons(p), (float)delta);
            if (_time - _openedAt < Guard) continue; // mashing from the fight can't skip the screen
            if (_cardOpen)
            {
                if (IsConnected(p) && (e.Pressed(Btn.A) || e.Pressed(Btn.B))) { _cardOpen = false; cardClosed = true; }
                continue; // the exits are inert under the card
            }
            if (cardClosed) continue; // the press that closed the card is swallowed for everyone this frame
            if (_details[p]) { if (e.Pressed(Btn.B) || e.Pressed(Btn.Y)) _details[p] = false; continue; } // a modal takes this player's input
            if (_researchModal[p]) { if (e.Pressed(Btn.B) || e.Pressed(Btn.X)) _researchModal[p] = false; continue; }
            if (e.Pressed(Btn.Y)) { _details[p] = true; continue; }
            if (e.Pressed(Btn.X) && w.Setup.PlayerCount > 1 && _research != null) { _researchModal[p] = true; continue; } // 1P: already on screen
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
        var lines = new List<string> { Outcome(w), Track(w), Totals(w), ResearchBand(), NewUnlockLine(), _research?.Next?.Text ?? "" };
        lines.AddRange(ChallengeHighlights(w.Setup.PlayerCount).Select(o => ChallengeLine(o, w.Setup.PlayerCount)));
        if (_cardOpen) lines.AddRange(CardLines(w));
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (w.IsActive(p)) lines.AddRange(BuildLines(w, p, w.Setup.PlayerCount));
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

    /// <summary>"W1 ⧗✓ W2 ✕✓ ◇★◎ W3 ⊛✓ ♜✓ …": wave glyph + ✓ cleared / ✗ failed / ☠ lost / · not reached; choice points ◇ + the reward.</summary>
    private static string Track(World w)
    {
        var parts = new List<string>();
        for (int i = 0; i < w.SlotOutcomes.Count; i++)
        {
            RunSlot s = w.SlotAt(i);
            SlotOutcome o = w.SlotOutcomes[i];
            if (o.Result == SlotResult.NotReached) { parts.Add("·"); continue; }
            WaveTypeDef t = w.Content.Wave(w.WaveIdAt(i)).Type;
            string mark = o.Result switch { SlotResult.Cleared => "✓", SlotResult.Failed => "✗", _ => "☠" };
            if (s.IsChoice && o.Branch >= 0 && w.BranchAt(i, o.Branch).Reward is string rid)
            {
                BranchRewardDef r = w.Content.BranchReward(rid).Def;
                if (r.Logic != "reward/none") parts.Add($"◇{r.Icon}");
            }
            parts.Add(s.Role != null ? $"{t.Icon}{mark}" : $"{ObjectiveHud.SlotLabel(w, i)} {t.Icon}{mark}");
        }
        return string.Join("  ", parts);
    }

    private static string Totals(World w)
    {
        int cleared = w.SlotOutcomes.Count(o => o.Result == SlotResult.Cleared);
        int failed = w.SlotOutcomes.Count(o => o.Result == SlotResult.Failed);
        return $"waves {cleared} / {w.SlotOutcomes.Count}" + (failed > 0 ? $" · {failed} failed" : "");
    }

    private static List<string> BuildLines(World w, int p, int n)
    {
        var lines = new List<string>();
        var implants = new List<string>();
        foreach (string slot in Ui.BodySlots)
            if (w.ImplantIn(p, slot) is string id) implants.Add(n == 1 ? $"{Ui.SlotWord(slot)} {w.Content.Mutation(id).Display}" : w.Content.Mutation(id).Display);
        if (implants.Count > 0) lines.Add(n == 1 ? string.Join(" · ", implants) : "Implants: " + string.Join(" · ", implants));
        var strains = new List<string>();
        foreach (StrainDef s in w.Content.StrainList)
        {
            int count = w.StrainCount(p, s.Tag);
            if (count == 0) continue;
            int sets = w.ActiveSetBonuses(p).Count(k => k.StartsWith(s.Id + "#", StringComparison.Ordinal));
            strains.Add($"{s.Display} {count}{new string('★', sets)}");
        }
        if (strains.Count > 0) lines.Add(string.Join(" · ", strains));
        var serums = w.Mutations(p).Where(id => w.Content.Mutation(id).Kind == MutationKind.Serum).ToList();
        var items = w.Items(p);
        if (n == 1)
        {
            lines.Add("Serums: " + (serums.Count == 0 ? "—" : string.Join(" · ", serums.GroupBy(x => x).Select(g => w.Content.Mutation(g.Key).Display + (g.Count() > 1 ? $" ×{g.Count()}" : "")))));
            lines.Add("Items: " + (items.Count == 0 ? "—" : string.Join(" · ", items.GroupBy(x => x).Select(g => w.Content.Item(g.Key).Display + (g.Count() > 1 ? $" ×{g.Count()}" : "")))));
        }
        else lines.Add($"{serums.Count} serum{(serums.Count == 1 ? "" : "s")} · {items.Count} item{(items.Count == 1 ? "" : "s")}");
        return lines;
    }

    // ------------------------------------------------------------------ drawing (§15.2)

    private void Paint(UiCanvas c)
    {
        if (_w is not World w || !Visible) return;
        c.DrawRect(new Rect2(-3000, -3000, Ui.W + 6000, Ui.H + 6000), new Color(0.03f, 0.035f, 0.045f, 0.94f));
        int n = w.Setup.PlayerCount;
        // Header strip.
        var head = new Rect2(38, 24, 1204, 88);
        Ui.Box(c, head, Ui.Strip, new Color("#333a46"), 1, 6);
        string outcome = Outcome(w);
        if (_launchBy >= 0)
        {
            float launch = w.Content.Run(w.Run!.Value.Id).ResultsLaunchSeconds;
            int left = (int)MathF.Ceiling(launch - (float)(_time - _launchAt));
            string what = _launchKind switch { ResultsAction.Retry => "Retry", ResultsAction.MainMenu => "Main menu", _ => "Character select" };
            outcome = $"P{_launchBy + 1}: {what} in {Math.Max(0, left)} · {(Ui.IsKeyboard(DeviceOf(_launchBy)) ? "Bksp" : "Ⓑ")} cancels";
        }
        Ui.Text(c, head.Position + new Vector2(16, 6), outcome, 30, w.RunOutcome == RunOutcome.Lost && _launchBy < 0 ? new Color("#FF4D6D") : Ui.Txt, Ui.Bold, head.Size.X - 32);
        Ui.Text(c, head.Position + new Vector2(16, 50), Track(w), 24, Ui.Txt, null, head.Size.X - 280);
        string totals = Totals(w);
        Ui.Text(c, new Vector2(head.End.X - 16 - Ui.Width(totals, 24), head.Position.Y + 50), totals, 24, Ui.Txt2);
        if (_time < _toastUntil) Ui.Text(c, new Vector2(head.End.X - 16 - Ui.Width(_toast, 22), head.Position.Y + 12), _toast, 22, Ui.Txt);
        if (n == 1)
        {
            Column(c, w, 0, new Rect2(38, 124, 780, 540), 1);
            if (_details[0]) Details(c, w, 0, new Rect2(38, 124, 780, 540));
            var res = new Rect2(830, 124, 412, 540);
            Ui.Box(c, res, Ui.Panel, Ui.Rule, 1, 6);
            ResearchPanel(c, res);
        }
        else
        {
            Ui.Text(c, new Vector2(38 + 16, 124), ResearchBand(), 24, Research?.Applied.NoResearch != null ? Ui.Off : Ui.Txt, null, 1204 - 32);
            // Band row 2 (§20.4): the challenge line, or the unlock once the card has docked; columns move down to y 204.
            var highlights = ChallengeHighlights(n);
            string row2 = !_cardOpen && NewUnlockLine() is { Length: > 0 } nu ? nu : highlights.Count > 0 ? ChallengeLine(highlights[0], n) : "";
            float top = row2.Length > 0 ? 204 : 160;
            if (row2.Length > 0) Ui.Text(c, new Vector2(38 + 16, 162), row2, 24, Ui.Txt2, null, 1204 - 32);
            float[] cols = [38, 341, 644, 947];
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
                if (w.IsActive(p))
                {
                    Column(c, w, p, new Rect2(cols[p], top, 295, 664 - top), n);
                    if (_details[p]) Details(c, w, p, new Rect2(cols[p], top, 295, 664 - top));
                    else if (_researchModal[p]) ResearchModal(c, p, new Rect2(cols[p], top, 295, 664 - top));
                }
        }
        // Hints.
        var bar = new Rect2(38, 676, 1204, 100);
        Ui.Box(c, bar, Ui.Strip, new Color("#333a46"), 1, 6);
        bool kb = Ui.IsKeyboard(DeviceOf(_focusBy >= 0 ? _focusBy : 0));
        // §19.3: three plain exits, one shared focus (◀▶, A); 2P+ confirms with a short cancelable countdown.
        bool retryBlocked = RetryBlocked(w, out int gone);
        for (int i = 0; i < 3; i++)
        {
            var b = new Rect2(76 + i * 384, 688, 360, 56);
            bool on = i == _focus && _time - _openedAt >= Guard;
            bool off = i == 0 && retryBlocked;
            Ui.Box(c, b, Ui.Card, on ? Ui.Txt : new Color("#3a4250"), on ? 2 : 1, 6);
            if (on) Ui.TextMid(c, b.Position + new Vector2(16, 0), b.Size.Y, "▸", 30, Ui.Txt, Ui.Bold);
            if (on && _focusBy >= 0) Ui.Draw(c, Ui.Shape(_focusBy), b.Position + new Vector2(-9, -11), 18, Ui.PlayerColor(_focusBy));
            Ui.TextMid(c, b.Position, b.Size.Y, ExitNames[i], 30, off ? Ui.Off : on ? Ui.Txt : Ui.Txt2, Ui.Bold, b.Size.X, HorizontalAlignment.Center);
            if (off) Ui.Text(c, new Vector2(b.Position.X, b.End.Y + 2), $"P{gone + 1} left", 22, Ui.Off, null, b.Size.X, HorizontalAlignment.Center);
        }
        if (_time - _openedAt >= Guard)
            Ui.Hints(c, new Vector2(bar.Position.X + 16, 750), 26, n > 1 && _research != null
                ? [("◀▶", "Choose"), ("A", "Confirm"), ("Y", "Build"), ("X", "Research")]
                : [("◀▶", "Choose"), ("A", "Confirm"), ("Y", "Build details")], kb, 22, bar.End.X);
        if (_cardOpen && _time - _openedAt >= Guard) UnlockCard(c, w);
        // TBD (user 2026-11-13): more fun stats on this page later.
    }

    /// <summary>2P+ research breakdown (§20.4): the 1P panel's lines as a modal in the player's own column; Ⓑ or Ⓧ closes it.</summary>
    private void ResearchModal(UiCanvas c, int p, Rect2 r)
    {
        Ui.Box(c, r, Ui.ModalBg with { A = 1f }, Ui.PlayerColor(p), 2, 6);
        ResearchPanel(c, r, challenges: false);
        Ui.Hints(c, new Vector2(r.Position.X + 14, r.End.Y - 38), 28, [("B", "Close")], Ui.IsKeyboard(DeviceOf(p)), 22, r.End.X - 14);
    }

    /// <summary>Build details (§15.3): the full final build in the player's own column; Ⓑ or Ⓨ closes it.</summary>
    private static void Details(CanvasItem c, World w, int p, Rect2 r)
    {
        Ui.Box(c, r, Ui.ModalBg with { A = 1f }, Ui.PlayerColor(p), 2, 6); // opaque: the column underneath must not show through
        float x = r.Position.X + 14, y = r.Position.Y + 10, wmax = r.Size.X - 28;
        var lines = new List<(string Text, bool Head)> { ("BUILD DETAILS", true) };
        lines.Add(("Weapons", true));
        for (int i = 0; i < w.WeaponCount(p); i++)
        {
            WeaponSlot ws = w.WeaponAt(p, i);
            WeaponDef wd = w.Content.WeaponList[ws.Weapon];
            lines.Add(($"{wd.Display} {(Ui.IsEvolved(wd.Tags) ? "E" : "T") + ws.Tier} · {Ui.ModeWord(wd.Tags).ToLowerInvariant()}", false));
        }
        var implants = Ui.BodySlots.Where(sl => w.ImplantIn(p, sl) != null).Select(sl => $"{Ui.SlotWord(sl)}: {w.Content.Mutation(w.ImplantIn(p, sl)!).Display}").ToList();
        lines.Add(("Implants", true));
        lines.AddRange(implants.Count > 0 ? implants.Select(t => (t, false)) : [("—", false)]);
        var strains = w.Content.StrainList.Where(st => w.StrainCount(p, st.Tag) > 0)
            .Select(st => $"{st.Display} {w.StrainCount(p, st.Tag)}{new string('★', w.ActiveSetBonuses(p).Count(k => k.StartsWith(st.Id + "#", StringComparison.Ordinal)))}").ToList();
        lines.Add(("Strains", true));
        lines.AddRange(strains.Count > 0 ? strains.Select(t => (t, false)) : [("—", false)]);
        var serums = w.Mutations(p).Where(id => w.Content.Mutation(id).Kind == MutationKind.Serum).GroupBy(x => x)
            .Select(g => w.Content.Mutation(g.Key).Display + (g.Count() > 1 ? $" ×{g.Count()}" : "")).ToList();
        lines.Add(("Serums", true));
        lines.AddRange(serums.Count > 0 ? serums.Select(t => (t, false)) : [("—", false)]);
        var items = w.Items(p).GroupBy(x => x).Select(g => w.Content.Item(g.Key).Display + (g.Count() > 1 ? $" ×{g.Count()}" : "")).ToList();
        lines.Add(("Items", true));
        lines.AddRange(items.Count > 0 ? items.Select(t => (t, false)) : [("—", false)]);
        foreach ((string text, bool head) in lines)
        {
            if (y > r.End.Y - 30) { Ui.Text(c, new Vector2(x, y), $"+{lines.Count - lines.FindIndex(l => l.Text == text && l.Head == head)} more", 22, Ui.Txt2); break; } // a count, not "…" (F5)
            Ui.Text(c, new Vector2(x, y), text, 22, head ? Ui.Txt2 : Ui.Txt, head ? Ui.Bold : null, wmax);
            y += head ? 30 : 26;
        }
    }

    private static void Column(CanvasItem c, World w, int p, Rect2 r, int n)
    {
        Ui.Box(c, r, Ui.Panel, Ui.PlayerColor(p), 2, 6);
        float x = r.Position.X + 14, y = r.Position.Y + 12, wmax = r.Size.X - 28;
        Ui.Draw(c, Ui.Shape(p), new Vector2(x, y + 4), 22, Ui.PlayerColor(p));
        string name = w.Character(p)?.Display ?? "";
        if (name.Contains('"')) name = name.Split('"')[1];
        Ui.Text(c, new Vector2(x + 30, y), $"P{p + 1}{(name.Length > 0 ? " " + name : "")} · Lv {w.Level(p)}", n == 1 ? 26 : 22, Ui.Txt, Ui.Bold, wmax - 30);
        y += 42;
        // Weapon tiles: mode glyph, short name, tier; Evolved double frame.
        int slots = Math.Max(w.WeaponSlotCount(p), w.WeaponCount(p));
        int perRow = n == 1 ? 4 : 2;
        float tw = (wmax - (perRow - 1) * 8) / perRow, th = 54;
        for (int i = 0; i < slots; i++)
        {
            var t = new Rect2(x + (i % perRow) * (tw + 8), y + (i / perRow) * (th + 8), tw, th);
            if (i >= w.WeaponCount(p)) { Ui.Box(c, t, Colors.Transparent, Ui.Rule, 1, 5); Ui.TextMid(c, t.Position, th, "—", 22, Ui.Off, null, tw, HorizontalAlignment.Center); continue; }
            WeaponSlot ws = w.WeaponAt(p, i);
            WeaponDef wd = w.Content.WeaponList[ws.Weapon];
            bool evolved = Ui.IsEvolved(wd.Tags);
            Ui.Box(c, t, Ui.Tile, evolved ? Colors.White : Ui.CardLine, evolved ? 3 : 1, 5);
            Ui.Draw(c, Ui.ModeIcon(wd.Tags), t.Position + new Vector2(8, 16), 20, Ui.Txt);
            string tier = evolved ? $"E{ws.Tier}" : $"T{ws.Tier}"; // Q-109: Evolved levels
            Ui.Block nb = Ui.Layout(Ui.ShortName(wd.Display), 22, tw - 34 - 44, th - 6, Ui.Body, 2); // wraps or steps down, never "…" (F5)
            Ui.Draw(c, t.Position + new Vector2(34, (th - nb.Height) / 2), nb, Ui.Txt, tw - 34 - 44);
            Ui.TextMid(c, new Vector2(t.End.X - 40, t.Position.Y), th, tier, 22, Ui.Txt2, Ui.Bold, 34, HorizontalAlignment.Right);
        }
        y += (slots + perRow - 1) / perRow * (th + 8) + 10;
        foreach (string line in BuildLines(w, p, n))
            foreach (string wrapped in Ui.Wrap(line, 22, wmax, 3))
            {
                if (y > r.End.Y - 30) return;
                Ui.Text(c, new Vector2(x, y), wrapped, 22, Ui.Txt);
                y += 28;
            }
    }
}
