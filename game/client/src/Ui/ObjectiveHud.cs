using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Encounters;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client.Ui;

/// <summary>
/// The M3 objective HUD (ui-ux.md §11, §13, §14; Approved 2026-11-07): the objective block (location, type + progress,
/// the always-on LIMIT track with the quick-clear bonus or the fail chip), the boss block (HP with phase ticks, damage
/// state, the Lockdown AI's sync row and zone map, the limit track), wave-end banners, edge pointers to off-screen
/// objectives, Hunt chevrons and the solo second wind. Every number comes from the sim's views; the UI does no math.
/// </summary>
public sealed class ObjectiveHud
{
    public const double BannerSeconds = 1.5, OutcomeSeconds = 2.0, ChipSeconds = 2.0;
    private static readonly Color Limit = new("#FF4D6D"); // ui.limit (art owns the final value): never a player colour, gold or white
    private static readonly Color Hostile = new("#FF5A3C");
    private static readonly Color Place = new("#7FE3FF");
    private static readonly Color Shadow = new(0, 0, 0, 0.8f);

    private readonly WorldView _view;
    private double _time;
    private int _lastEnded = -1;
    private double _bannerAt = -99, _runEndAt = -99, _overtimeAt = -99, _phaseAt = -99, _lastLifeAt = -99, _reqAt = -99;
    private string _bannerTitle = "", _bannerSub = "", _outcome = "";
    private bool _wasOvertime, _wasDown;
    private int _lastPhase = -1, _lastNeeded = -1;
    private string _bossName = "";
    private double _bannerLen = BannerSeconds;

    /// <summary>Whether this profile has played a wave type before (the intro's first-time "how to"), and marking it seen.</summary>
    public Func<string, bool> SeenBefore { get; set; } = _ => true;
    public Action<string> MarkSeen { get; set; } = _ => { };

    /// <summary>Setting <i>Boss HP %</i> (ui-ux §13.1, §18): the boss's HP as a percentage at the right of the name row.</summary>
    public bool BossHpPercent { get; set; }

    public const double IntroSeconds = 3.0, HowToSeconds = 4.0;
    private int _introSlot = -2;
    private string _introWave = "";
    private double _introAt = -99;
    private string[] _intro = [];
    private bool _introHowTo;

    /// <summary>The last boss seen this run (results name it).</summary>
    public string BossName => _bossName;

    /// <summary>A new run (or back to select): forget the last run's banners and run end.</summary>
    public void Reset()
    {
        _lastEnded = -1;
        _runEndAt = -99;
        _bannerAt = -99;
        _bossName = "";
        _lastPhase = _lastNeeded = -1;
        _introSlot = -2;
        _introWave = "";
    }
    private string _reqChip = "";

    public ObjectiveHud(WorldView view) => _view = view;

    /// <summary>True while a wave-end banner shows (the break panels wait for it).</summary>
    public bool BannerUp => _time - _bannerAt < _bannerLen;

    /// <summary>True once the run is over and its banners have played (the results screen opens).</summary>
    public bool RunEndShown(World w) => w.RunOutcome != RunOutcome.Running && _runEndAt > -99 && _time - _runEndAt >= OutcomeLength(w);

    private static double OutcomeLength(World w) => w.RunOutcome == RunOutcome.Lost ? OutcomeSeconds : BannerSeconds + OutcomeSeconds;

    public void Update(World w, double delta)
    {
        _time += delta;
        BossBarView? boss = w.BossBar; // read once (it scans the enemies)
        if (boss is BossBarView bar) _bossName = bar.Name;
        // Wave end: one banner per ended slot (the sim's outcome record), then the break or the run end.
        if (w.LastEndedSlot != _lastEnded && w.LastEndedSlot >= 0)
        {
            _lastEnded = w.LastEndedSlot;
            bool ended = w.InBreak || w.RunOutcome != RunOutcome.Running;
            if (ended) Banner(w, _lastEnded);
        }
        if (w.RunOutcome != RunOutcome.Running && _runEndAt < -98) _runEndAt = _time;
        // Soft limit passed: the OVERTIME chip (2 s); boss phase changes: "PHASE n" (1.5 s).
        bool over = w.WaveLimits is WaveLimitView l && l.Soft >= 0 && l.Elapsed >= l.Soft && w.Wave?.Status == ObjectiveStatus.Running;
        if (over && !_wasOvertime) _overtimeAt = _time;
        _wasOvertime = over;
        int phase = boss?.Phase ?? -1;
        if (phase > 0 && phase != _lastPhase) _phaseAt = _time;
        _lastPhase = phase;
        // Requirement changes are announced (§11.2, §13.1): the sync need changed because A changed.
        int needed = w.Wave?.Sync?.Needed ?? -1;
        if (needed >= 0 && _lastNeeded >= 0 && needed != _lastNeeded && phase == _lastPhase)
        {
            _reqChip = $"sync needs {_lastNeeded} → {needed}";
            _reqAt = _time;
        }
        _lastNeeded = needed;
        // A new wave starts: the intro (§11.1): type + goal big, the first time a type appears its "how to" too.
        if (!w.InBreak && w.Wave is WaveView wv0 && wv0.Status == ObjectiveStatus.Running && wv0.ElapsedTicks < SimConstants.TickRate
            && ((w.Run?.WaveIndex ?? -1) != _introSlot || wv0.Id != _introWave))
        {
            _introSlot = w.Run?.WaveIndex ?? -1;
            _introWave = wv0.Id;
            _introAt = _time;
            _intro = IntroLines(w, wv0, out _introHowTo);
        }
        if (w.Setup.PlayerCount == 1) _view.Saturation = w.SecondWindTicksLeft(0) >= 0 ? 0.4f : 1f; // §14: the world desaturates while down
        // Solo second wind spent: "LAST LIFE" under the panel for 3 s.
        bool down = w.Setup.PlayerCount == 1 && w.SecondWindTicksLeft(0) >= 0;
        if (_wasDown && !down && !w.IsOut(0)) _lastLifeAt = _time;
        _wasDown = down;
    }

