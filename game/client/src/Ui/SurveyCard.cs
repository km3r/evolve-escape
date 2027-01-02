using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Input;
using Evolve.Core.Menus;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// The playtest survey (docs/tech/playtest-tools.md): the after-wave pulse and a scenario's end-of-run questions. Every
/// joined player answers in their own column on their own device at the same time: ◀▶ picks, A confirms and moves on,
/// ↑ goes back, B skips the rest. The game holds until everyone is done.
/// </summary>
public sealed class SurveyCard
{
    private readonly CanvasLayer _layer;
    private readonly UiCanvas _canvas;
    private SurveyQuestionDef[] _questions = [];
    private readonly List<Column> _cols = [];
    private string _title = "";
    private Action<Dictionary<int, Dictionary<string, string>>>? _done;
    private readonly Queue<string> _script = new();
    private double _scriptWait;

    /// <summary>Agents (<c>--survey-keys "right A"</c>): presses every player makes, one every quarter second (left right up down A B).</summary>
    public void Script(string keys)
    {
        foreach (string k in keys.Split(' ', StringSplitOptions.RemoveEmptyEntries)) _script.Enqueue(k);
    }

    private sealed class Column
    {
        public int Slot;
        public DeviceId Device;
        public readonly MenuEdges Pad = new();
        public readonly KeyEdges Keys = new();
        public int Question;
        public int[] Cursor = [];
        public readonly Dictionary<string, string> Answers = new(StringComparer.Ordinal);
        public bool Done, Skipped;
    }

    public SurveyCard(Node parent)
    {
        _layer = new CanvasLayer { Layer = 8, Visible = false };
        parent.AddChild(_layer);
        _canvas = new UiCanvas(Paint);
        _layer.AddChild(_canvas);
    }

    public bool Visible => _layer.Visible;

    /// <summary>Ask <paramref name="questions"/> of each (slot, device). <paramref name="done"/> gets slot → answers (skippers absent).</summary>
    public void Open(string title, SurveyQuestionDef[] questions, IEnumerable<(int Slot, DeviceId Device)> players, Action<Dictionary<int, Dictionary<string, string>>> done)
    {
        _title = title;
        _questions = questions;
        _done = done;
        _cols.Clear();
        foreach (var (slot, device) in players.OrderBy(p => p.Slot))
            _cols.Add(new Column
            {
                Slot = slot, Device = device,
                Cursor = [.. questions.Select(q => q.Start >= 0 ? Math.Clamp(q.Start, 0, q.Options.Length - 1) : (q.Options.Length - 1) / 2)],
            });
        foreach (Column c in _cols) { c.Pad.Reset(); c.Keys.Reset(); }
        _layer.Visible = _cols.Count > 0 && questions.Length > 0;
        if (!_layer.Visible) done(new());
    }

    public void Close() => _layer.Visible = false;

    public void Update(double delta)
    {
        if (!Visible) return;
        string? scripted = null;
        if (_script.Count > 0 && (_scriptWait += delta) >= 0.25) { _scriptWait = 0; scripted = _script.Dequeue(); }
        foreach (Column col in _cols)
        {
            if (col.Done) continue;
            int dx, dy;
            bool a, b;
            if (col.Device.Kind == DeviceKind.Pad)
            {
                col.Pad.Update(MenuButtons.Read(col.Device, false), (float)delta);
                (dx, dy, a, b) = (col.Pad.StepX, col.Pad.StepY, col.Pad.Pressed(Btn.A), col.Pad.Pressed(Btn.B));
            }
            else
            {
                col.Keys.Update();
                dx = (col.Keys.Pressed(Key.Right) ? 1 : 0) - (col.Keys.Pressed(Key.Left) ? 1 : 0);
                dy = (col.Keys.Pressed(Key.Down) ? 1 : 0) - (col.Keys.Pressed(Key.Up) ? 1 : 0);
                a = col.Keys.Pressed(Key.Enter) || col.Keys.Pressed(Key.KpEnter) || col.Keys.Pressed(Key.Space);
                b = col.Keys.Pressed(Key.Escape) || col.Keys.Pressed(Key.Backspace);
            }
            if (scripted != null)
            {
                (dx, dy) = scripted switch { "left" => (-1, 0), "right" => (1, 0), "up" => (0, -1), "down" => (0, 1), _ => (0, 0) };
                (a, b) = (scripted == "A", scripted == "B");
            }
            SurveyQuestionDef q = _questions[col.Question];
            if (dx != 0) col.Cursor[col.Question] = Math.Clamp(col.Cursor[col.Question] + dx, 0, q.Options.Length - 1);
            if (dy < 0 && col.Question > 0) col.Question--;
            if (b) { col.Done = col.Skipped = true; continue; }
            if (a || dy > 0)
            {
                col.Answers[q.Id] = q.Options[col.Cursor[col.Question]];
                if (++col.Question >= _questions.Length) { col.Question = _questions.Length - 1; col.Done = true; }
            }
        }
        if (_cols.All(c => c.Done))
        {
            var result = _cols.Where(c => !c.Skipped && c.Answers.Count > 0).ToDictionary(c => c.Slot, c => c.Answers);
            Action<Dictionary<int, Dictionary<string, string>>>? done = _done;
            Close();
            done?.Invoke(result);
            return;
        }
        _canvas.QueueRedraw();
    }

