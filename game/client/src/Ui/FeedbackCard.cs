using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Input;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>What the note card produced.</summary>
public sealed record NoteResult(int Slot, string[] Tags, int? Rating, string Text, Image? Shot);

/// <summary>
/// The playtest note card (docs/tech/playtest-tools.md): F2 anywhere, or Start › NOTE on a pad. The game holds while it's
/// up. Rows: tags (toggle any), a −2…+2 rating, free text (keyboard; optional), SAVE. The screenshot is the frame from
/// just before the card opened. Pads: d-pad, A, Start saves, B cancels. Keyboard: arrows, Enter, Esc; type in the text row.
/// </summary>
public sealed class FeedbackCard
{
    private const float X = 220, Y = 120, W = 840, H = 560;
    private static readonly string[] RatingWords = ["bad", "meh", "ok", "good", "great"];
    private static readonly string[] RatingGlyphs = ["−−", "−", "○", "+", "++"];
    private readonly CanvasLayer _layer;
    private readonly UiCanvas _canvas;
    private readonly LineEdit _text;
    private readonly MenuEdges _pad = new();
    private readonly KeyEdges _keys = new();
    private string[] _tags = [];
    private readonly HashSet<int> _on = [];
    private int _row, _tagCursor, _rating = -1, _slot;
    private DeviceId? _device;
    private string _where = "";
    private Image? _shot;
    private Action<NoteResult>? _done;

    public FeedbackCard(Node parent)
    {
        _layer = new CanvasLayer { Layer = 8, Visible = false };
        parent.AddChild(_layer);
        _canvas = new UiCanvas(Paint);
        _layer.AddChild(_canvas);
        _text = new LineEdit { PlaceholderText = "What happened? (optional: Enter saves)", MaxLength = 400, Visible = false };
        _text.AddThemeStyleboxOverride("normal", new StyleBoxFlat { BgColor = new Color("#0e1117"), BorderColor = Ui.CardLine, BorderWidthBottom = 2, BorderWidthTop = 2, BorderWidthLeft = 2, BorderWidthRight = 2, ContentMarginLeft = 10, CornerRadiusBottomLeft = 4, CornerRadiusBottomRight = 4, CornerRadiusTopLeft = 4, CornerRadiusTopRight = 4 });
        _layer.AddChild(_text);
    }

    public bool Visible => _layer.Visible;

    /// <summary>Open for a player. <paramref name="shot"/>: the frame before the card (taken by the caller).</summary>
    public void Open(int slot, DeviceId? device, string where, string[] tags, Image? shot, Action<NoteResult> done)
    {
        _slot = slot;
        _device = device;
        _where = where;
        _tags = tags.Length > 0 ? tags : ["Bug", "Idea"];
        _on.Clear();
        _row = 0;
        _tagCursor = 0;
        _rating = -1;
        _shot = shot;
        _done = done;
        _pad.Reset();
        _keys.Reset();
        _text.Text = "";
        _layer.Visible = true;
        // Keyboard openers land in the text row (typing first is the common case); pads start on the tags.
        if (device is null or { Kind: DeviceKind.KeyboardMouse }) _row = 2;
        Focus();
    }

    public void Close()
    {
        _layer.Visible = false;
        _text.Visible = false;
        _text.ReleaseFocus();
        _done = null;
        _shot = null;
    }