    /// <summary>The intro's lines: [title, goal, vote line, how-to] (empty strings are skipped).</summary>
    private string[] IntroLines(World w, WaveView wave, out bool howTo)
    {
        WaveTypeDef type = TypeOf(w, wave);
        howTo = type.HowTo != null && !SeenBefore(type.Id);
        MarkSeen(type.Id);
        if (w.BossBar is BossBarView bar)
        {
            EnemyDef def = w.Content.EnemyList[w.Enemies.ToArray().First(e => e.Id == bar.EnemyId).Def];
            return [bar.Name.ToUpperInvariant(), def.Epithet ?? "", DifficultyWord(w), howTo ? type.HowTo! : ""];
        }
        string label = w.Run is RunView rv && rv.BiomeId != null ? SlotLabel(w, rv.WaveIndex) + " · " : "";
        string vote = "";
        if (w.Run is RunView r && w.SlotAt(r.WaveIndex).IsChoice)
        {
            VoteResult res = w.VoteResultAt(r.WaveIndex);
            string reward = RewardAtStake(w, r.WaveIndex) ?? "";
            string[] shapes = ["●", "▲", "■", "◆"];
            string who = string.Concat(Enumerable.Range(0, 4).Where(p => (res.VoterMask & (1 << p)) != 0).Select(p => shapes[p]));
            string why = res.Reason switch { VoteReason.Tie => "tie · random", VoteReason.NoVotes => "no votes · default", _ => who.Length > 0 ? "chosen by " + who : "" };
            vote = string.Join(" · ", new[] { reward, why }.Where(x => x.Length > 0));
        }
        vote = string.Join(" · ", new[] { vote, DifficultyWord(w) }.Where(x => x.Length > 0)); // §20.2: every wave intro names the difficulty
        return [$"{label}{type.Icon} {type.Display.ToUpperInvariant()}", type.HudGoal ?? "", vote, howTo ? type.HowTo! : ""];
    }

    private void IntroDraw(UiCanvas c, World w)
    {
        double since = _time - _introAt;
        double len = _introHowTo ? HowToSeconds : IntroSeconds;
        if (since >= len || _intro.Length == 0) return;
        Vector2 size = c.DesignSize;
        float y = size.Y * 0.27f;
        bool boss = w.BossBar != null;
        float a = (float)Math.Clamp(Math.Min(since, len - since) / (A11y.ReducedMotion ? 0.15 : 0.3), 0, 1); // reduced motion: a 0.15 s fade
        if (since < IntroSeconds)
        {
            Centered(c, size.X / 2, y, _intro[0], boss ? 49 : 36, Ui.Txt with { A = a }, Ui.Bold);
            y += boss ? 60 : 46;
            if (_intro[1].Length > 0) { Centered(c, size.X / 2, y, _intro[1], 26, Ui.Txt with { A = a }); y += 34; }
            if (_intro[2].Length > 0) { Centered(c, size.X / 2, y, _intro[2], 22, Ui.Txt2 with { A = a }); y += 30; }
        }
        else y += boss ? 60 + 34 : 46 + 34 + (_intro[2].Length > 0 ? 30 : 0);
        if (_intro[3].Length > 0) Centered(c, size.X / 2, y, _intro[3], 26, new Color("#7FE3FF") with { A = a }, Ui.Bold);
    }

    /// <summary>"LAST LIFE" chip time for the corner panel (3 s after the second wind).</summary>
    public bool LastLifeChip => _time - _lastLifeAt < 3.0;

    private void Banner(World w, int slot)
    {
        _bannerAt = _time;
        _bannerLen = BannerSeconds;
        SlotOutcome o = w.SlotOutcomes[slot];
        RunSlot rs = w.SlotAt(slot);
        string? reward = RewardAtStake(w, slot);
        string boss = _bossName.ToUpperInvariant();
        bool isBoss = rs.Role != null;
        int n = w.Setup.PlayerCount;
        switch (o.Result)
        {
            case SlotResult.Cleared:
                _bannerTitle = isBoss && boss.Length > 0 ? $"♜ {boss} DOWN" : "WAVE CLEAR";
                var subs = new List<string>();
                if (o.TimeBonus > 0) subs.Add($"QUICK CLEAR · ◎ +{o.TimeBonus}{(n > 1 ? " each" : "")}");
                if (o.RewardPaid && reward != null) subs.Add($"{reward} ✓");
                _bannerSub = string.Join("   ", subs);
                break;
            case SlotResult.Failed:
                if (isBoss && boss.Length > 0)
                {
                    _bannerTitle = $"✗ {boss} WITHDREW";
                    _bannerSub = $"{reward ?? w.Content.SlotRoleWord(rs.Role!).ToLowerInvariant() + " reward"} lost · XP and ◎ kept";
                }
                else
                {
                    WaveTypeDef type = w.Content.Wave(w.WaveIdAt(slot)).Type;
                    _bannerTitle = "✗ WAVE FAILED · out of time" + (type.HudFailBanner is string extra ? " · " + extra : "");
                    BranchRewardDef? kept = rs.IsChoice && w.BranchAt(slot, o.Branch).Reward is string rid ? w.Content.BranchReward(rid).Def : null;
                    _bannerSub = kept is { KeptOnFail: true } ? $"{kept.Icon} {kept.Display} still opens · XP and ◎ kept"
                        : reward != null ? $"{reward} lost · XP and ◎ kept" : "XP and ◎ kept";
                }
                break;
            case SlotResult.Lost:
                _bannerTitle = n == 1 ? "SUBJECT LOST" : "SUBJECTS LOST";
                _bannerSub = "";
                _bannerLen = OutcomeSeconds; // §15.1: the loss banner holds 2 s, then results
                break;
        }
        _outcome = w.RunOutcome switch
        {
            RunOutcome.Cleared => $"{BiomeName(w, slot)} CLEARED",
            RunOutcome.Survived => $"{BiomeName(w, slot)} SURVIVED",
            _ => "",
        };
    }

