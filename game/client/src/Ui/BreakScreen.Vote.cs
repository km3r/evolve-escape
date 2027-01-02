using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Evolve.Client.Ui.Kit;
using Evolve.Ui.Kit;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;

namespace Evolve.Client.Ui;

/// <summary>
/// The choice-point vote board (ui-ux.md §12, Q-100 UQ-1/UQ-5; look: mockups.md §6 and S.4, approved 2026-12-22): one shared full-screen board at the start of a choice
/// break and again as the LAST CALL (the sim's vote grace), each player with a bracket cursor and vote pip in their own
/// colour and shape. Votes are sim actions (<c>action/vote</c>); who is still choosing or chose "later" is presentation.
/// </summary>
public sealed partial class BreakScreen
{
    private enum BoardState { Choosing, Later, NoVote }
    private const double BoardGuard = 0.5;

    private bool _boardOpen, _boardDone, _boardReadyMode, _soloReadyAsked;
    private double _boardAt;
    private readonly BoardState[] _board = new BoardState[4];
    private readonly int[] _boardFocus = new int[4];

    /// <summary>The board shows: its opening phase, or the last call (everyone ready, a 2P+ vote missing).</summary>
    private bool BoardShown(World w) => w.VoteSlot >= 0 && w.ValidBranches(w.VoteSlot).Count > 0 && (_boardOpen || LastCall(w));

    private static bool LastCall(World w) => w.VoteGraceTicksLeft >= 0;

    private void BoardReset()
    {
        _boardOpen = _boardDone = _boardReadyMode = _soloReadyAsked = false;
        Array.Fill(_board, BoardState.Choosing);
        Array.Clear(_boardFocus);
    }

