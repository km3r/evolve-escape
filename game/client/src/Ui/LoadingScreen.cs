using System;
using System.IO;
using System.Text.Json;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;

namespace Evolve.Client.Ui;

/// <summary>The loading screen's data (<c>presentation/loading.json</c>): the picture and the tips.</summary>
public sealed record LoadingDef
{
    public string Picture { get; init; } = "";
    public double TipSeconds { get; init; } = 7;
    public string[] Tips { get; init; } = [];

    /// <summary>Never throws: a missing or broken file leaves a plain screen with a bar (the self-test reports it).</summary>
    public static LoadingDef Load(string path)
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<LoadingDef>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }) ?? new() : new();
        }
        catch (JsonException e) { GD.PrintErr($"loading.json: {e.Message}"); return new(); }
    }
}

/// <summary>
/// What covers a wait: a picture, the wordmark, a bar that shows real progress and a tip. Any load can use it: set
/// <see cref="Visible"/>, call <see cref="At"/> as the work gets done, and let a frame draw between the steps.
///
/// At launch it carries one picture through every stage: the engine's boot splash (project.godot) is the same file, this
/// screen lays the menu's shade and wordmark over it, and <see cref="Behind"/> keeps it standing behind the title until the
/// live scene, whose first frame the picture is, takes over.
/// </summary>
public sealed class LoadingScreen
{
    private readonly LoadingDef _def;
    private readonly CanvasLayer _cover, _behind;
    private readonly UiCanvas _canvas;
    private readonly TextureRect? _coverPicture, _behindPicture;
    private readonly Random _rng = new();
    private double _tipAt, _in;
    private int _tip;
    private float _target, _bar;
    private string _step = "";

    public LoadingScreen(Node parent, LoadingDef def)
    {
        _def = def;
        _tip = def.Tips.Length > 0 ? _rng.Next(def.Tips.Length) : -1;
        Texture2D? picture = def.Picture.Length > 0 && ResourceLoader.Exists(def.Picture) ? GD.Load<Texture2D>(def.Picture) : null;
        _behind = new CanvasLayer { Layer = 2, Visible = false }; // over the live scene (1), under every menu
        _cover = new CanvasLayer { Layer = 120, Visible = false };
        parent.AddChild(_behind);
        parent.AddChild(_cover);
        var back = new ColorRect { Color = Ui.Surface0 };
        back.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _cover.AddChild(back);
        if (picture != null)
        {
            _cover.AddChild(_coverPicture = Fill(picture));
            _behind.AddChild(_behindPicture = Fill(picture));
        }
        _canvas = new UiCanvas(Paint);
        _cover.AddChild(_canvas);
    }

    /// <summary>The picture over the whole window, cropped rather than squeezed (as the boot splash is).</summary>
    private static TextureRect Fill(Texture2D t)
    {
        var r = new TextureRect { Texture = t, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = Control.MouseFilterEnum.Ignore };
        r.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        return r;
    }

    /// <summary>Faded in all the way.</summary>
    public bool Settled => _in >= 0.35;

    public bool HasPicture => _coverPicture != null;

    public bool Visible
    {
        get => _cover.Visible;
        set
        {
            if (value && !_cover.Visible) { _bar = 0f; _in = 0; }
            _cover.Visible = value;
        }
    }

    /// <summary>0–1: how much of the picture stands behind the menu (0 hides it and what it costs).</summary>
    public float Behind
    {
        set
        {
            if (_behindPicture == null) return;
            _behind.Visible = value > 0f;
            _behindPicture.Modulate = _behindPicture.Modulate with { A = value };
        }
    }

    /// <summary>How far the work is (0–1) and what is being done. The bar glides there and never goes back.</summary>
    public void At(float done, string step)
    {
        _target = Math.Clamp(done, 0f, 1f);
        _step = step;
    }

    public void Update(double delta)
    {
        if (!Visible) return;
        _in += Math.Min(delta, 0.1);
        _bar = Math.Max(_bar, Mathf.Lerp(_bar, _target, 1f - MathF.Exp(-(float)Math.Min(delta, 0.25) * 9f)));
        if (_def.Tips.Length > 1 && (_tipAt += delta) >= _def.TipSeconds)
        {
            _tipAt = 0;
            _tip = (_tip + 1 + _rng.Next(_def.Tips.Length - 1)) % _def.Tips.Length; // never the same one twice
        }
        _canvas.QueueRedraw();
    }

    public void Free()
    {
        _cover.QueueFree();
        _behind.QueueFree();
    }

    private void Paint(UiCanvas c)
    {
        // The splash has none of this: it fades in over the first moments, so the picture doesn't jump.
        c.Modulate = c.Modulate with { A = (float)Math.Clamp(_in / 0.35, 0.0, 1.0) };
        MainMenu.PaintScrim(c, reading: false);
        MainMenu.PaintWordmark(c);
        const float x = 80, w = 480;
        if (_tip >= 0)
        {
            Ui.Text(c, new Vector2(x, 470), "TIP", TMin, Ui.Txt2, Ui.Bold);
            Ui.Draw(c, new Vector2(x, 470 + Line(TMin) + S1), Ui.Layout(_def.Tips[_tip], TBody, w, 4 * Line(TBody), null, 4), Ui.Txt, w);
        }
        const float y = 680;
        c.DrawRect(new Rect2(x, y, w, 6), Ui.LineIdle);
        c.DrawRect(new Rect2(x, y, w * _bar, 6), Ui.Txt);
        Ui.Text(c, new Vector2(x, y + 6 + S2), _step, TMin, Ui.Txt2, null, w);
    }

    /// <summary>Self-test: the bar never goes back, tips change, and hiding hides everything. Frees itself.</summary>
    public string? Exercise()
    {
        Visible = true;
        Behind = 1f;
        float last = 0f;
        var seen = new System.Collections.Generic.HashSet<int>();
        string? wrong = null;
        foreach (float at in new[] { 0.2f, 0.6f, 0.4f, 1f })
        {
            At(at, "test");
            for (int i = 0; i < 60 * 8; i++) { Update(1.0 / 60.0); seen.Add(_tip); if (_bar < last) wrong = "the bar went back"; last = _bar; }
        }
        if (last < 0.99f) wrong = "the bar never filled";
        if (_def.Tips.Length > 1 && seen.Count < 2) wrong = "the tip never changed";
        Visible = false;
        Behind = 0f;
        if (_cover.Visible || _behind.Visible) wrong = "still up after hiding";
        Free();
        return wrong;
    }

    /// <summary>Whether every tip fits its box at the biggest text (self-test).</summary>
    public static string? Problem(LoadingDef d)
    {
        if (d.Tips.Length == 0) return "no tips";
        if (!ResourceLoader.Exists(d.Picture)) return $"no picture '{d.Picture}'";
        string splash = ProjectSettings.GetSetting("application/boot_splash/image", "").AsString();
        if (splash != d.Picture) return $"the boot splash is '{splash}', not the loading picture";
        foreach (string tip in d.Tips)
            if (!Ui.Layout(tip, TBody, 480, 4 * Line(TBody), null, 4).Fits) return $"too long: \"{tip}\"";
        return null;
    }
}