    private static string BiomeName(World w, int slot) =>
        w.SlotAt(slot).BiomeId is string b ? w.Content.Biome(b).Display.ToUpperInvariant() : "RUN";

    /// <summary>
    /// A slot's label in its biome (containment.md): waves count W1…W5 and boss slots are named by role, so the slot after
    /// the mini-boss is "W4", not the 5th fight. Returns "MINI-BOSS" / "BOSS" for boss slots.
    /// </summary>
    /// <summary>"◈ HARD": the run's difficulty word (ui-ux §20.1/§20.2), or "" with no difficulty registry. Never drawn in a wave.</summary>
    public static string DifficultyWord(World w) =>
        w.DifficultyId is string id && w.Content.Difficulty(id) is DifficultyDef d ? $"◈ {d.Display.ToUpperInvariant()}" : "";

    public static string SlotLabel(World w, int slot)
    {
        RunSlot s = w.SlotAt(slot);
        if (s.Role != null) return w.Content.SlotRoleWord(s.Role).ToUpperInvariant(); // registries/roles.json slotRoles
        int n = 1;
        for (int i = slot - s.IndexInBiome; i < slot; i++) if (w.SlotAt(i).Role == null) n++;
        return $"W{n}";
    }

    /// <summary>The branch reward this slot plays for ("▣ Bonus item"), or null (fixed slot or Normal).</summary>
    public static string? RewardAtStake(World w, int slot)
    {
        RunSlot rs = w.SlotAt(slot);
        string? id = rs.IsChoice ? w.BranchAt(slot, w.ChosenBranch(slot)).Reward : rs.Reward; // Q-103: bosses pay a clear reward
        if (id == null) return null;
        BranchRewardDef r = w.Content.BranchReward(id).Def;
        return r.Prize ? $"{r.Icon} {r.Display}" : null;
    }

    // ------------------------------------------------------------------ drawing

    /// <summary>Draw the block, banners and world markers. <paramref name="inBreak"/>: only banners (the break is about to open).</summary>
    public void Paint(UiCanvas c, World w)
    {
        Vector2 d = c.DesignSize;
        float top = MathF.Round(d.Y * 0.05f);
        bool running = !w.InBreak && w.Wave is WaveView wv && wv.Status == ObjectiveStatus.Running;
        if (running)
        {
            SecondWind(c, w);
            if (w.BossBar is BossBarView bar) BossBlock(c, w, bar, top);
            else
            {
                Markers(c, w);
                ObjectiveBlock(c, w, top);
            }
        }
        if (running) IntroDraw(c, w);
        BannerDraw(c, w);
    }

    private static string Clock(int ticks)
    {
        int s = (int)MathF.Ceiling(Math.Max(0, ticks) / (float)SimConstants.TickRate);
        return $"{s / 60}:{s % 60:00}";
    }

    private static void ShadowText(CanvasItem c, Vector2 at, string s, int size, Color col, Font? f = null)
    {
        Ui.Text(c, at + new Vector2(0, 2), s, size, Shadow with { A = Shadow.A * col.A }, f);
        Ui.Text(c, at, s, size, col, f);
    }

    private static void Centered(CanvasItem c, float cx, float y, string s, int size, Color col, Font? f = null) =>
        ShadowText(c, new Vector2(cx - Ui.Width(s, size, f) / 2, y), s, size, col, f);

    private void ObjectiveBlock(UiCanvas c, World w, float top)
    {
        if (w.Wave is not WaveView wave) return;
        WaveTypeDef type = TypeOf(w, wave);
        float cx = c.DesignSize.X / 2, y = top;
        List<ObjectiveZone> zones = ZoneRows(w);
        string? consequence = LimitConsequence(w, type);
        bool failing = w.WaveLimits is WaveLimitView fl && fl.Hard - fl.Elapsed <= fl.HardWarn;
        // A 55% plate behind the block (UI review): the floor and adds never sit under the text.
        float h = (w.Run != null ? 28 : 0) + 34 + (wave.Progress >= 0f && type.LimitTrack ? 10 : 0) + (zones.Count > 0 ? 30 : 0)
                  + (type.LimitTrack ? 32 : 0) + (failing && consequence != null ? 28 : 0) + (_time - _overtimeAt < ChipSeconds ? 28 : 0);
        Plate(c, cx, y, 600, h);
        if (w.MarkerRevivesOn) ReviveHud.Charges(c, w, new Vector2(cx + 300 - 12 - ReviveHud.ChargesWidth(w), y + 2)); // M5: team revive charges, top right of the block (ui-ux §22.1)
        // Row 0: where you are (+ the branch reward at stake).
        if (w.Run is RunView rv)
        {
            string loc = rv.BiomeId != null
                ? $"{SlotLabel(w, rv.WaveIndex)} · {w.Content.Biome(rv.BiomeId).Display.ToUpperInvariant()}"
                : $"WAVE {rv.WaveIndex + 1}/{rv.WaveCount}";
            if (RewardAtStake(w, rv.WaveIndex) is string rw) loc += " · " + rw;
            Centered(c, cx, y, loc, 22, Ui.Txt2);
            y += 28;
        }
        // Row 1: glyph + type + progress (the plug-in's own text), bar under it.
        string line = $"{type.Icon}  {wave.Text}";
        Centered(c, cx, y, line, 26, Ui.Txt, Ui.Bold);
        y += 34;
        if (wave.Progress >= 0f && type.LimitTrack) // Survive's timer is the goal: no bar (§11.3)
        {
            float bw = 260, bx = cx - bw / 2;
            c.DrawRect(new Rect2(bx, y, bw, 4), new Color(0, 0, 0, 0.6f));
            c.DrawRect(new Rect2(bx, y, bw * Math.Clamp(wave.Progress, 0f, 1f), 4), Ui.Txt);
            y += 10;
        }
        // Hold: one mini meter per zone with the shapes of the players in it (§11.2).
        if (zones.Count > 0) { ZoneRow(c, w, zones, cx, y); y += 30; }
        // Row 2: the limit track on every wave but Survive (§11.3).
        if (type.LimitTrack && w.WaveLimits is WaveLimitView l)
        {
            LimitRow(c, w, l, type, cx, y, showTarget: l.Target >= 0);
            y += 32;
            if (failing && consequence != null) { Centered(c, cx, y, consequence, 22, Ui.Txt, Ui.Bold); y += 28; }
        }
        // Row 3 (2 s): OVERTIME.
        if (_time - _overtimeAt < ChipSeconds) Centered(c, cx, y, "OVERTIME · more enemies", 22, Limit, Ui.Bold);
    }