    private void Paint(UiCanvas c)
    {
        c.DrawRect(new Rect2(-3000, -3000, Ui.W + 6000, Ui.H + 6000), Ui.ScrimHud);
        int n = Math.Max(1, _cols.Count);
        float colW = Math.Min(380, (1200 - 20 * (n - 1)) / n), total = n * colW + (n - 1) * 20, x0 = (Ui.W - total) / 2;
        float h = 150 + _questions.Length * 116;
        float top = Math.Max(60, (Ui.H - h) / 2);
        Ui.Text(c, new Vector2(0, top - 54), _title, 30, Ui.Txt, Ui.Bold, Ui.W, HorizontalAlignment.Center);
        for (int i = 0; i < _cols.Count; i++)
        {
            Column col = _cols[i];
            var r = new Rect2(x0 + i * (colW + 20), top, colW, h);
            Color pc = Ui.PlayerColor(col.Slot);
            Ui.Box(c, r, Ui.ModalBg, pc, 3, 8);
            Ui.Draw(c, Ui.Shape(col.Slot), r.Position + new Vector2(18, 18), 28, pc);
            Ui.Text(c, r.Position + new Vector2(56, 16), $"P{col.Slot + 1}", 28, Ui.Txt, Ui.Bold);
            if (col.Done) Ui.Text(c, r.Position + new Vector2(110, 22), col.Skipped ? "skipped" : "thanks!", 22, Ui.Txt2, null, colW - 130);
            float y = r.Position.Y + 70;
            for (int qi = 0; qi < _questions.Length; qi++)
            {
                SurveyQuestionDef q = _questions[qi];
                bool cur = !col.Done && qi == col.Question;
                Ui.Text(c, new Vector2(r.Position.X + 18, y), q.Text, 22, cur ? Ui.Txt : Ui.Txt2, cur ? Ui.Bold : null, colW - 36);
                float ox = r.Position.X + 18, ow = (colW - 36 - 6 * (q.Options.Length - 1)) / q.Options.Length;
                for (int o = 0; o < q.Options.Length; o++)
                {
                    var orect = new Rect2(ox + o * (ow + 6), y + 34, ow, 52);
                    bool picked = col.Answers.TryGetValue(q.Id, out string? a) && a == q.Options[o] && !cur;
                    bool at = cur && col.Cursor[qi] == o;
                    Ui.Box(c, orect, at || picked ? Ui.Txt : Ui.Card, at ? Ui.Txt : Ui.CardLine, at ? 3 : 1, 6);
                    Ui.Para(c, orect.Position + new Vector2(2, 4), q.Options[o], 18, at || picked ? Ui.ModalBg : Ui.Txt, ow - 4, 46, null, 2, HorizontalAlignment.Center);
                }
                y += 116;
            }
            bool kb = col.Device.Kind == DeviceKind.KeyboardMouse;
            if (!col.Done) Ui.Hints(c, new Vector2(r.Position.X + 18, r.End.Y - 46), 30, [("◀▶", "Pick"), ("A", "OK"), ("B", "Skip")], kb, 20, r.End.X - 18);
        }
    }
}
