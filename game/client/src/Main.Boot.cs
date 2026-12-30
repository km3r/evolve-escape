using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using GS = Evolve.Ui.GameSettings;

namespace Evolve.Client;

/// <summary>
/// The launch as steps (<see cref="Boot"/> in Main.cs): with a screen, one step a frame under the loading screen, so the
/// window shows a picture and a moving bar from its first frame on; headless, all at once inside <see cref="_Ready"/>.
/// </summary>
public partial class Main
{
    private IEnumerator<string>? _boot;
    private Ui.LoadingScreen? _loading;
    private readonly string? _launchShots = Arg(OS.GetCmdlineUserArgs(), "--launch-shots"); // <dir>: a PNG of every launch stage (agents)
    private readonly HashSet<string> _launchShot = [];

    public override void _Ready()
    {
        string[] args = OS.GetCmdlineUserArgs();
        LaunchMark("engine start");
        GetWindow().Title = "Evolve Escape"; // project.godot keeps the short name: it is also the save folder
        if (DisplayServer.GetName() == "headless" || Array.IndexOf(args, "--selftest") >= 0)
        {
            foreach (string _ in Boot(args)) { }
            return;
        }
        // The window's size and the comfort settings come first: the picture never jumps from a small window to a big one.
        _applyVideo = Arg(args, "--screenshot") == null && Array.IndexOf(args, "--bench") < 0;
        ApplyEarlySettings(Arg(args, "--profile") ?? Path.Combine(ContentPaths.UserDir("profile"), "profile.json"));
        _loading = new Ui.LoadingScreen(this, Ui.LoadingDef.Load(MenuFile("loading.json"))) { Visible = true };
        _loading.At(0.02f, "Reading content");
        _boot = Boot(args).GetEnumerator();
        LaunchMark("loading screen");
    }

    /// <summary>One launch step a frame; true while the launch still holds everything else.</summary>
    private bool StepBoot(double delta)
    {
        if (_boot == null) return false;
        bool more = false;
        try { more = _boot.MoveNext(); }
        catch { _stopped = true; throw; } // a half-built game must not run on
        finally { if (!more) _boot = null; }
        _loading?.Update(delta);
        LaunchShot(_boot?.Current ?? "");
        if (_loading != null && (_stopped || _boot == null && _warmUp == null)) _loading.Visible = false; // content errors are on screen, or nothing is left to wait for
        if (_boot == null && !_stopped) RememberWindowMode();
        return true;
    }

    /// <summary>Window and comfort settings straight from the profile file, before the content it is checked against has loaded.</summary>
    private void ApplyEarlySettings(string profile)
    {
        GS.Use(Evolve.Ui.SettingsBook.Load(ContentPaths.ContentRoot()));
        var saved = new Dictionary<string, string>();
        try
        {
            if (File.Exists(profile))
            {
                using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(profile));
                if (doc.RootElement.TryGetProperty("settings", out JsonElement s) && s.ValueKind == JsonValueKind.Object)
                    foreach (JsonProperty p in s.EnumerateObject())
                        if (p.Value.ValueKind == JsonValueKind.String) saved[p.Name] = p.Value.GetString()!;
            }
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { } // LoadProfile restores the backup and says so
        _settings = new GS(saved);
        A11y.ReducedMotion = _settings.On(GS.ReducedMotion);
        A11y.FlashReduction = _settings.On(GS.FlashReduction);
        if (_applyVideo) ApplyVideo();
        else if (DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen) // scripted runs keep the project's window, whatever the player chose
        {
            DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
            DisplayServer.WindowSetSize(new Vector2I(ProjectSettings.GetSetting("display/window/size/viewport_width").AsInt32(), ProjectSettings.GetSetting("display/window/size/viewport_height").AsInt32()));
        }
    }

    /// <summary>
    /// Leaves the engine a note (project.godot, <c>project_settings_override</c>, exported games only) so the next launch
    /// opens its first window, the splash, in the player's own mode (without a note: fullscreen, the setting's default). Never from scripted runs or a scratch profile.
    /// </summary>
    private void RememberWindowMode()
    {
        if (!_applyVideo || !_saveSettings || !OS.HasFeature("template") || Arg(OS.GetCmdlineUserArgs(), "--profile") != null) return;
        string path = ProjectSettings.GlobalizePath("user://window.cfg");
        string text = $"[display]\n\nwindow/size/mode.template={(_settings.On(GS.Fullscreen) ? (int)DisplayServer.WindowMode.Fullscreen : (int)DisplayServer.WindowMode.Windowed)}\n";
        try
        {
            if (!File.Exists(path) || File.ReadAllText(path) != text) File.WriteAllText(path, text);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.PrintErr($"window.cfg: {e.Message}"); }
    }

    /// <summary>Waits for the models that <see cref="PreloadModels"/> asked for, a frame at a time: the biggest part of a launch.</summary>
    private IEnumerable<string> WaitForModels(float from, float to)
    {
        while (_preloading.Count > 0)
        {
            int left = _preloading.Count(p => ResourceLoader.LoadThreadedGetStatus(p) == ResourceLoader.ThreadLoadStatus.InProgress);
            if (left == 0) yield break;
            _loading?.At(from + (to - from) * (1f - left / (float)_preloading.Count), "Loading models");
            yield return "models";
        }
    }

    /// <summary>
    /// Styles and uploads every enemy and weapon model the view starts with, a slice a frame. A slice lasts at least as long
    /// as the frame before it took to draw: on a busy GPU the moving bar never costs more time than the work itself.
    /// </summary>
    private IEnumerable<string> StyleModels(Presentation presentation, float from, float to)
    {
        if (_loading == null) yield break; // headless: the view builds them itself, all at once
        string[] ids = [.. _content.EnemyList.Select(e => e.Id), .. _content.WeaponList.Select(w => w.Id)];
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        double slice = 30;
        for (int i = 0; i < ids.Length; i++)
        {
            presentation.MeshFor(ids[i]);
            if (System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds < slice) continue;
            _loading.At(from + (to - from) * (i + 1f) / ids.Length, "Loading models");
            long drawn = System.Diagnostics.Stopwatch.GetTimestamp();
            yield return "models built";
            start = System.Diagnostics.Stopwatch.GetTimestamp();
            slice = Math.Max(30, System.Diagnostics.Stopwatch.GetElapsedTime(drawn, start).TotalMilliseconds);
        }
    }

    /// <summary><c>--launch-shots</c>: the frame before this one, once per stage (what the player saw going into it).</summary>
    private void LaunchShot(string stage)
    {
        if (_launchShots == null || stage.Length == 0 || !_launchShot.Add(stage)) return;
        Directory.CreateDirectory(_launchShots);
        GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_launchShots, $"{_launchShot.Count:00}-{stage.Replace(' ', '-').Replace(",", "")}.png"));
    }
}