    private static WaveTypeDef TypeOf(World w, WaveView wave) => w.Content.Wave(wave.Id).Type;

    /// <summary>
    /// Pause › WAVE (ui-ux §11.5, pause-menu §2): the objective and its limits in words, from the same sim views the
    /// HUD draws ("◆ by 0:50 for ◎ +6 each · more enemies after 1:10 · ✗ fails at 1:40 · failing: lose ▣ Bonus item").
    /// </summary>
    public static List<string> WaveWords(World w)
    {
        var lines = new List<string>();
        if (w.Wave is not WaveView wave) return lines;
        WaveTypeDef type = TypeOf(w, wave);
        static string T(int ticks) { int s = Math.Max(0, ticks) / SimConstants.TickRate; return $"{s / 60}:{s % 60:00}"; }
        lines.Add($"{type.Icon} {type.Display.ToUpperInvariant()}: {type.HudGoal ?? w.Content.Wave(wave.Id).Def.Display}");
        lines.Add(wave.Text);
        if (w.WaveLimits is WaveLimitView l)
        {
            lines.Add($"Time in this wave: {T(l.Elapsed)}");
            int n = w.Setup.PlayerCount;
            if (l.Target >= 0 && w.WaveTimeBonusNow > 0) lines.Add($"◆ Clear it by {T(l.Target)} for ◎ +{w.WaveTimeBonusNow}{(n > 1 ? " each" : "")}");
            if (l.Soft >= 0) lines.Add($"More enemies after {T(l.Soft)}");
            if (l.Hard > 0) lines.Add($"✗ The wave fails at {T(l.Hard)}");
            if (l.Hard > 0 && LimitConsequence(w, type) is string lose) lines.Add($"Failing: {lose}");
        }
        return lines;
    }

    /// <summary>"LIMIT ├▬▬◆·│·│┊╱╱┤✗" + one chip on its right (bonus or fail), centred on <paramref name="cx"/>.</summary>
    private void LimitRow(CanvasItem c, World w, WaveLimitView l, WaveTypeDef type, float cx, float y, bool showTarget)
    {
        const float railW = 288, railH = 6;
        float labelW = Ui.Width("LIMIT", 22) + 10;
        string chip = "";
        Color chipCol = Ui.Txt;
        bool fail = false;
        int hardLeft = l.Hard - l.Elapsed;
        if (hardLeft <= l.HardWarn)
        {
            fail = true;
            chip = $"✗ {type.HudFailText} {Clock(hardLeft)}"; // what's lost goes on the row below (§11.3, UI review)
            chipCol = Limit;
        }
        else if (showTarget && l.Soft >= 0 && l.Elapsed < l.Soft)
        {
            bool before = l.Elapsed < l.Target;
            chip = before ? $"+{l.BonusNow} · {Clock(l.TicksToStep)}" : $"+{l.BonusNow} ▼ · {Clock(l.TicksToStep)}";
            bool last10 = !before || l.TicksToStep <= 10 * SimConstants.TickRate;
            chipCol = Ui.Txt with { A = last10 ? 1f : 0.6f };
        }
        else if (showTarget && l.Soft >= 0 && l.Elapsed - l.Soft < SimConstants.TickRate)
        {
            chip = "+0"; // struck for 1 s at the soft limit
            chipCol = Ui.Txt2;
        }
        float chipW = chip.Length > 0 ? Ui.Width(chip, fail ? 26 : 24, Ui.Bold) + (fail ? 16 : 30) : 0;
        float x = cx - (labelW + railW + 28) / 2; // the rail never moves when a chip appears
        Ui.Text(c, new Vector2(x, y), "LIMIT", 22, Ui.Txt2);
        var rail = new Rect2(x + labelW, y + 11, railW, railH);
        Track(c, rail, l, showTarget);
        // ✗ end cap in a frame.
        var cap = new Rect2(rail.End.X + 4, y + 3, 22, 22);
        Ui.Frame(c, cap, Limit, 1.5f, 3);
        Ui.TextMid(c, cap.Position, cap.Size.Y, "✗", 18, Limit, Ui.Bold, cap.Size.X, HorizontalAlignment.Center);
        if (chip.Length == 0) return;
        float chx = cap.End.X + 14;
        if (fail)
        {
            float pulse = A11y.Pulse(_time, 0.4f);
            var fr = new Rect2(chx, y - 4, chipW, 34);
            Ui.Box(c, fr, new Color(0, 0, 0, 0.6f), Limit with { A = pulse }, 2f, 4);
            Ui.TextMid(c, fr.Position + new Vector2(8, 0), fr.Size.Y, chip, 26, Ui.Txt, Ui.Bold);
            return;
        }
        Ui.Draw(c, Icon.Coin, new Vector2(chx, y + 4), 18, chipCol);
        Ui.Text(c, new Vector2(chx + 24, y), chip, 24, chipCol, Ui.Bold);
        if (chip == "+0") c.DrawLine(new Vector2(chx, y + 15), new Vector2(chx + chipW - 6, y + 15), Ui.Txt2, 2f);
    }