    /// <summary>Per frame while visible.</summary>
    public void Update(double delta)
    {
        if (!Visible) return;
        int dx = 0, dy = 0;
        bool confirm = false, save = false, cancel = false;
        if (_device is DeviceId d && d.Kind == DeviceKind.Pad)
        {
            _pad.Update(MenuButtons.Read(d, false), (float)delta);
            dx = _pad.StepX;
            dy = _pad.StepY;
            confirm = _pad.Pressed(Btn.A);
            save = _pad.Pressed(Btn.Start) || _pad.Pressed(Btn.Y);
            cancel = _pad.Pressed(Btn.B);
        }
        _keys.Update();
        bool typing = _row == 2;
        dy += (_keys.Pressed(Key.Down) ? 1 : 0) - (_keys.Pressed(Key.Up) ? 1 : 0) + (_keys.Pressed(Key.Tab) ? 1 : 0);
        if (!typing) dx += (_keys.Pressed(Key.Right) ? 1 : 0) - (_keys.Pressed(Key.Left) ? 1 : 0);
        if (_keys.Pressed(Key.Enter) || _keys.Pressed(Key.KpEnter)) { if (typing || _row == 3) save = true; else confirm = true; }
        if (!typing && _keys.Pressed(Key.Space)) confirm = true;
        if (_keys.Pressed(Key.Escape)) cancel = true;
        if (_keys.Pressed(Key.F2)) save = true;

        if (cancel) { Close(); return; }
        if (dy != 0) { _row = Math.Clamp(_row + Math.Sign(dy), 0, 3); Focus(); }
        switch (_row)
        {
            case 0:
                if (dx != 0) _tagCursor = (_tagCursor + dx + _tags.Length) % _tags.Length;
                if (confirm && !_on.Remove(_tagCursor)) _on.Add(_tagCursor);
                break;
            case 1:
                if (dx != 0) _rating = Math.Clamp((_rating < 0 ? 2 : _rating) + dx, 0, 4);
                if (confirm) { _row = 2; Focus(); }
                break;
            case 2:
                if (confirm) { _row = 3; Focus(); }
                break;
            case 3:
                if (confirm) save = true;
                break;
        }
        if (save)
        {
            Action<NoteResult>? done = _done;
            var result = new NoteResult(_slot, [.. _on.Order().Select(i => _tags[i])], _rating < 0 ? null : _rating - 2, _text.Text.Trim(), _shot);
            Close();
            done?.Invoke(result);
            return;
        }
        _canvas.QueueRedraw();
    }

    private void Focus()
    {
        if (_row == 2) _text.CallDeferred(Control.MethodName.GrabFocus);
        else _text.ReleaseFocus();
    }

