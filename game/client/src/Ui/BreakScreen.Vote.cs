using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// The choice-point vote board (ui-ux.md §12, Q-100 UQ-1/UQ-5): one shared full-screen board at the start of a choice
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
            if (!w.IsActive(p) || w.VoteOf(p) >= 0) continue;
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
        int dx = e.StepX;
        if (dx != 0) _boardFocus[p] = Math.Clamp(_boardFocus[p] + dx, 0, valid.Count - 1); // no wrap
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

    // ------------------------------------------------------------------ drawing (§12.2)

    private void BoardPaint(UiCanvas c, World w)
    {
        int vs = w.VoteSlot;
        IReadOnlyList<int> valid = w.ValidBranches(vs);
        RunView run = w.Run!.Value;
        RunSlot slot = w.SlotAt(vs);
        bool last = LastCall(w);
        int n = w.Setup.PlayerCount;
        // Top strip: title · each player's state · timer.
        string where = slot.BiomeId != null ? $"{ObjectiveHud.SlotLabel(w, vs)} of {w.Content.Biome(slot.BiomeId).Display}" : $"wave {vs + 1}";
        string title = last ? "LAST CALL" : "CHOOSE THE NEXT WAVE";
        Ui.Text(c, new Vector2(38, 24), title, 36, last ? new Color("#FF4D6D") : Ui.Txt, Ui.Bold);
        float wx = 38 + Ui.Width(title, 36, Ui.Bold) + 16;
        Ui.Text(c, new Vector2(wx, 32), "· " + where, 26, Ui.Txt2);
        float sx = MathF.Max(700, wx + Ui.Width("· " + where, 26) + 32);
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!w.IsActive(p)) continue;
            Ui.Draw(c, Ui.Shape(p), new Vector2(sx, 32), 26, Ui.PlayerColor(p));
            Ui.Text(c, new Vector2(sx + 28, 28), StateGlyph(w, p), 26, Ui.Txt, Ui.Bold);
            sx += 74;
        }
        float? left = last ? w.VoteGraceTicksLeft / (float)SimConstants.TickRate
            : n >= 2 && _boardOpen ? MathF.Max(0f, BoardSeconds(w) - (float)(_time - _boardAt)) : null;
        if (left is float secs)
        {
            float total = last ? w.Content.Run(run.Id).VoteGraceSeconds : BoardSeconds(w);
            var bar = new Rect2(1040, 40, 120, 8);
            c.DrawRect(bar, new Color(0, 0, 0, 0.6f));
            c.DrawRect(new Rect2(bar.Position, new Vector2(bar.Size.X * Math.Clamp(secs / MathF.Max(0.1f, total), 0f, 1f), bar.Size.Y)), Ui.Txt);
            int s = (int)MathF.Ceiling(secs);
            Ui.Text(c, new Vector2(1168, 26), $"{s / 60}:{s % 60:00}", 30, Ui.Txt, Ui.Bold);
        }
        if (last)
        {
            string waiting = string.Join(" ", Enumerable.Range(0, 4).Where(p => w.IsActive(p) && w.VoteOf(p) == -1).Select(p => $"P{p + 1}"));
            if (waiting.Length > 0) Ui.Text(c, new Vector2(38, 70), "waiting on " + waiting, 22, Ui.Txt2);
        }
        // Branch cards.
        int k = valid.Count;
        float cw = k <= 2 ? 420 : 360, gap = 24, total0 = k * cw + (k - 1) * gap, x0 = (Ui.W - total0) / 2;
        int[] votes = valid.Select(b => Enumerable.Range(0, 4).Count(p => w.IsActive(p) && w.VoteOf(p) == b)).ToArray();
        int best = votes.Length > 0 ? votes.Max() : 0;
        bool tie = best > 0 && votes.Count(v => v == best) > 1;
        bool solo = w.Setup.PlayerCount == 1;
        for (int i = 0; i < k; i++)
        {
            // §19.4 (user: "vote highlight a little non obvious"): a looked-at card lifts 8 px and brightens; solo it also
            // gets a white frame and the other cards dim.
            bool looked = Enumerable.Range(0, SimConstants.MaxPlayers).Any(p => w.IsActive(p) && _boardFocus[p] == i);
            var r = new Rect2(x0 + i * (cw + gap), looked ? 96 : 104, cw, 496);
            BranchCard(c, w, vs, valid[i], r, votes[i] == best && best > 0, tie && votes[i] == best, looked);
            if (solo && looked) Ui.Frame(c, r, Colors.White, 3f, 8);
            if (solo && !looked) c.DrawRect(r, new Color(0, 0, 0, 0.3f));
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
                if (w.IsActive(p) && _boardFocus[p] == i) Bracket(c, r, p);
        }
        // Player row.
        float[] cols = [38, 341, 644, 947];
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!w.IsActive(p)) continue;
            var r = new Rect2(cols[p], 640, 295, 136);
            bool pulse = last && w.VoteOf(p) == -1;
            float a = pulse ? 0.6f + 0.4f * (0.5f + 0.5f * MathF.Sin((float)_time * Mathf.Tau)) : 1f;
            Ui.Box(c, r, Ui.Panel, Ui.PlayerColor(p) with { A = a }, 2, 6);
            Ui.Draw(c, Ui.Shape(p), r.Position + new Vector2(14, 14), 22, Ui.PlayerColor(p));
            bool kb = Ui.IsKeyboard(DeviceOf(p));
            Ui.Text(c, r.Position + new Vector2(44, 10), $"P{p + 1}{(kb ? " keyboard" : "")}", 22, Ui.Txt2);
            Ui.Text(c, r.Position + new Vector2(14, 44), StateLine(w, p, vs), 26, Ui.Txt, Ui.Bold, r.Size.X - 28);
            Ui.Hints(c, r.Position + new Vector2(14, 92), 30, HintsFor(w, p), kb, 22, r.End.X - 10);
        }
    }

    private string StateGlyph(World w, int p)
    {
        int v = w.VoteOf(p);
        if (v >= 0) return "✓";
        if (v == World.NoVote) return "—";
        return _board[p] == BoardState.Later && !LastCall(w) ? "⏭" : "☐"; // not voted: a hollow square, not "…" (§19.6)
    }

    private string StateLine(World w, int p, int vs)
    {
        int v = w.VoteOf(p);
        if (v >= 0)
        {
            BranchDef b = w.BranchAt(vs, v);
            WaveTypeDef t = w.Content.Wave(b.Wave).Type;
            return $"✓ {t.Icon} {t.Display.ToUpperInvariant()}";
        }
        if (v == World.NoVote) return "— no vote";
        return _board[p] == BoardState.Later && !LastCall(w) ? "⏭ later" : "choosing";
    }

    private List<(string, string)> HintsFor(World w, int p)
    {
        if (_boardReadyMode && w.Setup.PlayerCount == 1) return [("A", "Vote and ready"), ("X", "Ready, no vote"), ("B", "Back")];
        int v = w.VoteOf(p);
        if (v >= 0) return [("A", "Move vote"), ("B", "Clear")];
        if (LastCall(w)) return [("A", "Vote"), ("B", "No vote")];
        return [("A", "Vote"), ("B", _board[p] == BoardState.Later ? "Choose" : "Later")];
    }

    private static void BranchCard(CanvasItem c, World w, int vs, int branch, Rect2 r, bool leader, bool tie, bool looked = false)
    {
        BranchDef b = w.BranchAt(vs, branch);
        CompiledWave wave = w.Content.Wave(b.Wave);
        WaveTypeDef t = wave.Type;
        Ui.Box(c, r, looked ? Ui.Card.Lightened(0.1f) : Ui.Card, Ui.CardLine, 1, 8); // the leader is a tag, not a white frame (it read as focus)
        float x = r.Position.X + 22, y = r.Position.Y + 18, wmax = r.Size.X - 44;
        Ui.Text(c, new Vector2(x, y), $"{t.Icon} {t.Display.ToUpperInvariant()}", 36, Ui.Txt, Ui.Bold, wmax);
        string tag = tie ? "TIE" : leader ? "▸ LEADING" : "";
        if (tag.Length > 0) Ui.Text(c, new Vector2(r.End.X - 22 - Ui.Width(tag, 22, Ui.Bold), r.End.Y - 50), tag, 22, Ui.Txt, Ui.Bold);
        y += 50;
        foreach (string line in Ui.Wrap(t.HudGoal ?? wave.Def.Display, 26, wmax, 2)) { Ui.Text(c, new Vector2(x, y), line, 26, Ui.Txt); y += 32; }
        y += 6;
        string limits = !t.LimitTrack ? "no limit"
            : (wave.Def.TargetSeconds is float tg ? $"◆ goal {Mmss(tg)} · " : "") + $"✗ {Mmss(wave.Def.HardLimitSeconds)}";
        Ui.Text(c, new Vector2(x, y), limits, 22, Ui.Txt2);
        y += 40;
        c.DrawLine(new Vector2(x, y), new Vector2(r.End.X - 22, y), Ui.Rule, 1);
        y += 14;
        BranchRewardDef? rw = b.Reward is string id ? w.Content.BranchReward(id).Def : null;
        Ui.Text(c, new Vector2(x, y), rw != null ? $"{rw.Icon} {rw.Display.ToUpperInvariant()}" : "— NORMAL", 30, Ui.Txt, Ui.Bold, wmax);
        y += 42;
        foreach (string line in Ui.Wrap(rw?.CardText ?? "No extra prize", 24, wmax, 3)) { Ui.Text(c, new Vector2(x, y), line, 24, Ui.Txt); y += 30; }
        y += 8;
        string rule = rw is { KeptOnFail: true } ? "opens even if you fail" : rw == null || !rw.Prize ? "" : "clear it to earn it";
        if (b.Default) rule = rule.Length > 0 ? rule + " · plays if nobody votes" : "plays if nobody votes";
        if (rule.Length > 0) foreach (string line in Ui.Wrap(rule, 22, wmax, 2)) { Ui.Text(c, new Vector2(x, y), line, 22, Ui.Txt2); y += 28; }
        // Voter row: one solid pip per voter, slot order.
        float px = x;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!w.IsActive(p) || w.VoteOf(p) != branch) continue;
            Ui.Draw(c, Ui.Shape(p), new Vector2(px, r.End.Y - 52), 28, Ui.PlayerColor(p));
            px += 40;
        }
    }

    private static string Mmss(float seconds)
    {
        int s = (int)MathF.Round(seconds);
        return $"{s / 60}:{s % 60:00}";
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
        string[] shapes = ["●", "▲", "■", "◆"];
        for (int i = 0; i < valid.Count; i++)
        {
            WaveTypeDef t = w.Content.Wave(w.BranchAt(vs, valid[i]).Wave).Type;
            string voters = string.Concat(Enumerable.Range(0, 4).Where(p => w.IsActive(p) && w.VoteOf(p) == valid[i]).Select(p => shapes[p]));
            parts.Add($"{(votes[i] == best && best > 0 ? "▸ " : "")}{t.Icon} {t.Display.ToUpperInvariant()} {(voters.Length > 0 ? voters : "—")}");
        }
        string none = string.Concat(Enumerable.Range(0, 4).Where(p => w.IsActive(p) && w.VoteOf(p) < 0).Select(p => shapes[p]));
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