    /// <summary>The rail: fill = the wave clock; ◆ target, │ fade steps, ┊ soft mark, overtime hatched.</summary>
    private static void Track(CanvasItem c, Rect2 rail, WaveLimitView l, bool showTarget)
    {
        float span = MathF.Max(1, l.Hard);
        float X(int t) => rail.Position.X + rail.Size.X * Math.Clamp(t / span, 0f, 1f);
        c.DrawRect(rail.Grow(1.5f), new Color(0, 0, 0, 0.6f));
        c.DrawRect(rail, new Color(0.22f, 0.24f, 0.28f));
        if (l.Soft >= 0) Hatch(c, new Rect2(X(l.Soft), rail.Position.Y, rail.End.X - X(l.Soft), rail.Size.Y), Limit with { A = 0.45f });
        float fillEnd = X(l.Elapsed);
        c.DrawRect(new Rect2(rail.Position.X, rail.Position.Y + 1, fillEnd - rail.Position.X, rail.Size.Y - 2), new Color(0.85f, 0.86f, 0.88f));
        if (l.Soft >= 0 && l.Elapsed > l.Soft)
            Hatch(c, new Rect2(X(l.Soft), rail.Position.Y - 1, fillEnd - X(l.Soft), rail.Size.Y + 2), Limit);
        c.DrawRect(rail, new Color(0.65f, 0.67f, 0.72f), false, 1.5f);
        float my = rail.GetCenter().Y;
        if (showTarget && l.Target >= 0)
        {
            for (int t = l.Target + l.FadeStep; l.Soft >= 0 && t < l.Soft; t += l.FadeStep)
                c.DrawLine(new Vector2(X(t), my - 5), new Vector2(X(t), my + 5), Ui.Txt2, 1.5f);
            float tx = X(l.Target);
            c.DrawColoredPolygon([new(tx, my - 8), new(tx + 7, my), new(tx, my + 8), new(tx - 7, my)], Ui.Txt);
            c.DrawPolyline([new(tx, my - 8), new(tx + 7, my), new(tx, my + 8), new(tx - 7, my), new(tx, my - 8)], new Color(0, 0, 0, 0.8f), 1.5f);
        }
        if (l.Soft >= 0)
        {
            float sx = X(l.Soft);
            for (float yy = my - 8; yy < my + 8; yy += 4) c.DrawLine(new Vector2(sx, yy), new Vector2(sx, yy + 2), Ui.Txt, 2f);
        }
    }

    private static void Hatch(CanvasItem c, Rect2 r, Color col)
    {
        if (r.Size.X <= 0) return;
        c.DrawRect(r, col with { A = col.A * 0.35f });
        for (float x = r.Position.X - r.Size.Y; x < r.End.X; x += 5)
        {
            float x0 = MathF.Max(x, r.Position.X), x1 = MathF.Min(x + r.Size.Y, r.End.X);
            if (x1 <= x0) continue;
            float y0 = r.End.Y - (x0 - x), y1 = r.End.Y - (x1 - x);
            c.DrawLine(new Vector2(x0, y0), new Vector2(x1, y1), col, 1.5f);
        }
    }

    // ------------------------------------------------------------------ boss block (§13.1)

    private void BossBlock(UiCanvas c, World w, BossBarView bar, float top)
    {
        float bw = MathF.Min(590, c.DesignSize.X * 0.46f), x = (c.DesignSize.X - bw) / 2, y = top;
        string role = (w.Run?.Role is string sr ? w.Content.SlotRoleWord(sr) : "boss").ToUpperInvariant();
        WaveTypeDef btype = TypeOf(w, w.Wave!.Value);
        string? consequence = LimitConsequence(w, btype);
        bool failing = w.WaveLimits is WaveLimitView fl && fl.Hard - fl.Elapsed <= fl.HardWarn;
        Plate(c, c.DesignSize.X / 2, y, bw + 24, 34 + 24 + 28 + (w.Wave?.Sync != null ? 30 : 0) + 34 + (failing && consequence != null ? 28 : 0));
        ShadowText(c, new Vector2(x, y), $"♜ {role} · {bar.Name.ToUpperInvariant()}", 26, Ui.Txt, Ui.Bold);
        float share = Math.Clamp(bar.Hp / MathF.Max(1f, bar.MaxHp), 0f, 1f);
        if (BossHpPercent)
        {
            string pct = $"{MathF.Ceiling(share * 100f):0}%"; // never shows 0% while the boss stands
            ShadowText(c, new Vector2(x + bw - Ui.Width(pct, 26, Ui.Bold), y), pct, 26, Ui.Txt, Ui.Bold);
        }
        y += 34;
        var hp = new Rect2(x, y, bw, 18);
        c.DrawRect(hp, new Color(0, 0, 0, 0.5f));
        Color fill = bar.Shelled ? new Color(0.95f, 0.95f, 0.95f, 0.6f) : Ui.Txt; // dimmed while sealed
        c.DrawRect(new Rect2(hp.Position, new Vector2(hp.Size.X * share, hp.Size.Y)), fill);
        if (bar.Breather) Hatch(c, new Rect2(hp.Position, new Vector2(hp.Size.X * share, hp.Size.Y)), new Color(0.3f, 0.6f, 1f, 0.9f));
        c.DrawRect(hp, new Color(0.65f, 0.67f, 0.72f), false, 1.5f);
        for (int i = 0; i < bar.Thresholds.Count; i++)
        {
            float tx = hp.Position.X + hp.Size.X * bar.Thresholds[i];
            bool next = i == bar.Phase; // the next threshold below the current phase
            c.DrawRect(new Rect2(tx - 1.5f, hp.Position.Y - (next ? 6 : 4), 3, hp.Size.Y + (next ? 12 : 8)), next ? Colors.White : new Color(0.1f, 0.1f, 0.12f));
        }
        y += 24;
        // Phase row + the damage state on its right.
        ShadowText(c, new Vector2(x, y), $"PHASE {bar.Phase + 1} / {bar.PhaseCount}", 22, Ui.Txt, Ui.Bold);
        SyncView? sync = w.Wave?.Sync;
        string state = bar.Breather ? "⛨ SHIELDED"
            : sync is { CoreOpen: true } && float.IsPositiveInfinity(sync.OpenLeft) ? "CORE EXPOSED" // Meltdown: open for good
            : sync is { CoreOpen: true } ? $"CORE OPEN {sync.OpenLeft:0.0}"
            : bar.Shelled ? "⊘ CORE SEALED · hit a lit terminal"
            : bar.Vulnerable ? "▲ OVERHEATED"
            : "";
        if (state.Length > 0) ShadowText(c, new Vector2(hp.End.X - Ui.Width(state, 22, Ui.Bold), y), state, 22, bar.Breather || bar.Shelled ? Ui.Txt2 : Ui.Txt, Ui.Bold);
        y += 28;
        if (sync != null)
        {
            SyncRow(c, sync, x, y, bw);
            y += 30;
        }
        if (w.WaveLimits is WaveLimitView l)
        {
            LimitRow(c, w, l, btype, c.DesignSize.X / 2, y, showTarget: false);
            y += 34;
            if (failing && consequence != null) { Centered(c, c.DesignSize.X / 2, y, consequence, 22, Ui.Txt, Ui.Bold); y += 28; }
        }
        if (_time - _overtimeAt < ChipSeconds) { Centered(c, c.DesignSize.X / 2, y, "OVERTIME · more adds", 22, Limit, Ui.Bold); y += 28; }
        if (_time - _reqAt < ChipSeconds) { Centered(c, c.DesignSize.X / 2, y, _reqChip, 22, Ui.Txt, Ui.Bold); y += 28; }
        if (_time - _phaseAt < BannerSeconds) Centered(c, c.DesignSize.X / 2, y + 4, $"PHASE {bar.Phase + 1}", 36, Ui.Txt, Ui.Bold);
    }

