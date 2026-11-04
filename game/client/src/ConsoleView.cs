using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Debug;
using Godot;

namespace Evolve.Client;

/// <summary>
/// The in-game debug console (M0 Issue 12). The backquote key (`) opens it; Enter runs a line; Esc or ` closes it.
/// Lines go to <see cref="Evolve.Core.Replay.RunSession.Console"/>, so they are sim commands: recorded in the replay
/// and identical headless. While it is open the keyboard doesn't move P1.
/// </summary>
public sealed class ConsoleView
{
    private readonly LineEdit _input;
    private readonly Label _output;
    private readonly Panel _panel;
    private readonly List<string> _lines = ["debug console: type 'help'"];
    private readonly Func<string, DebugResult> _run;
    private bool _prevToggle, _prevEscape;

    public ConsoleView(Node parent, Func<string, DebugResult> run)
    {
        _run = run;
        var layer = new CanvasLayer { Layer = 10 };
        parent.AddChild(layer);
        _panel = new Panel { Position = new Vector2(0, 0), Size = new Vector2(1280, 250), Visible = false };
        _panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new Color(0f, 0f, 0f, 0.78f) });
        layer.AddChild(_panel);
        _output = new Label { Position = new Vector2(12, 8), Size = new Vector2(1256, 200), VerticalAlignment = VerticalAlignment.Bottom, ClipText = true };
        _output.AddThemeFontSizeOverride("font_size", 14);
        _output.AddThemeColorOverride("font_color", new Color(0.85f, 1f, 0.85f));
        _panel.AddChild(_output);
        _input = new LineEdit { Position = new Vector2(12, 212), Size = new Vector2(1256, 30), PlaceholderText = "spawn crawler 20 · give weapon flare-pistol · god · seed · help" };
        _panel.AddChild(_input);
        _input.TextSubmitted += Submit;
        Refresh();
    }

    public bool IsOpen => _panel.Visible;

    /// <summary>Poll the toggle keys once per frame.</summary>
    public void Update()
    {
        bool toggle = Input.IsPhysicalKeyPressed(Key.Quoteleft);
        bool escape = Input.IsPhysicalKeyPressed(Key.Escape);
        if (toggle && !_prevToggle) SetOpen(!IsOpen);
        else if (escape && !_prevEscape && IsOpen) SetOpen(false);
        _prevToggle = toggle;
        _prevEscape = escape;
    }

    private void SetOpen(bool open)
    {
        _panel.Visible = open;
        if (open)
        {
            _input.Clear();
            _input.CallDeferred(Control.MethodName.GrabFocus);
        }
        else _input.ReleaseFocus();
    }

    private void Submit(string text)
    {
        string line = text.Replace("`", "").Trim();
        _input.Clear();
        if (line.Length == 0) return;
        DebugResult r = _run(line);
        _lines.Add("> " + line);
        _lines.AddRange(r.Output.Replace("\r\n", "\n").Split('\n'));
        Refresh();
    }

    private void Refresh() => _output.Text = string.Join("\n", _lines.TakeLast(11));
}
