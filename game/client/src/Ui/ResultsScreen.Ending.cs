using System;
using System.Collections.Generic;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;
using static Evolve.Ui.UiTokens;

namespace Evolve.Client.Ui;

/// <summary>
/// The ending (retriever.md): one screen before the results when the run ended with a biome that has one (<c>biome.ending</c>),
/// by how it ended. Out: a car park at sunrise with everyone in it. Not out: the same doors from the inside. Any player's Ⓐ or Ⓑ goes on.
/// </summary>
public sealed partial class ResultsScreen
{
    private EndingDef? _ending;
    private bool _escaped;

    private void OpenEnding(World w)
    {
        _ending = null;
        if (Abandoned || w.Run is not RunView run || w.RunOutcome is not (RunOutcome.Cleared or RunOutcome.Survived)) return;
        if (w.SlotAt(run.WaveCount - 1).BiomeId is not string biome) return;
        _escaped = w.RunOutcome == RunOutcome.Cleared;
        _ending = w.Content.Biome(biome).Ending.GetValueOrDefault(w.RunOutcome.ToString().ToLowerInvariant());
    }

    private void UpdateEnding(World w, double delta, Func<int, MenuButtons> buttons)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!w.IsActive(p)) continue;
            MenuEdges e = _e[p];
            if (_time - _openedAt >= Guard && _script[p].Count > 0) e.Inject(_script[p].Dequeue().ToLowerInvariant() is "a" ? Btn.A : Btn.Start);
            e.Update(buttons(p), (float)delta);
            if (_time - _openedAt < Guard || !IsConnected(p) || !e.Pressed(Btn.A) && !e.Pressed(Btn.B)) continue;
            _ending = null;
            _openedAt = _time; // the press that closes it doesn't choose anything on the results
            foreach (MenuEdges x in _e) x.Reset();
            return;
        }
    }

    private void PaintEnding(UiCanvas c, World w, EndingDef end)
    {
        const float far = 3000f, ground = 470f;
        float t = (float)(_time - _openedAt), W = Ui.W, H = Ui.H;
        void Rect(float x, float y, float rw, float rh, string token) => c.DrawRect(new Rect2(x, y, rw, rh), Theme.C(token));
        if (_escaped)
        {
            // Sunrise in flat bands, a low sun, the far fence, the car park's bays.
            string[] sky = [EndingSky0, EndingSky1, EndingSky2, EndingSky3, EndingSky4];
            Rect(-far, -far, 2 * far, far, sky[0]);
            for (int i = 0; i < sky.Length; i++) Rect(-far, i * ground / sky.Length, 2 * far, ground / sky.Length + 1, sky[i]);
            float rise = Math.Clamp(t / 6f, 0f, 1f);
            c.DrawCircle(new Vector2(W * 0.66f, ground + 26 - 44 * rise), 62, Theme.C(EndingSun));
            Rect(-far, ground - 26, 2 * far, 26, EndingHedge);
            for (float x = -40; x < W + 40; x += 64) Rect(x, ground - 48, 6, 48, EndingAsphalt);
            Rect(-far, ground - 44, 2 * far, 4, EndingAsphalt);
            Rect(-far, ground, 2 * far, far, EndingAsphalt);
            for (int i = 0; i < 9; i++) c.DrawLine(new Vector2(560 + i * 96, ground + 6), new Vector2(520 + i * 118, ground + 96), Theme.C(EndingBay), 4);
            Car(c, new Vector2(632, ground + 14), EndingCar0);
            Car(c, new Vector2(836, ground + 14), EndingCar1);
            Car(c, new Vector2(1148, ground + 14), EndingCar2);
        }
        else
        {
            // Inside again: the doors nearly shut, one strip of morning between them.
            Rect(-far, -far, 2 * far, 2 * far, EndingDark);
            Rect(-far, ground, 2 * far, far, EndingFloor);
            float gap = 46f * (1f - Math.Clamp(t / 5f, 0f, 0.8f));
            Rect(W * 0.62f - 190, 70, 380, ground - 70, EndingAsphalt);
            Rect(W * 0.62f - gap / 2, 70, gap, ground - 70, EndingSky4);
            c.DrawColoredPolygon([new Vector2(W * 0.62f - gap / 2, ground), new Vector2(W * 0.62f + gap / 2, ground), new Vector2(W * 0.62f + gap * 2, H), new Vector2(W * 0.62f - gap * 2, H)], Theme.C(EndingSky4) with { A = 0.25f });
            foreach (float s in new[] { -1f, 1f }) for (int i = 0; i < 4; i++) Rect(W * 0.62f + s * 110 - 60, 110 + i * 88, 120, 6, EndingFloor);
        }
        // The building's wall with its sign, on the left either way.
        Rect(-far, -far, far + 470, far + ground + 24, _escaped ? EndingWall : EndingWallDark);
        Rect(462, -far, 8, far + ground + 24, _escaped ? EndingTrim : EndingAsphalt);
        if (end.Sign.Length > 0)
        {
            var sign = new Rect2(X0, 300, 370, 0);
            var lines = Ui.Wrap(end.Sign, TBody, sign.Size.X - 2 * S4, 4);
            sign.Size = new Vector2(370, lines.Count * Line(TBody) + 2 * S4);
            Ui.Box(c, sign, Theme.C(EndingSign), Theme.C(EndingSky0), 4, 4);
            for (int i = 0; i < lines.Count; i++) Ui.Text(c, new Vector2(sign.Position.X + S4, sign.Position.Y + S4 + i * Line(TBody)), lines[i], TBody, Theme.C(EndingDark), null, sign.Size.X - 2 * S4);
        }

        // Everyone who got this far: they walk out of the door and stop to look.
        int[] team = [.. Enumerable.Range(0, SimConstants.MaxPlayers).Where(w.IsActive)];
        for (int i = 0; i < team.Length; i++)
        {
            if (w.Character(team[i]) is not CharacterDef who) continue;
            float walk = 1f - MathF.Pow(1f - Math.Clamp((t - 0.3f * i) / 2.6f, 0f, 1f), 2f), goal = 640 + i * 130, x = _escaped ? Mathf.Lerp(330, goal, walk) : goal;
            float bob = walk is > 0f and < 1f && _escaped && !A11y.ReducedMotion ? 4f * MathF.Abs(MathF.Sin(t * 9f + i)) : 0f;
            SelectScreen.Figure(c, w.Content, who, new Rect2(x, ground + 20 - bob, 120, 120), false);
        }

        var all = new Rect2(-far, H - 150, 2 * far, far);
        c.DrawRect(all, Theme.C(EndingDark) with { A = 0.86f });
        Ui.Block title = Ui.Layout(end.Title, TDisplay, X1 - X0, Line(TDisplay), Ui.Bold, 1);
        Ui.Draw(c, new Vector2(X0, H - 142), title, Ui.Txt, X1 - X0);
        TextBlock(c, new Rect2(X0, H - 142 + Line(TDisplay), X1 - X0 - 220, H - 8 - (H - 142 + Line(TDisplay))), end.Text, TBody, Ui.Txt);
        if (t >= Guard) HintBar(c, new Rect2(X1 - 200, H - 16 - HintH, 200, HintH), [("A", "Results")], Ui.IsKeyboard(DeviceOf(team.Length > 0 ? team[0] : 0)));
    }

    private static void Car(CanvasItem c, Vector2 at, string token)
    {
        var body = Theme.C(token);
        c.DrawRect(new Rect2(at + new Vector2(0, 18), new Vector2(112, 26)), body);
        c.DrawColoredPolygon([at + new Vector2(20, 18), at + new Vector2(34, 0), at + new Vector2(80, 0), at + new Vector2(94, 18)], body.Darkened(0.12f));
        c.DrawColoredPolygon([at + new Vector2(27, 17), at + new Vector2(37, 4), at + new Vector2(77, 4), at + new Vector2(87, 17)], Theme.C(EndingGlass));
        foreach (float x in new[] { 24f, 88f }) c.DrawCircle(at + new Vector2(x, 46), 11, Theme.C(EndingDark));
    }
}