    /// <summary>"SYNC 1 / 2 · 0:02 ▓▓░ [✓│◉] needs 2": the window, then a zone map shaped like the door layout.</summary>
    private static void SyncRow(CanvasItem c, SyncView s, float x, float y, float bw)
    {
        int armedSectors = s.ArmedSectors;
        string label = s.CoreOpen ? "CORE OPEN" : s.Sectors == 1 ? (s.Terminals.Any(t => t == 1) ? "TERMINAL LIT" : "TERMINAL DARK")
            : s.WindowLeft >= 0 ? $"SYNC {armedSectors} / {s.Needed} · {s.WindowLeft:0.0}" : $"SYNC 0 / {s.Needed}";
        float lx = x + ShadowWidth(c, new Vector2(x, y), label);
        // Zone map: 1 cell, 2 halves (north / south), or 2 × 2; each cell ◉ lit, ✓ armed, ○ dark.
        float cell = 30, mx = lx + 16;
        int cols = s.Sectors >= 4 ? 2 : 1, rows = s.Sectors >= 2 ? 2 : 1;
        float mapW = cols * cell, mapH = rows == 2 ? 36 : 26;
        var map = new Rect2(mx, y, mapW, mapH);
        c.DrawRect(map, new Color(0, 0, 0, 0.5f));
        for (int sec = 0; sec < s.Sectors; sec++)
        {
            int col = s.Sectors >= 4 ? (sec is 0 or 1 ? 1 : 0) : 0; // NE, SE right; SW, NW left
            int row = s.Sectors >= 4 ? (sec is 0 or 3 ? 0 : 1) : sec;
            var r = new Rect2(mx + col * cell, y + row * (mapH / rows), cell, mapH / rows);
            int best = 0;
            for (int i = 0; i < 4; i++) if (s.TerminalSectors[i] == sec) best = Math.Max(best, s.Terminals[i]);
            string g = best == 2 ? "✓" : best == 1 ? "◉" : "○";
            c.DrawRect(r, new Color(0.65f, 0.67f, 0.72f), false, 1f);
            Ui.TextMid(c, r.Position, r.Size.Y, g, rows == 2 ? 16 : 20, best == 0 ? Ui.Off : Ui.Txt, Ui.Bold, r.Size.X, HorizontalAlignment.Center);
        }
        string need = $"needs {s.Needed}" + (s.StallDrops > 0 ? $" ({s.StallDrops} fewer after missed syncs)" : "");
        Ui.Text(c, new Vector2(map.End.X + 14, y), need, 22, Ui.Txt2);
        if (s.WindowLeft >= 0)
        {
            float barX = map.End.X + 14 + Ui.Width(need, 22) + 14, barW = MathF.Max(40, x + bw - barX);
            c.DrawRect(new Rect2(barX, y + 10, barW, 4), new Color(0, 0, 0, 0.6f));
            c.DrawRect(new Rect2(barX, y + 10, barW * Math.Clamp(s.WindowLeft / MathF.Max(0.1f, s.WindowTotal), 0f, 1f), 4), Ui.Txt);
        }
    }

    private static float ShadowWidth(CanvasItem c, Vector2 at, string s)
    {
        ShadowText(c, at, s, 22, Ui.Txt, Ui.Bold);
        return Ui.Width(s, 22, Ui.Bold);
    }

    // ------------------------------------------------------------------ markers and pointers (§11.4)

