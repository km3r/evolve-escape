using System;
using System.Collections.Generic;
using Evolve.Core.Input;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// The mouse on a menu a run opens (the break, the vote, pause, its confirm cards, BUILDS, results). While a screen paints it notes what can be
/// clicked: its own rows and buttons as numbered spots, and every hint in a keyboard player's hint bar as that hint's key.
/// The next frame, pointing at a spot moves the focus there, holding the left button is holding Enter on it (so holds and
/// press-twice work as they do on the keyboard), a click on a hint is its key, and the right button is Back. All of it goes
/// into the keyboard's own <see cref="MenuButtons"/>, so the mouse can never do more than the keys.
/// </summary>
public sealed class MenuMouse
{
    private const float Slop = 8f;
    private const double Rest = 0.08;

    /// <summary>The mouse of the screen being painted now (null: nobody collects).</summary>
    public static MenuMouse? Painting { get; private set; }

    private readonly List<(Rect2 Rect, int Spot, string Key)> _areas = [];
    private Vector2 _at = new(-1, -1), _from = new(-1, -1);
    private bool _left, _right, _moved, _click, _going;
    private double _still;
    private (int Spot, string Key)? _held;

    /// <summary>Self-test: the mouse is here with these buttons down (design pixels), instead of the real one.</summary>
    public (Vector2 At, bool Left, bool Right)? Fake { get; set; }

    /// <summary>Where the cursor is, in design pixels.</summary>
    public Vector2 At => _at;

    /// <summary>It moved or clicked this frame, so the focus follows it (a resting cursor never takes the focus from the keys).</summary>
    public bool Active => _moved || _click;

    /// <summary>It clicked this frame.</summary>
    public bool Clicked => _click;

    /// <summary>
    /// It came to rest this frame. A screen whose buttons act on the focused thing follows this instead of
    /// <see cref="Active"/>, so passing over other things on the way to a button doesn't change what it acts on.
    /// </summary>
    public bool Settled { get; private set; }

    /// <summary>The spot under the cursor even where a key's words are drawn over it, or −1.</summary>
    public int Under => _areas.FindLastIndex(a => a.Key.Length == 0 && a.Rect.HasPoint(_at)) is var i and >= 0 ? _areas[i].Spot : -1;

    /// <summary>The spot under the cursor, or −1.</summary>
    public int Over => Find() is { Key.Length: 0 } a ? a.Spot : -1;

    /// <summary>Collects what <paramref name="paint"/> draws as clickable.</summary>
    public void Paint(Action paint)
    {
        _areas.Clear();
        Painting = this;
        try { paint(); }
        finally { Painting = null; }
    }

    /// <summary>A row or button of the screen's own.</summary>
    public void Spot(Rect2 r, int spot) => _areas.Add((r, spot, ""));

    /// <summary>A button's picture with its words: clicking it presses that button.</summary>
    public void Key(Rect2 r, string key) => _areas.Add((r, -1, key));

    /// <summary>"◀▶ words": the first arrow is ←, the rest →.</summary>
    public void Arrows(Rect2 r, float first)
    {
        Key(r with { Size = new Vector2(first, r.Size.Y) }, "Left");
        Key(new Rect2(r.Position.X + first, r.Position.Y, r.Size.X - first, r.Size.Y), "Right");
    }

    /// <summary>A card covers everything drawn so far: none of it can be clicked.</summary>
    public void Cover() => _areas.Clear();

    /// <summary>The same for a card over one player's panel.</summary>
    public void Cover(Rect2 r) => _areas.RemoveAll(a => r.HasPoint(a.Rect.GetCenter()));

    /// <summary>The screen did this click itself: it isn't Enter.</summary>
    public void Drop() => _held = null;

    /// <summary>What's held down is this key instead of Enter, until the button is let go.</summary>
    public void Grab(string key) => _held = (-1, key);

    /// <summary>The middle of a spot or a hint as last drawn (self-test), or null.</summary>
    public Vector2? Centre(int spot, string key = "") => _areas.FindLastIndex(a => a.Spot == spot && a.Key == key) is var i and >= 0 ? _areas[i].Rect.GetCenter() : null;

    /// <summary>Reads the mouse. <paramref name="on"/>: this screen takes input now; a button already down when it starts to is ignored until released.</summary>
    public void Update(UiCanvas canvas, bool on, double dt = 1 / 60.0)
    {
        (Vector2 m, bool left, bool right) = Fake ?? (DisplayServer.GetName() == "headless" || !canvas.IsInsideTree() ? (new Vector2(-1, -1), false, false)
            : (canvas.ToDesign(canvas.GetViewport().GetMousePosition()), Input.IsMouseButtonPressed(MouseButton.Left), Input.IsMouseButtonPressed(MouseButton.Right)));
        _click = on && left && !_left;
        _moved = on && _from.X >= 0 && m.DistanceTo(_from) >= Slop;
        if (!on) (_from, _held) = (new Vector2(-1, -1), null); // the first frame only notes where it is
        else if (_from.X < 0 || _moved) _from = m;
        (_still, _going) = _moved ? (0, true) : (_still + dt, _going && on);
        Settled = _going && _still >= Rest;
        if (Settled) _going = false;
        bool back = on && right && !_right;
        (_at, _left, _right) = (m, left, right);
        if (!on) return;
        if (Active && Fake == null) Input.MouseMode = Input.MouseModeEnum.Visible;
        if (back) _held = (-1, "B");
        else if (_click) _held = Find() is { } a ? (a.Spot, a.Key) : null;
        else if (!left && !right) _held = null;
        else if (_held is { Spot: >= 0 } h && Over != h.Spot) _held = null; // slid off the button: let go
    }

    /// <summary>What the mouse holds down, as the keyboard's buttons.</summary>
    public void Press(ref MenuButtons b)
    {
        if (_held is not { } h) return;
        if (h.Spot >= 0) b.Set(Btn.A, true);
        else if (Enum.TryParse(h.Key.StartsWith("hold ", StringComparison.Ordinal) ? h.Key[5..] : h.Key, out Btn k)) b.Set(k, true);
    }

    private (Rect2 Rect, int Spot, string Key)? Find()
    {
        for (int i = _areas.Count - 1; i >= 0; i--) if (_areas[i].Rect.HasPoint(_at)) return _areas[i]; // the last drawn is on top
        return null;
    }
}
