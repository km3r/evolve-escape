using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Evolve.Core.Input;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Checks of the running game that used to be done by hand (docs/qa/regression.md; 0.2 Issue 3), one per launch:
/// <c>--qa-probe unplug</c> and <c>--qa-probe front-end</c>. Each prints PASS or FAIL lines and ends the game with exit
/// code 0 or 1. <c>game/tools/qa-probes.ps1</c> runs them all. A probe is a script: every <c>yield</c> is one frame.
/// </summary>
public partial class Main
{
    private IEnumerator<bool>? _qaProbe;
    private bool _qaProbeRead;
    private int _qaFails;
    private double _qaTime;

    /// <summary>Per frame, before anything else reads input. True once the probe has ended the game.</summary>
    private bool StepQaProbe(double delta)
    {
        if (!_qaProbeRead)
        {
            _qaProbeRead = true;
            _qaProbe = Arg(OS.GetCmdlineUserArgs(), "--qa-probe") switch
            {
                null => null,
                "unplug" => ProbeUnplug(),
                "front-end" => ProbeFrontEnd(),
                string other => ProbeUnknown(other),
            };
        }
        if (_qaProbe == null) return false;
        _qaTime += delta;
        bool more;
        try { more = _qaProbe.MoveNext(); }
        catch (Exception e) { Check(false, $"the probe threw {e}"); more = false; }
        if (more && _qaTime < 60) return false;
        if (more) Check(false, $"still waiting after 60 s (mode {_mode}, tick {_session?.World.Tick})");
        GD.Print(_qaFails == 0 ? "QA-PROBE PASS" : "QA-PROBE FAIL");
        _qaProbe = null;
        _stopped = true;
        GetTree().Quit(_qaFails == 0 ? 0 : 1);
        return true;
    }

    private void Check(bool ok, string what)
    {
        if (!ok) _qaFails++;
        GD.Print($"{(ok ? "PASS" : "FAIL")}  {what}");
    }

    private IEnumerator<bool> ProbeUnknown(string name)
    {
        Check(false, $"no QA probe is called '{name}'");
        yield break;
    }

    /// <summary>
    /// Rows R8, R13, R15 and R17. Pads drop at <c>--qa-drop 2,4</c> (players) once the run has gone on for a second, and come
    /// back in reverse order. Nothing may move while one is gone: same tick, same state hash (votes, wallets, offers, the sync
    /// window and a second wind's timer are all in it). Each player keeps their own pad, and a wave waits for its countdown.
    /// </summary>
    private IEnumerator<bool> ProbeUnplug()
    {
        int[] drop = [.. (Arg(OS.GetCmdlineUserArgs(), "--qa-drop") ?? "1").Split(',').Select(s => int.Parse(s, CultureInfo.InvariantCulture) - 1)];
        while (_mode != Mode.Playing || _session == null) yield return true;
        World w = _session.World;
        for (double until = _qaTime + 1.0; _qaTime < until;) yield return true;
        bool wave = !w.InBreak;
        string where = wave ? $"in {w.Wave?.Id}" : w.VoteSlot >= 0 ? "in a vote" : "in the shop";
        if (w.SecondWindTicksLeft(0) > 0) where += ", during a second wind";
        DeviceId?[] pads = [.. Enumerable.Range(0, SimConstants.MaxPlayers).Select(s => _input.Router.DeviceInSlot(s))];
        foreach (int s in drop) _input.Router.DeviceDisconnected(pads[s]!.Value);
        int tick = w.Tick;
        ulong hash = w.ComputeHash();
        bool held = true;
        for (double until = _qaTime + 1.5; _qaTime < until;) { yield return true; held &= w.Tick == tick && w.ComputeHash() == hash; }
        Check(held && _input.Router.Paused, $"unplug {where}: everything holds at tick {tick}");
        for (int i = drop.Length - 1; i >= 0; i--)
        {
            Check(w.Tick == tick, $"still held with {i + 1} pad(s) gone");
            _input.Router.DeviceConnected(pads[drop[i]]!.Value);
            if (i > 0) for (double until = _qaTime + 0.3; _qaTime < until;) yield return true;
        }
        double back = _qaTime;
        while (w.Tick == tick) yield return true;
        double waited = _qaTime - back;
        Check(wave ? waited is > 2.5 and < 4.5 : waited < 1.0, FormattableString.Invariant($"back in: play goes on after {waited:0.0} s ({(wave ? "a wave counts down from 3" : "a break goes on at once")})"));
        Check(Enumerable.Range(0, SimConstants.MaxPlayers).All(s => _input.Router.DeviceInSlot(s) == pads[s]), "every player kept their own pad");
        for (double until = _qaTime + 0.5; _qaTime < until;) yield return true;
        Check(w.Tick > tick + 5 && !_input.Router.Paused, "and the run is running");
    }

    /// <summary>
    /// BUG-0007, with the engine's own key events (they go through <c>GodotInput.Poll</c>, which scripted menu keys skip):
    /// Enter on the title, Enter on PLAY, and select has the keyboard in and moving. Without a window the engine has no
    /// cursor, so select by mouse stays with the self-test's simulated one (BUG-0009).
    /// </summary>
    private IEnumerator<bool> ProbeFrontEnd()
    {
        static void Press(Key key, bool down) => Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down });
        IEnumerable<bool> Wait(double seconds) { for (double until = _qaTime + seconds; _qaTime < until;) yield return true; }
        IEnumerable<bool> Tap(Key key)
        {
            Press(key, true);
            foreach (bool f in Wait(0.1)) yield return f;
            Press(key, false);
            foreach (bool f in Wait(0.2)) yield return f;
        }
        while (_mode != Mode.Menu || _menu is not { Visible: true }) yield return true;
        _menu.RealInputHeadless = true;
        foreach (bool f in Wait(1.0)) yield return f;
        for (int k = 0; k < 6 && _mode == Mode.Menu; k++) foreach (bool f in Tap(Key.Enter)) yield return f; // the title, then PLAY
        Check(_mode == Mode.Joining, "Enter on the title and on PLAY opens select");
        while (_mode == Mode.Joining && _select == null) yield return true;
        if (_select is not { } sel) yield break;
        foreach (bool f in Wait(0.3)) yield return f;
        int slot = _input.Router.SlotOf(DeviceId.KeyboardMouse);
        Check(slot == 0 && sel.State.Players == 1, $"the keyboard that pressed it is P1 (slot {slot}, {sel.State.Players} in)");
        int from = sel.State.Cursor(0);
        foreach (bool f in Tap(Key.D)) yield return f;
        int right = sel.State.Cursor(0);
        foreach (bool f in Tap(Key.Left)) yield return f;
        Check(right != from && sel.State.Cursor(0) == from, $"D and the left arrow move its bracket ({from} to {right} and back to {sel.State.Cursor(0)})");
    }
}