    /// <summary>Hunt chevrons over each target, and edge pointers (max 4, nearest first) for objectives outside the view.</summary>
    private void Markers(UiCanvas c, World w)
    {
        Camera3D cam = _view.Camera;
        var things = new List<(Vector2 Screen, bool Hostile, string Glyph)>();
        ReadOnlySpan<EnemyState> enemies = w.Enemies;
        if (w.Wave is not WaveView wave) return;
        string zoneGlyph = TypeOf(w, wave).Icon;
        int zoneCount = 0;
        foreach (ObjectiveZone z in w.ObjectiveZones) if (z.Goal) zoneCount++;
        int zoneIndex = -1;
        foreach (EnemyState e in enemies)
        {
            bool marked = w.IsMarked(e.Id);
            bool vent = w.Content.EnemyList[e.Def].ObjectiveTarget; // open vents (objective targets); boss waves draw no markers
            if (!marked && !vent) continue;
            var at = new Vector3(e.X, 1.6f, -e.Y);
            if (cam.IsPositionBehind(at)) continue;
            Vector2 s = c.ToDesign(cam.UnprojectPosition(at));
            things.Add((s, true, zoneGlyph)); // the wave type's own glyph (Hunt ⊛, Lockdown ▦)
            ObjectiveHpBar(c, s, zoneGlyph, e.Hp / MathF.Max(1f, e.MaxHp));
            if (marked) Chevron(c, s + new Vector2(0, -14)); // above the HP bar
        }
        foreach (ObjectiveZone z in w.ObjectiveZones)
        {
            if (!z.Goal) continue;
            zoneIndex++;
            if (z.Fill >= 1f) continue;
            var at = new Vector3(z.X, 0.1f, -z.Y);
            if (cam.IsPositionBehind(at)) continue;
            things.Add((c.ToDesign(cam.UnprojectPosition(at)), false, zoneCount >= 2 ? ((char)('A' + zoneIndex)).ToString() : zoneGlyph));
        }
        Vector2 size = c.DesignSize;
        // Inside the safe zone, clear of the objective block (top) and the corner panels (top and bottom rows).
        var safe = new Rect2(size.X * 0.05f + 24, 210, size.X * 0.9f - 48, size.Y * 0.95f - 110 - 210); // below the objective plate
        Vector2 mid = size / 2;
        foreach (var t in things.Where(t => !safe.HasPoint(t.Screen)).OrderBy(t => (t.Screen - mid).LengthSquared()).Take(4))
        {
            Vector2 dir = (t.Screen - mid).Normalized();
            float sx = dir.X != 0 ? (safe.Size.X / 2) / MathF.Abs(dir.X) : float.MaxValue;
            float sy = dir.Y != 0 ? (safe.Size.Y / 2) / MathF.Abs(dir.Y) : float.MaxValue;
            Vector2 p = mid + dir * MathF.Min(sx, sy);
            Color frame = t.Hostile ? Hostile : Place;
            Ui.Box(c, new Rect2(p - new Vector2(18, 18), new Vector2(36, 36)), new Color(0, 0, 0, 0.65f), frame, 2f, 18);
            Ui.TextMid(c, p - new Vector2(18, 18), 36, t.Glyph, 20, Ui.Txt, Ui.Bold, 36, HorizontalAlignment.Center);
            Vector2 tip = p + dir * 28, side = new Vector2(-dir.Y, dir.X) * 7;
            c.DrawColoredPolygon([tip, p + dir * 19 + side, p + dir * 19 - side], frame);
        }
    }

    /// <summary>
    /// C2 (ui-ux §19.1; user: vents "need a health bar or some form of health indication"): a fixed-size bar over every
    /// objective target (vents, Hunt targets), always shown while alive: the wave glyph in a cap, then a 72 × 10 bar
    /// (white fill on black, hostile frame, quarter ticks).
    /// </summary>
    private static void ObjectiveHpBar(CanvasItem c, Vector2 s, string glyph, float fraction)
    {
        var cap = new Rect2(s + new Vector2(-50, -34), new Vector2(24, 24));
        Ui.Box(c, cap, new Color(0, 0, 0, 0.7f), Hostile, 2f, 4);
        Ui.TextMid(c, cap.Position, cap.Size.Y, glyph, 18, Ui.Txt, Ui.Bold, cap.Size.X, HorizontalAlignment.Center);
        var bar = new Rect2(cap.End.X + 4, cap.Position.Y + 7, 72, 10);
        Ui.Box(c, bar, new Color(0, 0, 0, 0.6f), Hostile, 2f, 2);
        float f = Math.Clamp(fraction, 0f, 1f);
        if (f > 0f) c.DrawRect(new Rect2(bar.Position + new Vector2(3, 3), new Vector2((bar.Size.X - 6) * f, bar.Size.Y - 6)), new Color("#F2F2F2"));
        for (int q = 1; q < 4; q++) c.DrawLine(new Vector2(bar.Position.X + bar.Size.X * q / 4f, bar.Position.Y + 2), new Vector2(bar.Position.X + bar.Size.X * q / 4f, bar.End.Y - 2), new Color(0, 0, 0, 0.6f), 1);
    }

    private static void Chevron(CanvasItem c, Vector2 s)
    {
        Vector2 a = s + new Vector2(-14, -52), b = s + new Vector2(0, -36), d = s + new Vector2(14, -52); // above the elite's HP bar
        c.DrawPolyline([a, b, d], new Color(0, 0, 0, 0.8f), 6f, true);
        c.DrawPolyline([a, b, d], Hostile, 3.5f, true);
    }

    // ------------------------------------------------------------------ second wind (§14)

    private void SecondWind(UiCanvas c, World w)
    {
        if (w.Setup.PlayerCount != 1) return;
        int left = w.SecondWindTicksLeft(0);
        if (left < 0) return;
        Camera3D cam = _view.Camera; // the world desaturates (WorldView.Saturation, set in Update): no flash, no dim
        Vector3 body = _view.PlayerPosition(0);
        if (cam.IsPositionBehind(body)) return;
        Vector2 at = c.ToDesign(cam.UnprojectPosition(body with { Y = 0.05f }));
        float total = MathF.Max(1, w.Content.Combat.SecondWind.DelaySeconds * SimConstants.TickRate);
        float share = 1f - left / total;
        c.DrawArc(at, 34, 0, MathF.Tau, 48, new Color(1, 1, 1, 0.25f), 4f, true);
        c.DrawArc(at, 34, -MathF.PI / 2, -MathF.PI / 2 + MathF.Tau * share, 48, Colors.White, 5f, true);
        Vector2 head = c.ToDesign(cam.UnprojectPosition(body + new Vector3(0, 1.4f, 0)));
        Centered(c, head.X, head.Y - 52, "SECOND WIND", 36, Ui.Txt, Ui.Bold);
    }