    /// <summary>A choice break opens with the board (once per break; solo can reopen it from READY).</summary>
    private void BoardOpen(World w, bool readyMode = false)
    {
        if (w.VoteSlot < 0) return;
        _boardOpen = true;
        _boardReadyMode = readyMode;
        _boardAt = _time;
        IReadOnlyList<int> valid = w.ValidBranches(w.VoteSlot);
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            int v = w.VoteOf(p);
            int at = v >= 0 ? IndexOf(valid, v) : DefaultIndex(w, valid);
            _boardFocus[p] = Math.Max(0, at);
            if (v < 0 && _board[p] != BoardState.Later) _board[p] = BoardState.Choosing;
            _p[p].E.Reset();
        }
    }

    private static int IndexOf(IReadOnlyList<int> list, int v)
    {
        for (int i = 0; i < list.Count; i++) if (list[i] == v) return i;
        return -1;
    }

    private static int DefaultIndex(World w, IReadOnlyList<int> valid)
    {
        RunSlot s = w.SlotAt(w.VoteSlot);
        for (int i = 0; i < valid.Count; i++) if (valid[i] < s.Branches.Length && s.Branches[valid[i]].Default) return i;
        return 0;
    }

    private float BoardSeconds(World w) => w.Content.Run(w.Run!.Value.Id).VoteBoardSeconds;

    private void BoardClose()
    {
        _boardOpen = false;
        _boardDone = true;
        _boardReadyMode = false;
        foreach (Panel s in _p) s.E.Reset(); // the board's last press must not act in the panels
    }

    /// <summary>Per frame while the board shows: the opening board closes when everyone has decided or its timer runs out.</summary>
    private void BoardTick(World w)
    {
        if (!_boardOpen || LastCall(w)) return;
        int n = w.Setup.PlayerCount;
        bool timedOut = n >= 2 && _time - _boardAt >= BoardSeconds(w);
        bool allDecided = true;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!w.IsActive(p) || w.HasLeft(p) || w.VoteOf(p) >= 0) continue; // nobody waits for a player who left
            if (_board[p] == BoardState.Choosing)
            {
                if (timedOut) _board[p] = BoardState.Later; // nothing is forced or lost: they get the last call
                else allDecided = false;
            }
        }
        if (allDecided) BoardClose();
    }

    private void BoardHandle(World w, int p)
    {
        MenuEdges e = _p[p].E;
        if (_time - _boardAt < BoardGuard && !LastCall(w)) return; // mashing through the banner can't vote
        IReadOnlyList<int> valid = w.ValidBranches(w.VoteSlot);
        // No wrap. Every frame: a player leaving can take a branch off the board from under the bracket (BUG-0016).
        _boardFocus[p] = Math.Clamp(_boardFocus[p] + e.StepX, 0, valid.Count - 1);
        bool solo = w.Setup.PlayerCount == 1;
        int vote = w.VoteOf(p);
        if (_boardReadyMode && solo)
        {
            // 1P ready mode (§12.5): A vote and ready · X ready without voting · B back.
            if (e.Pressed(Btn.A)) { Send(p, new BreakCommand(p, "action/vote", Index: valid[_boardFocus[p]])); BoardClose(); Send(p, new BreakCommand(p, Ready)); }
            else if (e.Pressed(Btn.X)) { BoardClose(); Send(p, new BreakCommand(p, Ready)); }
            else if (e.Pressed(Btn.B)) BoardClose();
            return;
        }
        if (e.Pressed(Btn.A))
        {
            Send(p, new BreakCommand(p, "action/vote", Index: valid[_boardFocus[p]]));
            if (solo) BoardClose(); // your choice is the only vote
        }
        else if (e.Pressed(Btn.B))
        {
            if (solo) { BoardClose(); return; } // solo: B closes the board, keeping any vote (§12.5)
            if (LastCall(w))
            {
                if (vote >= 0) Send(p, new BreakCommand(p, "action/vote", Index: -1));
                else if (vote == -1) Send(p, new BreakCommand(p, "action/vote", Index: World.NoVote)); // done: the last call stops waiting on you
                else Send(p, new BreakCommand(p, "action/vote", Index: -1));
            }
            else if (vote >= 0) Send(p, new BreakCommand(p, "action/vote", Index: -1)); // voted → choosing
            else if (_board[p] == BoardState.Choosing)
            {
                _board[p] = BoardState.Later;
                if (solo) BoardClose();
            }
            else _board[p] = BoardState.Choosing;
        }
    }

    // ------------------------------------------------------------------ drawing (mockups.md §6)

    private void BoardPaint(UiCanvas c, World w)
    {
        int vs = w.VoteSlot, n = w.Setup.PlayerCount;
        using var text = Ui.TextFor(n);
        IReadOnlyList<int> valid = w.ValidBranches(vs);
        bool last = LastCall(w), solo = n == 1;
        // Top strip: title and timer only; who voted for what is on the cards and in the player row.
        const float x0 = 38, x1 = 1242;
        float th = MathF.Max(56, Line(TTitle) + 8);
        Ui.TextMid(c, new Vector2(x0, 24), th, last ? "LAST CALL" : "CHOOSE THE NEXT WAVE", TTitle, Ui.Txt, Ui.Bold, 700);
        float? left = last ? w.VoteGraceTicksLeft / (float)SimConstants.TickRate
            : n >= 2 && _boardOpen ? MathF.Max(0f, BoardSeconds(w) - (float)(_time - _boardAt)) : null;
        if (left is float secs)
        {
            float total = last ? w.Content.Run(w.Run!.Value.Id).VoteGraceSeconds : BoardSeconds(w);
            int s = (int)MathF.Ceiling(secs);
            string timer = $"{s / 60}:{s % 60:00}";
            float tw = MathF.Max(Ui.Width(timer, TNum, Ui.Bold), Ui.Width("0:00", TNum, Ui.Bold));
            Ui.TextMid(c, new Vector2(x1 - tw, 24), th, timer, TNum, Ui.Txt, Ui.Bold);
            Meter(c, new Rect2(x1 - tw - S2 - 120, 24 + th / 2 - 4, 120, 8), Math.Clamp(secs / MathF.Max(0.1f, total), 0f, 1f), Ui.Txt);
        }
        // The branch cards. A looked-at card lifts 8 px (§19.4); solo it also has the focus frame.
        int k = valid.Count;
        float cw = k <= 2 ? 420 : 360, gap = 24, all = k * cw + (k - 1) * gap, cx = (Ui.W - all) / 2, y0 = 104, y1 = solo ? 620 : 600;
        int[] votes = valid.Select(b => Enumerable.Range(0, 4).Count(p => w.IsActive(p) && w.VoteOf(p) == b)).ToArray();
        int best = votes.Length > 0 ? votes.Max() : 0;
        bool tie = best > 0 && votes.Count(v => v == best) > 1;
        // The prizes start on one line, whatever each goal needs.
        float goalH = valid.Max(b => Ui.Layout(GoalOf(w, vs, b), TBody, cw - 2 * S4, Line(TBody) * 2 + 1, null, 2).Height);
        for (int i = 0; i < k; i++)
        {
            bool looked = Enumerable.Range(0, SimConstants.MaxPlayers).Any(p => w.IsActive(p) && _boardFocus[p] == i);
            var r = new Rect2(cx + i * (cw + gap), y0 - (looked ? 8 : 0), cw, y1 - y0);
            Ui.Box(c, r, looked ? Ui.Card.Lightened(0.05f) : Ui.Card, solo && looked ? Ui.Focus : Ui.CardLine, solo && looked ? FocusW : Hair, RMd);
            _mouse.Spot(r, BranchSpot + i);
            BranchCard(c, w, vs, valid[i], new Rect2(r.Position + new Vector2(S4, S4), r.Size - new Vector2(2 * S4, 2 * S4)), goalH, solo ? 0 : MathF.Max(48, Line(TMin) + 24) + S2);
            if (solo) // one player: a tick is all a vote needs
            {
                if (votes[i] > 0) Ui.Draw(c, G.Check, new Vector2(r.End.X - S3 - IconCard, r.Position.Y + S3), IconCard, Ui.Txt);
                continue;
            }
            // The votes band: a pip per voter in slot order, then who leads.
            float bh = MathF.Max(48, Line(TMin) + 24);
            var band = new Rect2(r.Position.X + S2, r.End.Y - bh - S2, r.Size.X - 2 * S2, bh);
            Ui.Box(c, band, Ui.SlotBg, null, 0, RSm);
            float px = band.Position.X + S2;
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
            {
                if (!w.IsActive(p) || w.VoteOf(p) != valid[i]) continue;
                Ui.Draw(c, Ui.Shape(p), new Vector2(px, band.Position.Y + (bh - 32) / 2), 32, Ui.PlayerColor(p));
                px += 32 + S1;
            }
            string lead = votes[i] == 0 || votes[i] < best ? "" : tie ? "TIE" : "LEADING";
            if (lead.Length > 0) Ui.TextMid(c, new Vector2(px + S2, band.Position.Y), bh, lead, TMin, Ui.Txt, Ui.Bold, band.End.X - px - S3);
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
                if (w.IsActive(p) && _boardFocus[p] == i) Bracket(c, r, p);
        }
        // The rule about failing, once for all of them.
        if (valid.Any(b => w.BranchAt(vs, b).Reward is string id && w.Content.BranchReward(id).Def is { Prize: true, KeptOnFail: false }))
            Ui.Text(c, new Vector2(cx, y1 + S2), "Fail the wave and you lose its prize, not the run.", TMin, Ui.Txt2, null, all, HorizontalAlignment.Center);
        float hintH = MathF.Max(32, Line(TMin) + 8);
        if (solo)
        {
            HintBar(c, new Rect2(x0, 776 - hintH, x1 - x0, hintH), HintsFor(w, 0), Ui.IsKeyboard(DeviceOf(0)));
            return;
        }
        // Player row: what each one has done, and their two buttons.
        for (int p = 0; p < Math.Min(n, SimConstants.MaxPlayers); p++)
        {
            bool here = w.IsActive(p), waiting = here && last && w.VoteOf(p) == -1, kb = Ui.IsKeyboard(DeviceOf(p));
            var r = new Rect2(x0 + p * 303, 640, 295, 136);
            Rect2 b = PlayerFrame(c, r, p, !here ? FrameState.Disconnected : waiting ? FrameState.Nudged : FrameState.Active, "", _time, kb, words: here ? null : "Left the run");
            if (!here) continue;
            Ui.Text(c, b.Position, StateLine(w, p, vs), TBody, Ui.Txt, Ui.Bold, b.Size.X);
            HintBar(c, new Rect2(b.Position.X, b.End.Y - hintH, b.Size.X, hintH), HintsFor(w, p), kb);
        }
    }

    /// <summary>A player's state in the row under the cards; what they voted for is on the card.</summary>
    private string StateLine(World w, int p, int vs)
    {
        int v = w.VoteOf(p);
        if (v >= 0) return "✓ voted";
        if (v == World.NoVote) return "no vote";
        if (LastCall(w)) return "waiting on you";
        return _board[p] == BoardState.Later ? "later" : "choosing";
    }

    /// <summary>Pause › THE BREAK: what comes next, and how the vote stands (each branch with who chose it).</summary>
    public static List<string> BreakWords(World w)
    {
        if (w.Run is not RunView run) return [];
        string next = NextWaveName(w);
        List<string> lines = [next.Length > 0 ? "Next: " + next : "The run is nearly over"];
        if (w.VoteSlot >= 0)
        {
            foreach (int b in w.ValidBranches(w.VoteSlot))
            {
                BranchDef branch = w.BranchAt(w.VoteSlot, b);
                WaveTypeDef t = w.Content.Wave(branch.Wave).Type;
                string reward = branch.Reward is string id && w.Content.BranchReward(id).Def is { Prize: true } rw ? $" · {rw.Icon} {rw.Display}" : "";
                string who = string.Join(" ", Enumerable.Range(0, SimConstants.MaxPlayers).Where(p => w.IsActive(p) && w.VoteOf(p) == b).Select(p => Ui.ShapeMark(p)));
                lines.Add($"{t.Icon} {t.Display}{reward}{(who.Length > 0 ? ": " + who : "")}");
            }
            lines.Add(Enumerable.Range(0, SimConstants.MaxPlayers).Any(p => w.IsActive(p) && w.VoteOf(p) >= 0) ? "The branch with the most votes plays" : "No votes yet: " + DefaultName(w));
        }
        else if (next.Length > 0 && w.NextSlot < run.WaveCount && (w.Content.Wave(w.WaveIdAt(w.NextSlot)) is var up ? up.Def.HudGoal ?? up.Type.HudGoal : null) is string goal) lines.Add(goal);
        return lines;
    }

    private static string GoalOf(World w, int vs, int branch)
    {
        CompiledWave wave = w.Content.Wave(w.BranchAt(vs, branch).Wave);
        return wave.Def.HudGoal ?? wave.Type.HudGoal ?? wave.Def.Display;
    }

    private List<(string, string)> HintsFor(World w, int p)
    {
        if (_boardReadyMode && w.Setup.PlayerCount == 1) return [("A", "Vote and ready"), ("X", "Ready, no vote"), ("B", "Back")];
        int v = w.VoteOf(p);
        if (v >= 0) return [("A", "Move vote"), ("B", "Clear")];
        if (LastCall(w)) return [("A", "Vote"), ("B", "No vote")];
        return [("A", "Vote"), ("B", _board[p] == BoardState.Later ? "Choose" : "Later")];
    }

    /// <summary>
    /// A branch: the wave as a big picture, its name and goal, and what winning it gets you. What failing costs is said once
    /// under the cards; the limits show in Pause › THIS WAVE once the wave starts.
    /// </summary>
    private static void BranchCard(CanvasItem c, World w, int vs, int branch, Rect2 a, float goalH, float band)
    {
        BranchDef b = w.BranchAt(vs, branch);
        WaveTypeDef t = w.Content.Wave(b.Wave).Type;
        BranchRewardDef? rw = b.Reward is string id && w.Content.BranchReward(id).Def is { Prize: true } prize ? prize : null;
        float x = a.Position.X, wid = a.Size.X, bottom = a.End.Y - band;
        List<string> does = rw != null ? [(rw.CardText ?? "").TrimEnd('.') + "."] : [];
        if (rw is { KeptOnFail: true }) does.Add("Opens even if you fail.");
        if (b.Default) does.Add("Played if nobody votes.");
        Ui.Block say = Ui.Layout(string.Join(" ", does), TMin, wid, Line(TMin) * 3 + 1, null, 3);
        float prizeH = Line(TMin) + S1 + Line(TLabel) + S1 + MathF.Max(say.Height, Line(TMin) * 2), words = Line(TNum) + S1 + goalH;
        float side = Math.Clamp(bottom - a.Position.Y - words - prizeH - 2 * S5 - 2 * S4, 56, band > 0 ? 120 : 160), y = a.Position.Y + S4;
        Ui.Draw(c, Theme.Glyphs.Symbol(t.Icon), new Vector2(x + (wid - side) / 2, y), side, Ui.Txt);
        y += side + S4;
        Ui.Text(c, new Vector2(x, y), t.Display.ToUpperInvariant(), TNum, Ui.Txt, Ui.Bold, wid, HorizontalAlignment.Center);
        y += Line(TNum) + S1;
        Ui.Para(c, new Vector2(x, y), GoalOf(w, vs, branch), TBody, Ui.Txt, wid, Line(TBody) * 2 + 1, null, 2, HorizontalAlignment.Center);
        y = bottom - prizeH;
        c.DrawLine(new Vector2(x, y - S4), new Vector2(x + wid, y - S4), Ui.Rule, 1);
        if (rw != null) Ui.Text(c, new Vector2(x, y), "WIN IT, GET", TMin, Ui.Txt2, Ui.Bold, wid, HorizontalAlignment.Center);
        y += Line(TMin) + S1;
        Ui.Text(c, new Vector2(x, y), rw != null ? $"{rw.Icon} {rw.Display}" : "No prize", TLabel, rw != null ? Ui.Txt : Ui.Txt2, Ui.Bold, wid, HorizontalAlignment.Center);
        Ui.Draw(c, new Vector2(x, y + Line(TLabel) + S1), say, Ui.Txt2, wid, HorizontalAlignment.Center);
    }

    /// <summary>The select corner bracket in the player's colour, at a fixed corner per slot (P1 top-left … P4 bottom-right).</summary>
    private static void Bracket(CanvasItem c, Rect2 r, int p)
    {
        // 56 px, 5 px thick, inside the card's corner, with a 26 px shape (§19.4: bigger, so the looked-at card is obvious).
        Color col = Ui.PlayerColor(p);
        bool right = p is 1 or 3, bottom = p >= 2;
        float x = right ? r.End.X - 3 : r.Position.X + 3, y = bottom ? r.End.Y - 3 : r.Position.Y + 3;
        float sx = right ? -1 : 1, sy = bottom ? -1 : 1;
        c.DrawLine(new Vector2(x, y), new Vector2(x + 56 * sx, y), col, 5);
        c.DrawLine(new Vector2(x, y), new Vector2(x, y + 56 * sy), col, 5);
        Ui.Draw(c, Ui.Shape(p), new Vector2(x - 13, y - 13), 26, col); // on the corner, clear of the card's icon
    }

    /// <summary>"▸ ⊛ HUNT ● ■ · ✕ PURGE — · no vote: ▲" for the shared strip (2P, 4P) and the 3P quadrant (§12.4).</summary>
    private static string Tally(World w)
    {
        int vs = w.VoteSlot;
        IReadOnlyList<int> valid = w.ValidBranches(vs);
        int[] votes = valid.Select(b => Enumerable.Range(0, 4).Count(p => w.IsActive(p) && w.VoteOf(p) == b)).ToArray();
        int best = votes.Max();
        bool tie = best > 0 && votes.Count(v => v == best) > 1;
        var parts = new List<string>();
        for (int i = 0; i < valid.Count; i++)
        {
            WaveTypeDef t = w.Content.Wave(w.BranchAt(vs, valid[i]).Wave).Type;
            string voters = string.Concat(Enumerable.Range(0, 4).Where(p => w.IsActive(p) && w.VoteOf(p) == valid[i]).Select(p => Ui.ShapeMark(p)));
            parts.Add($"{(votes[i] == best && best > 0 ? "▶ " : "")}{t.Icon} {t.Display.ToUpperInvariant()} {(voters.Length > 0 ? voters : "—")}");
        }
        string none = string.Concat(Enumerable.Range(0, 4).Where(p => w.IsActive(p) && w.VoteOf(p) < 0).Select(p => Ui.ShapeMark(p)));
        return string.Join(" · ", parts) + (none.Length > 0 ? $" · no vote: {none}" : "") + (tie ? " · TIE" : "");
    }

    /// <summary>
    /// Headless check (engine self-test): at a choice break the board opens, each player moves right and votes with
    /// scripted presses, and the tally, state lines and READY vote row build. Returns the checks passed (0 = no board).
    /// </summary>
    public int ExerciseBoard(World w, Func<BreakCommand, ActionResult> act)
    {
        _w = w;
        _act = act;
        if (w.VoteSlot < 0) return 0;
        BoardReset();
        BoardOpen(w);
        _boardAt = _time - 1.0; // past the input guard
        int checks = 0;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!w.IsActive(p)) continue;
            foreach (Btn b in new[] { Btn.Right, Btn.A })
            {
                _p[p].E.Inject(b);
                _p[p].E.Update(default, 1f / 60f);
                BoardHandle(w, p);
            }
            if (w.VoteOf(p) >= 0) checks++;
            if (StateLine(w, p, w.VoteSlot).Length > 0 && VoteRow(w, p, false).Length > 0) checks++;
        }
        if (Tally(w).Length > 0 && DefaultName(w).Length > 0) checks++;
        return checks;
    }

    /// <summary>Self-test (BUG-0016): P1's bracket is on the last branch when <paramref name="leave"/> takes that branch away; A still
    /// votes for one that is there, and the board doesn't wait for whoever left. Null = fine.</summary>
    public string? ExerciseBoardLeave(World w, Func<BreakCommand, ActionResult> act, Action leave)
    {
        (_w, _act) = (w, act);
        BoardReset();
        BoardOpen(w);
        _boardAt = _time - 1.0;
        int before = w.ValidBranches(w.VoteSlot).Count;
        _boardFocus[0] = before - 1;
        leave();
        if (w.ValidBranches(w.VoteSlot).Count >= before) return "no branch went away";
        _p[0].E.Inject(Btn.A);
        _p[0].E.Update(default, 1f / 60f);
        BoardHandle(w, 0);
        if (w.VoteOf(0) < 0) return "A cast no vote";
        BoardTick(w);
        return _boardOpen ? "the board waits for the player who left" : null;
    }

    /// <summary>The branch that plays with no votes ("⧗ SURVIVE (default)").</summary>
    private static string DefaultName(World w)
    {
        IReadOnlyList<int> valid = w.ValidBranches(w.VoteSlot);
        WaveTypeDef t = w.Content.Wave(w.BranchAt(w.VoteSlot, valid[DefaultIndex(w, valid)]).Wave).Type;
        return $"{t.Icon} {t.Display.ToUpperInvariant()} (default)";
    }

    /// <summary>The READY section's vote row (§12.4–§12.5).</summary>
    private static string VoteRow(World w, int p, bool keyboard)
    {
        int vs = w.VoteSlot;
        if (vs < 0) return "";
        int v = w.VoteOf(p);
        string x = keyboard ? "L" : "Ⓧ";
        bool solo = w.Setup.PlayerCount == 1;
        if (v >= 0)
        {
            WaveTypeDef t = w.Content.Wave(w.BranchAt(vs, v).Wave).Type;
            return $"Vote: {t.Icon} {t.Display.ToUpperInvariant()} · {x} {(solo ? "change" : "clear my vote")}";
        }
        return solo ? $"No vote · {x} vote" : "No vote yet · you'll get a last call";
    }
}