    private void Paint(UiCanvas c)
    {
        c.DrawRect(new Rect2(-3000, -3000, Ui.W + 6000, Ui.H + 6000), new Color(0, 0, 0, 0.55f));
        var card = new Rect2(X, Y, W, H);
        Color frame = _slot >= 0 ? Ui.PlayerColor(_slot) : Ui.Txt2;
        Ui.Box(c, card, Ui.ModalBg, frame, 3, 8);
        Ui.Text(c, new Vector2(X + 32, Y + 22), _slot >= 0 ? $"PLAYTEST NOTE · P{_slot + 1}" : "PLAYTEST NOTE", 32, Ui.Txt, Ui.Bold, W - 64);
        Ui.Text(c, new Vector2(X + 32, Y + 66), _where, 22, Ui.Txt2, null, W - 64);
        float y = Y + 110;

        // Row 0: tags (flow layout).
        RowLabel(c, 0, y, "TAGS");
        float x = X + 170, rowY = y;
        for (int i = 0; i < _tags.Length; i++)
        {
            float w = Ui.Width(_tags[i], 22) + 28;
            if (x + w > X + W - 32) { x = X + 170; rowY += 44; }
            var r = new Rect2(x, rowY, w, 36);
            bool on = _on.Contains(i), cur = _row == 0 && _tagCursor == i;
            Ui.Box(c, r, on ? Ui.Txt : Ui.Card, cur ? Ui.Txt : Ui.CardLine, cur ? 3 : 1, 18);
            Ui.TextMid(c, r.Position + new Vector2(14, 0), 36, _tags[i], 22, on ? Ui.ModalBg : Ui.Txt, on ? Ui.Bold : null);
            x += w + 10;
        }
        y = rowY + 64;

        // Row 1: rating.
        RowLabel(c, 1, y, "RATING");
        x = X + 170;
        for (int i = 0; i < 5; i++)
        {
            var r = new Rect2(x, y, 116, 52);
            bool on = _rating == i, cur = _row == 1 && (_rating < 0 ? i == 2 : on);
            Ui.Box(c, r, on ? Ui.Txt : Ui.Card, cur ? Ui.Txt : Ui.CardLine, cur ? 3 : 1, 6);
            Ui.Text(c, r.Position + new Vector2(0, 2), RatingGlyphs[i], 24, on ? Ui.ModalBg : Ui.Txt, Ui.Bold, 116, HorizontalAlignment.Center);
            Ui.Text(c, r.Position + new Vector2(0, 26), RatingWords[i], 20, on ? Ui.ModalBg : Ui.Txt2, null, 116, HorizontalAlignment.Center);
            x += 126;
        }
        y += 84;

        // Row 2: text (a real LineEdit, placed over the design-space rect).
        RowLabel(c, 2, y, "NOTE");
        var tr = new Rect2(X + 170, y - 4, W - 202, 48);
        if (_row == 2) Ui.Frame(c, tr.Grow(4), Ui.Txt, 2, 6);
        PlaceText(c, tr);
        bool pad = _device is { Kind: DeviceKind.Pad };
        Ui.Text(c, new Vector2(X + 170, y + 50), pad ? "Typing needs a keyboard: skip it, or type on the keyboard now." : "Type here. Enter saves; ↑↓ move between rows.", 20, Ui.Off, null, W - 202);
        y += 96;

        // Row 3: save.
        var sb = new Rect2(X + 170, y, 220, 48);
        Ui.Box(c, sb, _row == 3 ? Ui.Card : Colors.Transparent, _row == 3 ? Ui.Txt : Ui.CardLine, _row == 3 ? 3 : 1, 6);
        Ui.TextMid(c, sb.Position + new Vector2(0, 0), 48, "SAVE NOTE", 24, Ui.Txt, Ui.Bold, 220, HorizontalAlignment.Center);
        Ui.Text(c, new Vector2(X + 410, y + 12), _shot != null ? "+ screenshot, wave, clock, HP, build" : "+ wave, clock, HP, build", 20, Ui.Txt2, null, W - 440);

        Ui.Hints(c, new Vector2(X + 32, Y + H - 44), 32,
            pad ? [("↑↓", "Row"), ("◀▶", "Choose"), ("A", "Toggle"), ("Start", "Save"), ("B", "Cancel")]
                : [("↑↓", "Row"), ("◀▶", "Choose"), ("A", "Toggle / save"), ("Start", "Cancel")], !pad, 22, X + W - 32);
    }

    private void RowLabel(UiCanvas c, int row, float y, string label)
    {
        if (_row == row) c.DrawRect(new Rect2(X + 18, y + 4, 4, 28), Ui.Txt);
        Ui.Text(c, new Vector2(X + 32, y + 6), label, 22, _row == row ? Ui.Txt : Ui.Off, Ui.Bold, 130);
    }

    private void PlaceText(UiCanvas c, Rect2 design)
    {
        _text.Visible = true;
        float s = c.DesignScale;
        _text.Position = c.Offset + design.Position * s;
        _text.Size = design.Size * s;
        _text.AddThemeFontSizeOverride("font_size", Math.Max(10, (int)(22 * s * Ui.TextScale)));
    }
}

/// <summary>Edge detection for a few keyboard keys (overlays that must not read WASD while the player types).</summary>
public sealed class KeyEdges
{
    private readonly Dictionary<Key, bool> _prev = [];
    private readonly HashSet<Key> _pressed = [];
    private bool _primed;
    private static readonly Key[] Watched = [Key.Up, Key.Down, Key.Left, Key.Right, Key.Enter, Key.KpEnter, Key.Escape, Key.Space, Key.Tab, Key.F1, Key.F2, Key.F4, Key.F6, Key.R, Key.Backspace];

    public void Reset() => _primed = false;

    public void Update()
    {
        _pressed.Clear();
        foreach (Key k in Watched)
        {
            bool down = Input.IsPhysicalKeyPressed(k);
            if (_primed && down && !_prev.GetValueOrDefault(k)) _pressed.Add(k);
            _prev[k] = down;
        }
        _primed = true;
    }

    public bool Pressed(Key k) => _pressed.Contains(k);
}