    // ------------------------------------------------------------------ banners (§11.3, §13.3, §15.1)

    private void BannerDraw(UiCanvas c, World w)
    {
        double since = _time - _bannerAt;
        Vector2 size = c.DesignSize;
        float cy = size.Y * 0.25f; // above the characters (UI review)
        if (since < _bannerLen && _bannerTitle.Length > 0)
        {
            float a = (float)Math.Clamp(Math.Min(since, _bannerLen - since) / 0.15, 0, 1);
            float tw = MathF.Max(Ui.Width(_bannerTitle, 49, Ui.Bold), Ui.Width(_bannerSub, 26)) + 80;
            Ui.Box(c, new Rect2(size.X / 2 - tw / 2, cy - 16, tw, _bannerSub.Length > 0 ? 112 : 80), new Color(0.055f, 0.059f, 0.078f, 0.82f * a), null, 0, 8);
            Color tc = _bannerTitle.StartsWith('✗') ? Limit : Ui.Txt;
            Centered(c, size.X / 2, cy, _bannerTitle, 49, tc with { A = a }, Ui.Bold);
            if (_bannerSub.Length > 0) Centered(c, size.X / 2, cy + 62, _bannerSub, 26, Ui.Txt with { A = a });
            return;
        }
        // Run end: "CONTAINMENT CLEARED / SURVIVED" for 2 s after the boss banner.
        if (w.RunOutcome is RunOutcome.Cleared or RunOutcome.Survived && _outcome.Length > 0 && since < BannerSeconds + OutcomeSeconds)
        {
            float tw = Ui.Width(_outcome, 49, Ui.Bold) + 80;
            Ui.Box(c, new Rect2(size.X / 2 - tw / 2, cy - 16, tw, 80), new Color(0.055f, 0.059f, 0.078f, 0.85f), null, 0, 8);
            Centered(c, size.X / 2, cy, _outcome, 49, Ui.Txt, Ui.Bold);
        }
    }

    private static void Plate(CanvasItem c, float cx, float y, float w, float h) =>
        Ui.Box(c, new Rect2(cx - w / 2, y - 6, w, h + 10), new Color(0.04f, 0.045f, 0.06f, 0.55f), null, 0, 8);

    /// <summary>What a fail costs, for the row under the fail chip: the branch reward, or a boss slot's reward by its role.</summary>
    private static string? LimitConsequence(World w, WaveTypeDef type)
    {
        if (w.Run is not RunView rv) return null;
        string? lost = RewardAtStake(w, rv.WaveIndex) is string rw ? $"lose {rw}" : rv.Role != null ? $"lose the {w.Content.SlotRoleWord(rv.Role).ToLowerInvariant()} reward" : null;
        if (lost == null) return type.HudFailBanner is string fb ? fb : null;
        return type.HudFailBanner is string extra ? $"{extra} · {lost}" : lost;
    }

    /// <summary>The objective's goal zones when there are two or more (Hold): one meter each (§11.2).</summary>
    private static List<ObjectiveZone> ZoneRows(World w)
    {
        var zones = new List<ObjectiveZone>();
        foreach (ObjectiveZone z in w.ObjectiveZones) if (z.Goal) zones.Add(z);
        if (zones.Count < 2) zones.Clear();
        return zones;
    }

    /// <summary>"A ▓▓▓░ ●▲   B ▓░░░ ■": letter, meter, and the shapes of the up players inside each zone.</summary>
    private static void ZoneRow(CanvasItem c, World w, List<ObjectiveZone> zones, float cx, float y)
    {
        const float meterW = 90, slotW = 200;
        float x = cx - zones.Count * slotW / 2;
        for (int i = 0; i < zones.Count; i++)
        {
            ObjectiveZone z = zones[i];
            float zx = x + i * slotW;
            ShadowText(c, new Vector2(zx, y), ((char)('A' + i)).ToString(), 22, Ui.Txt, Ui.Bold);
            var bar = new Rect2(zx + 22, y + 9, meterW, 8);
            c.DrawRect(bar, new Color(0, 0, 0, 0.6f));
            c.DrawRect(new Rect2(bar.Position, new Vector2(meterW * Math.Clamp(z.Fill, 0f, 1f), 8)), Ui.Txt);
            c.DrawRect(bar, new Color(0.65f, 0.67f, 0.72f), false, 1f);
            float sx = bar.End.X + 8;
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
            {
                if (!w.IsActive(p) || w.IsOut(p)) continue;
                (float px, float py) = w.Position(p);
                if ((px - z.X) * (px - z.X) + (py - z.Y) * (py - z.Y) > z.Radius * z.Radius) continue;
                Ui.Draw(c, Ui.Shape(p), new Vector2(sx, y + 3), 18, Ui.PlayerColor(p));
                sx += 20;
            }
        }
    }

    /// <summary>The solo second wind pip (§14): a solid disc with a cross while ready; hollow and crossed out once spent.</summary>
    public static void Pip(CanvasItem c, World w, Vector2 at)
    {
        if (w.Setup.PlayerCount != 1 || w.Run == null) return;
        bool ready = w.ReviveCharges > 0;
        Vector2 m = at + new Vector2(10, 13);
        if (ready)
        {
            c.DrawCircle(m, 9, Ui.Txt);
            c.DrawRect(new Rect2(m - new Vector2(1.5f, 6), new Vector2(3, 12)), new Color(0.1f, 0.1f, 0.12f));
            c.DrawRect(new Rect2(m - new Vector2(6, 1.5f), new Vector2(12, 3)), new Color(0.1f, 0.1f, 0.12f));
        }
        else
        {
            c.DrawArc(m, 8, 0, MathF.Tau, 24, Ui.Off, 2f, true);
            c.DrawLine(m + new Vector2(-7, 7), m + new Vector2(7, -7), Ui.Off, 2f);
        }
    }
}
