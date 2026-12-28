using System;
using System.Globalization;
using Evolve.Core.Bots;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Trailer capture (marketing/trailer): <c>--demo --trailer</c> lets the bots play every demo slot for real (moving,
/// hand-aiming aimed weapons, dashing), hides the "DEMO" dev line (and, without <c>--demo</c>, the menu over its live backdrop), and <c>--quit-at &lt;s&gt;</c> ends the run at that
/// game time so Godot's Movie Maker (<c>--write-movie</c>) closes its file cleanly. Under <c>--trailer</c> the HUD drops the
/// "GOD" debug tag, so god mode can hold a shot. Off unless the flag is given.
/// </summary>
public partial class Main
{
    private bool _trailer;
    private double _quitAt = -1;

    private void ParseTrailerArgs(string[] args)
    {
        _trailer = Array.IndexOf(args, "--trailer") >= 0;
        Ui.WaveHud.HideGodTag = _trailer; // god mode holds a shot; the debug tag stays off camera
        if (Arg(args, "--quit-at") is string q) _quitAt = double.Parse(q, CultureInfo.InvariantCulture);
    }

    /// <summary>Bots in every slot while a wave runs; the break is left to the demo's own bot shopper.</summary>
    private void TrailerStep(World w)
    {
        if (!w.InBreak) BotInput.Fill(w, _commands);
        else Array.Clear(_commands);
    }

    /// <summary>
    /// Once a frame: under <c>--trailer</c> the main menu (no <c>--demo</c>) shows only its live backdrop. True once
    /// <c>--quit-at</c> has passed (the caller stops and quits).
    /// </summary>
    private bool TrailerQuitDue()
    {
        if (_trailer && _mode == Mode.Menu) _menu?.HideForCapture();
        if (_quitAt < 0 || _elapsed < _quitAt) return false;
        GD.Print($"trailer: quit at {_elapsed:0.00}s tick {_session?.World.Tick}");
        _stopped = true;
        GetTree().Quit(0);
        return true;
    }
}
