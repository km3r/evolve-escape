using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Input;
using Evolve.Ui;
using Evolve.Ui.Router;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>Self-test: every page of the main menu by mouse alone, clicking what the last frame drew.</summary>
public sealed partial class MainMenu
{
    private (Vector2 At, bool Left)? _fakeMouse;

    /// <summary>
    /// Clicks through the menu; yields after each step so the caller can let a frame draw (the click targets are filled
    /// while painting). Problems go to <paramref name="bad"/>. Nothing here saves or leaves the menu.
    /// </summary>
    internal IEnumerable<bool> MouseWalk(List<string> bad)
    {
        DeviceId[] devices = [DeviceId.KeyboardMouse];
        MenuAction got = MenuAction.None;
        void Frame(Vector2 at, bool left, double dt = 1.0 / 60.0)
        {
            _fakeMouse = (at, left);
            MenuAction a = Update(dt, devices, false);
            if (a != MenuAction.None) got = a;
        }
        bool Click(int item, int dir, float holdSeconds = 0f)
        {
            int n = _hits.FindLastIndex(h => h.Item == item && h.Dir == dir);
            if (n < 0) { bad.Add($"{_page}: nothing to click for item {item} dir {dir}"); return false; }
            Vector2 at = _hits[n].Rect.GetCenter();
            int top = _hits.FindLastIndex(h => h.Rect.HasPoint(at));
            if (top != n) bad.Add($"{_page}: item {item} dir {dir} is covered by item {_hits[top].Item}");
            got = MenuAction.None;
            Frame(at + new Vector2(20, 0), false); // move first, so hover has the focus
            Frame(at, false);
            Frame(at, true);
            for (float t = 0; t < holdSeconds; t += 1f / 60f) Frame(at, true);
            Frame(at, false);
            _canvas.QueueRedraw();
            return true;
        }
        void Want(bool ok, string what) { if (!ok) bad.Add(what); }

        Open();
        _canvas.QueueRedraw();
        yield return true;
        // Help: every topic drawn, one page on and back.
        Click(Array.IndexOf(Shown, ScreenIds.Help), 0); yield return true;
        Want(_page == ScreenIds.Help, "HELP doesn't open");
        for (int i = 0; i < Topics.Count; i++)
        {
            if (!_hits.Any(h => h.Item == i && h.Dir == 0)) continue; // on another page of the list
            Click(i, 0); yield return true;
            Want(_topic == i, $"help topic {i} isn't picked");
        }
        int paged = Enumerable.Range(0, Topics.Count).FirstOrDefault(i => ShownTopic(i).Pages.Count > 1, -1);
        if (paged >= 0)
        {
            Click(paged, 0); yield return true;
            Click(-1, +1); yield return true;
            Want(_topicPage == 1, "help's next arrow does nothing");
            Click(-1, -1); yield return true;
            Want(_topicPage == 0, "help's previous arrow does nothing");
        }
        Click(-2, 0); yield return true;
        Want(_page == ScreenIds.Menu, "help's Back does nothing");

        // Settings: both tabs, and each row's arrows change its value and change it back.
        Click(Array.IndexOf(Shown, ScreenIds.Settings), 0); yield return true;
        Want(_page == ScreenIds.Settings, "SETTINGS doesn't open");
        for (int tab = GameSettings.Pages.Length - 1; tab >= 0; tab--)
        {
            if (!_hits.Any(h => h.Item == SettingsTabHit + tab)) continue; // a page with nothing on it has no tab
            Click(SettingsTabHit + tab, 0); yield return true;
            Want(_setPage == tab, $"settings tab {tab} doesn't open");
            var rows = GameSettings.OnPage(GameSettings.Pages[tab]);
            for (int r = 0; r < rows.Count; r++)
            {
                if (!Enabled(r)) continue;
                string was = _settings.Label(rows[r].Key);
                Click(r, +1); yield return true;
                if (_settings.Label(rows[r].Key) == was) { Click(r, -1); yield return true; } // it stood on its last value
                Want(_settings.Label(rows[r].Key) != was, $"{rows[r].Key}: its arrows do nothing");
            }
        }
        Click(ResetRow, 0, 2f); yield return true;
        Want(GameSettings.All.All(d => _settings.Label(d.Key) == new GameSettings().Label(d.Key)), "holding Reset doesn't reset");
        Click(-2, 0); yield return true;
        Want(_page == ScreenIds.Menu, "settings' Back does nothing");

        // The Lab: each tab, each card drawn, a held purchase.
        if (Lab != null)
        {
            Click(Array.IndexOf(Shown, ScreenIds.Lab), 0); yield return true;
            Want(_page == ScreenIds.Lab, "LAB doesn't open");
            for (int t = LabTabs - 1; t >= 0; t--)
            {
                Click(LabTabHit + t, 0); yield return true;
                Want(_labTab == t, $"lab tab {t} doesn't open");
                foreach (int card in _hits.Where(h => h.Item is >= 0 and < LabTabHit).Select(h => h.Item).ToArray())
                {
                    Click(card, 0); yield return true;
                    Want(_labCard == card, $"lab tab {t} card {card} isn't picked");
                }
            }
            int had = LabProfile.ResearchData;
            bool bought = false;
            for (int t = 0; t < LabTabs && !bought; t++)
            {
                Click(LabTabHit + t, 0); yield return true;
                foreach (int card in _hits.Where(h => h.Item is >= 0 and < LabTabHit).Select(h => h.Item).ToArray())
                {
                    Click(card, 0); yield return true;
                    if (!_hits.Any(h => h.Item == LabUnlockHit)) continue;
                    Click(LabUnlockHit, 0, 2f); yield return true;
                    if (LabProfile.ResearchData < had) { bought = true; break; }
                }
            }
            Want(bought, "holding UNLOCK buys nothing");
            Click(-2, 0); yield return true;
            Want(_page == ScreenIds.Menu, "the Lab's Back does nothing");
        }

        // The codex: each category, each entry drawn, a page on and back.
        if (Codex != null)
        {
            Click(Array.IndexOf(Shown, ScreenIds.Codex), 0); yield return true;
            Want(_page == ScreenIds.Codex, "CODEX doesn't open");
            for (int t = CodexCats.Count - 1; t >= 0; t--)
            {
                Click(CodexCatHit + t, 0); yield return true;
                Want(_codexCat == t, $"codex category {t} doesn't open");
                foreach (int card in _hits.Where(h => h.Item is >= 0 and < CodexCatHit).Select(h => h.Item).ToArray())
                {
                    Click(card, 0); yield return true;
                    Want(_codexCard == card, $"codex category {t} entry {card} isn't picked");
                }
                if (CodexPages < 2) continue;
                int from = _codexCard / CodexPerPage;
                Click(-1, +1); yield return true;
                Want(_codexCard / CodexPerPage == from + 1, "the codex's next arrow does nothing");
                Click(-1, -1); yield return true;
                Want(_codexCard / CodexPerPage == from, "the codex's previous arrow does nothing");
            }
            Click(-2, 0); yield return true;
            Want(_page == ScreenIds.Menu, "the codex's Back does nothing");
        }

        Click(Array.IndexOf(Shown, CoreUi.Quit), 0, 2f); yield return true;
        Want(got == MenuAction.Quit, "holding QUIT doesn't quit");
        Click(Array.IndexOf(Shown, CoreUi.Play), 0); yield return true;
        Want(got == MenuAction.Play, "PLAY doesn't start");
        _fakeMouse = null;
        Close();
    }
}
