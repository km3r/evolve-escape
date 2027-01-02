using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Evolve.Core.Content;
using Evolve.Core.Encounters;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;
using static Evolve.Client.Ui.Kit.Kit;
using ChipKind = Evolve.Client.Ui.Kit.ChipKind;

namespace Evolve.Client.Ui;

/// <summary>
/// The objective HUD (mockups.md §3 and S.4, approved 2026-12-22): one line of what to do and how far, then the limit
/// bar and what it means (the quick-clear bonus, or the fail countdown). The boss block has the name and phase, HP with
/// phase ticks, the Lockdown AI's sync row and zone map, and the same track. Also the wave intro, wave-end banners, edge
/// pointers to off-screen objectives, Hunt chevrons and the solo second wind. What the track means in words, the branch
/// reward and what failing costs are in Pause › THIS WAVE. Every number comes from the sim's views; the UI does no math.
/// </summary>
public sealed partial class ObjectiveHud
{
    public const double BannerSeconds = 1.8, OutcomeSeconds = 2.0, ChipSeconds = 2.0;
    private static readonly Color Limit = Theme.C(UiTokens.HudLimit); // ui.limit (art owns the final value): never a player colour, gold or white
    private static readonly Color Hostile = Theme.C(UiTokens.HudHostile);
    private static readonly Color Place = Theme.C(UiTokens.HudPlace);
    private static readonly Color Shadow = Ui.Shadow;
    /// <summary>What every box here stands on: as solid as the corner panels, so words read over a pale wall.</summary>
    private static readonly Color Plate = Ui.Panel with { A = 0.78f };
    /// <summary>Where the block at the top ends: the intro goes right under it, off the players.</summary>
    private float _blockEnd = 128;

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
    public const double CardSeconds = 3.2;
    private BiomeDef? _card;
    private double _cardAt = -99;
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
        if (boss is BossBarView bar) _bossName = w.BossLink != null ? FightName(w) : bar.Name;
        UpdateLink(w);
        // Wave end: one banner per ended slot (the sim's outcome record), then the break or the run end.
        if (w.LastEndedSlot != _lastEnded && w.LastEndedSlot >= 0)
        {
            _lastEnded = w.LastEndedSlot;
            bool ended = w.InBreak || w.RunOutcome != RunOutcome.Running;
            if (ended) Banner(w, _lastEnded);
        }
        if (w.RunOutcome != RunOutcome.Running && _runEndAt < -98) _runEndAt = _time;
        // Soft limit passed: MORE ENEMIES (2 s); boss phase changes: "PHASE n" (1.5 s).
        bool over = w.WaveLimits is WaveLimitView l && l.Soft >= 0 && l.Elapsed >= l.Soft && w.Wave?.Status == ObjectiveStatus.Running;
        if (over && !_wasOvertime) _overtimeAt = _time;
        _wasOvertime = over;
        int phase = w.BossLink != null ? 0 : boss?.Phase ?? -1; // linked bosses have phases of their own: no "PHASE n" for the pair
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
            _card = w.Run is { SlotInBiome: 0, BiomeId: string biome } ? w.Content.Biome(biome) : null;
            if (_card is not { Arrival.Card.Length: > 0 }) _card = null;
            _cardAt = _time;
            _introAt = _card == null ? _time : _time + CardSeconds; // the biome's card first, then the wave's line
            _intro = IntroLines(w, wv0, out _introHowTo);
        }
        if (w.Setup.PlayerCount == 1) _view.Saturation = w.SecondWindTicksLeft(0) >= 0 ? 0.4f : 1f; // §14: the world desaturates while down
        // Solo second wind spent: "LAST LIFE" under the panel for 3 s.
        bool down = w.Setup.PlayerCount == 1 && w.SecondWindTicksLeft(0) >= 0;
        if (_wasDown && !down && !w.IsOut(0)) _lastLifeAt = _time;
        _wasDown = down;
    }

    /// <summary>The intro: one line (wave · type · what to do; the first time a type appears, its "how to"), and under it why this branch plays when a vote was a tie or nobody voted (2P+).</summary>
    private string[] IntroLines(World w, WaveView wave, out bool howTo)
    {
        WaveTypeDef type = TypeOf(w, wave);
        howTo = type.HowTo != null && !SeenBefore(type.Id);
        MarkSeen(type.Id);
        string? own = w.Content.Wave(wave.Id).Def.HudGoal; // a wave with its own line (clamps, not vents) keeps it the first time too
        string goal = own ?? (howTo ? type.HowTo! : type.HudGoal ?? "");
        static string Line1(params string[] parts) => string.Join(" · ", parts.Where(x => x.Length > 0));
        if (w.BossLink is BossLinkView link) return [Line1(FightName(w).ToUpperInvariant(), LinkGoal(w, link)), ""];
        if (w.BossBar is BossBarView bar)
        {
            EnemyDef def = w.Content.EnemyList[w.Enemies.ToArray().First(e => e.Id == bar.EnemyId).Def];
            return [Line1(bar.Name.ToUpperInvariant(), howTo ? goal : def.Epithet ?? goal), ""];
        }
        string label = w.Run is RunView rv && rv.BiomeId != null ? SlotLabel(w, rv.WaveIndex) : "", why = "";
        if (label.Length > 1 && label[0] == 'W' && char.IsDigit(label[1])) label = "WAVE " + label[1..];
        if (w.Setup.PlayerCount > 1 && w.Run is RunView r && w.SlotAt(r.WaveIndex).IsChoice)
            why = w.VoteResultAt(r.WaveIndex).Reason switch { VoteReason.Tie => "Tied vote: picked at random", VoteReason.NoVotes => "Nobody voted: the default branch", _ => "" };
        return [Line1(label, type.Display.ToUpperInvariant(), goal), why];
    }

    /// <summary>A new biome (overgrown-labs.md): its name and one line per hazard, above the players, for about 3 s.</summary>
    private void CardDraw(UiCanvas c)
    {
        double since = _time - _cardAt;
        if (_card?.Arrival is not { } arrival || since >= CardSeconds) return;
        float a = (float)Math.Clamp(Math.Min(since, CardSeconds - since) / (A11y.ReducedMotion ? 0.15 : 0.3), 0, 1);
        string title = _card.Display.ToUpperInvariant();
        float lh = Line(TBody) + S2, icon = Line(TBody), textX = icon + S3;
        float iw = MathF.Max(Ui.Width(title, TTitle, Ui.Bold), arrival.Card.Max(l => textX + Ui.Width(l.Text, TBody)));
        float h = Line(TTitle) + S2 + arrival.Card.Length * lh;
        var box = new Rect2((c.DesignSize.X - iw) / 2 - S5, _blockEnd + S2, iw + 2 * S5, h + 2 * S3);
        Ui.Box(c, box, Plate with { A = Plate.A * a }, null, 0, RMd);
        float x = box.Position.X + S5, y = box.Position.Y + S3;
        Ui.Text(c, new Vector2(box.Position.X, y), title, TTitle, Ui.Txt with { A = a }, Ui.Bold, box.Size.X, HorizontalAlignment.Center);
        y += Line(TTitle) + S2;
        foreach (BiomeCardLine line in arrival.Card)
        {
            Ui.Draw(c, line.Icon, new Vector2(x, y), icon, Ui.Txt with { A = a });
            Ui.Text(c, new Vector2(x + textX, y), line.Text, TBody, Ui.Txt with { A = a });
            y += lh;
        }
    }

    private void IntroDraw(UiCanvas c)
    {
        double since = _time - _introAt, len = _introHowTo ? HowToSeconds : IntroSeconds;
        CardDraw(c);
        if (since < 0 || since >= len || _intro.Length == 0) return;
        float a = (float)Math.Clamp(Math.Min(since, len - since) / (A11y.ReducedMotion ? 0.15 : 0.3), 0, 1); // reduced motion: a 0.15 s fade
        Vector2 size = c.DesignSize;
        float maxW = size.X * 0.9f - 2 * S5, lh = Line(TTitle);
        List<string> lines = Ui.Wrap(_intro[0], TTitle, maxW, 2, Ui.Bold);
        float iw = lines.Max(l => Ui.Width(l, TTitle, Ui.Bold)), h = lines.Count * lh;
        if (_intro[1].Length > 0) { iw = MathF.Max(iw, Ui.Width(_intro[1], TBody)); h += Line(TBody); }
        var box = new Rect2((size.X - iw) / 2 - S5, _blockEnd + S2, iw + 2 * S5, h + 2 * S2);
        Ui.Box(c, box, Plate with { A = Plate.A * a }, null, 0, RMd);
        float y = box.Position.Y + S2;
        foreach (string line in lines)
        {
            Ui.Text(c, new Vector2(box.Position.X, y), line, TTitle, Ui.Txt with { A = a }, Ui.Bold, box.Size.X, HorizontalAlignment.Center);
            y += lh;
        }
        if (_intro[1].Length > 0) Ui.Text(c, new Vector2(box.Position.X, y), _intro[1], TBody, Ui.Txt2 with { A = a }, null, box.Size.X, HorizontalAlignment.Center);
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
                _bannerTitle = isBoss && boss.Length > 0 ? $"♛ {boss} DOWN" : "WAVE CLEAR";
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
        if (WaveHud.WorldOnly) // trailer capture: only what sits in the arena, nothing pinned to the screen
        {
            if (running && w.BossLink == null && w.BossBar == null) Markers(c, w);
            return;
        }
        if (running)
        {
            SecondWind(c, w);
            if (w.BossLink is BossLinkView link && link.Alive > 0) LinkBlock(c, w, link, top);
            else if (w.BossBar is BossBarView bar) { BossBlock(c, w, bar, top); DockMeter(c, w, bar); }
            else
            {
                Markers(c, w);
                ObjectiveBlock(c, w, top);
            }
        }
        if (running) IntroDraw(c);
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

    /// <summary>
    /// What to do on the left, how far on the right (always counting up to done), the team's revives after it (2P+); under
    /// them the limit bar and what it means now: what clearing it pays and for how long, or when the wave fails.
    /// </summary>
    private void ObjectiveBlock(UiCanvas c, World w, float top)
    {
        if (w.Wave is not WaveView wave) return;
        WaveTypeDef type = TypeOf(w, wave);
        const float bw = 512;
        float x = (c.DesignSize.X - bw) / 2, lh = Line(TLabel);
        WaveLimitView? limits = type.LimitTrack ? w.WaveLimits : null; // Survive's timer is the goal: no track (§11.3)
        float h = limits != null ? S2 + lh + S1 + ChipH + S2 : S2 + lh + S2, y = top + S2, left = x + S3, end = x + bw - S3;
        Ui.Box(c, new Rect2(x, top, bw, h), Plate, null, 0, RSm);
        _blockEnd = top + h;
        if (w.MarkerRevivesOn) // M5: team revive charges (ui-ux §22.1)
        {
            string charges = w.ReviveCharges.ToString(CultureInfo.InvariantCulture);
            bool none = w.ReviveCharges <= 0;
            float cw = IconMin + S1 + Ui.Width(charges, TMin, Ui.Bold);
            Ui.Draw(c, G.Revive, new Vector2(end - cw, y + (lh - IconMin) / 2), IconMin, none ? Ui.Txt2 : Ui.Txt);
            Ui.TextMid(c, new Vector2(end - cw + IconMin + S1, y), lh, charges, TMin, none ? Ui.Txt2 : Ui.Txt, Ui.Bold);
            end -= cw + S4;
        }
        (string name, string far) = NameAndCount(type, wave.Text);
        float room = end - left, nw = Ui.Width(name, TLabel, Ui.Bold);
        List<ObjectiveZone> zones = ZoneRows(w);
        if (zones.Count > 0) ZoneRow(c, zones, name, left, y, room, lh);
        else if (nw + S4 + Ui.Width(far, TLabel, Ui.Bold) <= room)
        {
            Ui.TextMid(c, new Vector2(left, y), lh, name, TLabel, Ui.Txt, Ui.Bold);
            Ui.TextMid(c, new Vector2(left, y), lh, far, TLabel, Ui.Txt, Ui.Bold, room, HorizontalAlignment.Right);
        }
        else Ui.TextMid(c, new Vector2(left, y), lh, $"{type.Icon} {(far.Length > 0 ? far : wave.Text)}", TLabel, Ui.Txt, Ui.Bold, room); // the count says what it is about
        if (limits is WaveLimitView l) LimitRow(c, l, type, new Rect2(x + S4, y + lh + S1, bw - S4 - S3, ChipH), showTarget: l.Target >= 0);
    }

    /// <summary>"LOCKDOWN · 1 / 4 vents shut" → what to do ("▦ LOCKDOWN") and how far ("1 / 4 vents shut").</summary>
    private static (string Name, string Far) NameAndCount(WaveTypeDef type, string text)
    {
        string name = type.Display.ToUpperInvariant();
        return ($"{type.Icon} {name}", text.StartsWith(name, StringComparison.Ordinal) ? text[name.Length..].TrimStart(' ', '·') : text);
    }

    private static WaveTypeDef TypeOf(World w, WaveView wave) => w.Content.Wave(wave.Id).Type;

    /// <summary>
    /// Pause › THIS WAVE (mockups.md §7, ui-ux §11.5): the objective and its limits in words, from the same sim views the
    /// HUD draws ("Clear it by 0:50 for ◎ +6 each · more enemies after 1:10 · ✗ fails at 1:40 · failing: lose ▣ Bonus item").
    /// </summary>
    public static List<string> WaveWords(World w)
    {
        var lines = new List<string>();
        if (w.Wave is not WaveView wave) return lines;
        WaveTypeDef type = TypeOf(w, wave);
        static string T(int ticks) { int s = Math.Max(0, ticks) / SimConstants.TickRate; return $"{s / 60}:{s % 60:00}"; }
        lines.Add($"{type.Icon} {type.Display.ToUpperInvariant()}: {w.Content.Wave(wave.Id).Def.HudGoal ?? type.HudGoal ?? w.Content.Wave(wave.Id).Def.Display}");
        lines.Add(wave.Text);
        if (type.LimitTrack && w.WaveLimits is WaveLimitView l)
        {
            lines.Add($"Time in this wave: {T(l.Elapsed)}");
            int n = w.Setup.PlayerCount;
            if (l.Target >= 0 && w.WaveTimeBonusNow > 0) lines.Add($"Clear it by {T(l.Target)} for ◎ +{w.WaveTimeBonusNow}{(n > 1 ? " each" : "")}");
            if (l.Soft >= 0) lines.Add($"More enemies after {T(l.Soft)}");
            if (l.Hard > 0) lines.Add($"✗ The wave fails at {T(l.Hard)}");
        }
        BranchRewardDef? branch = w.Run is RunView rv && w.SlotAt(rv.WaveIndex).IsChoice && w.BranchAt(rv.WaveIndex, w.ChosenBranch(rv.WaveIndex)).Reward is string id ? w.Content.BranchReward(id).Def : null;
        if (branch is { Prize: true }) lines.Add($"Prize: {branch.Icon} {branch.Display}. {branch.CardText?.TrimEnd('.')}.");
        else if (w.Run is RunView r && RewardAtStake(w, r.WaveIndex) is string prize) lines.Add($"Prize: {prize}");
        if (type.LimitTrack && w.WaveLimits is WaveLimitView h && h.Hard > 0)
            lines.Add(branch is { KeptOnFail: true } ? $"Failing keeps XP and ◎, and {branch.Icon} {branch.Display} still opens"
                : LimitConsequence(w, type) is string lose ? $"Failing: {lose}. XP and ◎ are kept" : "Failing keeps XP and ◎");
        return lines;
    }

    /// <summary>
    /// The limit bar and, at its right, what it means now: "◎ +5 for 0:42" (clear it in that time and this is what you get),
    /// MORE ENEMIES for 2 s at the soft limit, or the fail countdown. The words' room is kept while there is a bonus, so the
    /// bar only changes length once, when the wave is about to fail.
    /// </summary>
    private void LimitRow(CanvasItem c, WaveLimitView l, WaveTypeDef type, Rect2 row, bool showTarget)
    {
        const string more = "MORE ENEMIES", pays = " for ";
        int hardLeft = l.Hard - l.Elapsed;
        bool paid = showTarget && l.Soft >= 0, fail = hardLeft <= l.HardWarn, over = !fail && _time - _overtimeAt < ChipSeconds;
        string chip = fail ? $"✗ {type.HudFailText} {Clock(hardLeft)}" : over ? more : "";
        if (fail && row.Size.X - S3 - ChipWidth(chip) < 110) chip = $"✗ FAILS {Clock(hardLeft)}"; // larger text: the bar keeps a readable length
        float w = chip.Length > 0 ? ChipWidth(chip) : 0;
        float keep = MathF.Max(w, paid && !fail ? MathF.Max(Ui.Width("◎ +88", TMin, Ui.Bold) + Ui.Width(pays, TMin) + Ui.Width("0:00", TMin, Ui.Bold), ChipWidth(more)) : 0);
        Track(c, new Rect2(row.Position.X, row.Position.Y + (row.Size.Y - 10) / 2, row.Size.X - (keep > 0 ? keep + S3 : S1), 10), l, showTarget);
        if (w > 0)
        {
            var at = new Rect2(row.End.X - w, row.Position.Y, w, ChipH);
            Chip(c, at.Position, ChipKind.Status, chip);
            Ui.Frame(c, at, Limit with { A = fail ? A11y.Pulse(_time, 0.4f) : 1f }, FrameW, RSm);
            return;
        }
        if (!paid || l.Elapsed >= l.Soft) return;
        float x = row.End.X;
        foreach ((string part, Color col, Font? f) in new[] { (Clock(l.TicksToStep), Ui.Txt, (Font?)Ui.Bold), (pays, Ui.Txt2, null), ($"◎ +{l.BonusNow}", Ui.Txt, Ui.Bold) })
        {
            x -= Ui.Width(part, TMin, f);
            Ui.TextMid(c, new Vector2(x, row.Position.Y), row.Size.Y, part, TMin, col, f);
        }
    }

    /// <summary>The bar fills with the wave's time. A gold mark: the full bonus ends. Red stripes: more enemies come. A red mark at the end: the wave fails.</summary>
    internal static void Track(CanvasItem c, Rect2 rail, WaveLimitView l, bool showTarget)
    {
        float span = MathF.Max(1, l.Hard);
        float X(int t) => rail.Position.X + rail.Size.X * Math.Clamp(t / span, 0f, 1f);
        c.DrawRect(rail.Grow(1.5f), Ui.ScrimBar);
        c.DrawRect(rail, Theme.C(UiTokens.HudRail));
        if (l.Soft >= 0) Hatch(c, new Rect2(X(l.Soft), rail.Position.Y, rail.End.X - X(l.Soft), rail.Size.Y), Limit with { A = 0.6f });
        float fillEnd = X(l.Elapsed);
        c.DrawRect(new Rect2(rail.Position.X, rail.Position.Y + 1, fillEnd - rail.Position.X, rail.Size.Y - 2), Theme.C(UiTokens.HudFill));
        if (l.Soft >= 0 && l.Elapsed > l.Soft)
            Hatch(c, new Rect2(X(l.Soft), rail.Position.Y - 1, fillEnd - X(l.Soft), rail.Size.Y + 2), Limit);
        void Mark(float x, Color col)
        {
            c.DrawRect(new Rect2(x - 3, rail.Position.Y - 5, 6, rail.Size.Y + 10), Ui.Shadow);
            c.DrawRect(new Rect2(x - 1.5f, rail.Position.Y - 4, 3, rail.Size.Y + 8), col);
        }
        if (showTarget && l.Target >= 0) Mark(X(l.Target), Theme.C(UiTokens.Money));
        Mark(rail.End.X, Limit);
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

    /// <summary>
    /// Name, phase and damage state; HP with its phase ticks (the mock-up leaves the bar out, §13 keeps it as built); the
    /// Lockdown AI's sync row; the limit track.
    /// </summary>
    private void BossBlock(UiCanvas c, World w, BossBarView bar, float top)
    {
        float bw = MathF.Min(Ui.TextScale > 1.2f ? 576 : 590, c.DesignSize.X * 0.46f), x = (c.DesignSize.X - bw) / 2, ix = x + S4, iw = bw - 2 * S4;
        const float hpH = 14;
        SyncView? sync = w.Wave?.Sync;
        float h = S2 + Line(TLabel) + S1 + hpH + S2 + (sync != null ? Line(TMin) + S1 : 0) + ChipH + S2;
        Ui.Box(c, new Rect2(x, top, bw, h), Plate, null, 0, RSm);
        _blockEnd = top + h;
        float y = top + S2, share = Math.Clamp(bar.Hp / MathF.Max(1f, bar.MaxHp), 0f, 1f);
        string name = bar.Name.ToUpperInvariant(), phase = $"PHASE {bar.Phase + 1} / {bar.PhaseCount}";
        string state = bar.Breather ? " · ⛨ SHIELDED" : bar.Vulnerable ? $" · {(w.FindEnemy(bar.EnemyId) is { } boss ? w.Content.EnemyList[boss.Def].OpeningWord : null) ?? "OVERHEATED"}" : "";
        if (BossHpPercent) state += $" · {MathF.Ceiling(share * 100f):0}%"; // never shows 0% while the boss stands
        string head = Ui.First(iw, TLabel, Ui.Bold, $"{name} · {phase}{state}", $"{name} · {bar.Phase + 1} / {bar.PhaseCount}{state}", $"{phase}{state}");
        Ui.TextMid(c, new Vector2(ix, y), Line(TLabel), head, TLabel, Ui.Txt, Ui.Bold, iw, HorizontalAlignment.Center);
        y += Line(TLabel) + S1;
        var hp = new Rect2(ix, y, iw, hpH);
        HpBar(c, bar, hp, share);
        y += hpH + S2;
        if (sync != null)
        {
            SyncRow(c, sync, bar.Sealed, _time - _reqAt < ChipSeconds ? _reqChip : "", ix, y, iw);
            y += Line(TMin) + S1;
        }
        if (w.WaveLimits is WaveLimitView l) LimitRow(c, l, TypeOf(w, w.Wave!.Value), new Rect2(ix, y, bw - S4 - S3, ChipH), showTarget: false);
        if (_time - _phaseAt < BannerSeconds) Centered(c, c.DesignSize.X / 2, top + h + S2, $"PHASE {bar.Phase + 1}", TTitle, Ui.Txt, Ui.Bold);
    }

    /// <summary>
    /// The zone map, then "SYNC 1 / 2 · 1.4". One cell per sector, laid out like the doors (one, north / south, or 2 × 2):
    /// filled = armed, framed with a dot = lit, dim frame = dark. <paramref name="changed"/> shows for 2 s when the need changes.
    /// </summary>
    private static void SyncRow(CanvasItem c, SyncView s, bool sealedCore, string changed, float x, float y, float w)
    {
        string label = changed.Length > 0 ? changed.ToUpperInvariant()
            : s.CoreOpen ? float.IsPositiveInfinity(s.OpenLeft) ? "CORE EXPOSED" : $"CORE OPEN {s.OpenLeft.ToString("0.0", CultureInfo.InvariantCulture)}" // Meltdown: open for good
            : s.Sectors == 1 ? s.Terminals.Any(t => t == 1) ? "TERMINAL LIT · hit it" : "TERMINAL DARK"
            : s.WindowLeft >= 0 ? $"SYNC {s.ArmedSectors} / {s.Needed} · {s.WindowLeft.ToString("0.0", CultureInfo.InvariantCulture)}"
            : $"SYNC 0 / {s.Needed}{(sealedCore ? " · hit a lit terminal" : "")}";
        const float cw = 24, gap = 3;
        int cols = s.Sectors >= 4 ? 2 : 1, rows = s.Sectors >= 2 ? 2 : 1;
        float lh = Line(TMin), ch = rows == 2 ? 11 : 20, mapW = cols * (cw + gap), mapH = rows * (ch + gap) - gap;
        float zx = x + (w - mapW - S3 - Ui.Width(label, TMin, Ui.Bold)) / 2, zy = y + (lh - mapH) / 2;
        Color zone = Theme.C(UiTokens.HudZone);
        for (int sec = 0; sec < s.Sectors; sec++)
        {
            int col = s.Sectors >= 4 ? (sec is 0 or 1 ? 1 : 0) : 0; // NE, SE right; SW, NW left
            int row = s.Sectors >= 4 ? (sec is 0 or 3 ? 0 : 1) : sec;
            var r = new Rect2(zx + col * (cw + gap), zy + row * (ch + gap), cw, ch);
            int best = 0;
            for (int i = 0; i < 4; i++) if (s.TerminalSectors[i] == sec) best = Math.Max(best, s.Terminals[i]);
            if (best == 2) { c.DrawRect(r, zone); continue; }
            Ui.Frame(c, r, best == 1 ? zone : Ui.Off, best == 1 ? 2f : 1.5f, 2);
            if (best == 1) c.DrawCircle(r.GetCenter(), 3, zone);
        }
        Ui.Text(c, new Vector2(zx + mapW + S3, y), label, TMin, s.CoreOpen || !sealedCore || s.WindowLeft >= 0 ? Ui.Txt : Ui.Txt2, Ui.Bold, w - mapW - S3);
        if (s.WindowLeft >= 0) // the window closing, as a line under the row
            c.DrawRect(new Rect2(zx + mapW + S3, y + lh - 1, Ui.Width(label, TMin, Ui.Bold) * Math.Clamp(s.WindowLeft / MathF.Max(0.1f, s.WindowTotal), 0f, 1f), 3), Ui.Txt);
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
            things.Add((s, true, zoneGlyph)); // the wave type's own glyph (Hunt ☠, Lockdown ▦)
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
        var safe = new Rect2(size.X * 0.05f + 24, 170, size.X * 0.9f - 48, size.Y * 0.95f - 118 - 170); // below the objective plate
        Vector2 mid = size / 2;
        foreach (var t in things.Where(t => !safe.HasPoint(t.Screen)).OrderBy(t => (t.Screen - mid).LengthSquared()).Take(4))
        {
            Vector2 dir = (t.Screen - mid).Normalized();
            float sx = dir.X != 0 ? (safe.Size.X / 2) / MathF.Abs(dir.X) : float.MaxValue;
            float sy = dir.Y != 0 ? (safe.Size.Y / 2) / MathF.Abs(dir.Y) : float.MaxValue;
            Vector2 p = mid + dir * MathF.Min(sx, sy);
            Color frame = t.Hostile ? Hostile : Place;
            Ui.Box(c, new Rect2(p - new Vector2(18, 18), new Vector2(36, 36)), Ui.Black with { A = 0.65f }, frame, 2f, 18);
            Ui.TextMid(c, p - new Vector2(18, 18), 36, t.Glyph, TMin, Ui.Txt, Ui.Bold, 36, HorizontalAlignment.Center);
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
        Ui.Box(c, cap, Ui.ScrimBreak, Hostile, 2f, 4);
        Ui.TextMid(c, cap.Position, cap.Size.Y, glyph, 18, Ui.Txt, Ui.Bold, cap.Size.X, HorizontalAlignment.Center);
        var bar = new Rect2(cap.End.X + 4, cap.Position.Y + 7, 72, 10);
        Ui.Box(c, bar, Ui.ScrimBar, Hostile, 2f, 2);
        float f = Math.Clamp(fraction, 0f, 1f);
        if (f > 0f) c.DrawRect(new Rect2(bar.Position + new Vector2(3, 3), new Vector2((bar.Size.X - 6) * f, bar.Size.Y - 6)), Ui.Txt);
        for (int q = 1; q < 4; q++) c.DrawLine(new Vector2(bar.Position.X + bar.Size.X * q / 4f, bar.Position.Y + 2), new Vector2(bar.Position.X + bar.Size.X * q / 4f, bar.End.Y - 2), Ui.ScrimBar, 1);
    }

    /// <summary>
    /// Over a boss that has sat down on something: what to do about it, how close it is to falling off (white), and the time left
    /// until it lets go (the thin hostile line, running out).
    /// </summary>
    private void DockMeter(UiCanvas c, World w, BossBarView bar)
    {
        float winding = w.BossChannel(bar.EnemyId, Evolve.Core.Content.EngineChannels.Winding);
        if (winding <= 0f || w.FindEnemy(bar.EnemyId) is not EnemyState e) return;
        var at = new Vector3(e.X, 3.2f, -e.Y);
        if (_view.Camera.IsPositionBehind(at)) return;
        Vector2 s = c.ToDesign(_view.Camera.UnprojectPosition(at));
        const string label = "KNOCK IT OFF";
        float width = MathF.Max(150f, Ui.Width(label, TMin, Ui.Bold) + 2 * S2), lh = Line(TMin), h = lh + 12 + 5 + 3 * S1;
        var box = new Rect2(s.X - width / 2, s.Y - h - S2, width, h);
        Ui.Box(c, box, Plate, null, 0, RSm);
        Ui.TextMid(c, box.Position, lh, label, TMin, Ui.Txt, Ui.Bold, width, HorizontalAlignment.Center);
        var knock = new Rect2(box.Position + new Vector2(S2, lh + S1), new Vector2(width - 2 * S2, 12));
        c.DrawRect(knock, Ui.ScrimBar);
        c.DrawRect(new Rect2(knock.Position, new Vector2(knock.Size.X * Math.Clamp(w.BossChannel(bar.EnemyId, Evolve.Core.Content.EngineChannels.Shaken), 0f, 1f), knock.Size.Y)), Ui.Txt);
        c.DrawRect(knock, Theme.C(UiTokens.HudOutline), false, 1.5f);
        c.DrawRect(new Rect2(knock.Position.X, knock.End.Y + S1, knock.Size.X * (1f - Math.Clamp(winding, 0f, 1f)), 5), Hostile);
    }

    private static void Chevron(CanvasItem c, Vector2 s)
    {
        Vector2 a = s + new Vector2(-14, -52), b = s + new Vector2(0, -36), d = s + new Vector2(14, -52); // above the elite's HP bar
        c.DrawPolyline([a, b, d], Ui.Shadow, 6f, true);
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
        c.DrawArc(at, 34, 0, MathF.Tau, 48, Ui.White with { A = 0.25f }, 4f, true);
        c.DrawArc(at, 34, -MathF.PI / 2, -MathF.PI / 2 + MathF.Tau * share, 48, Ui.White, 5f, true);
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
            Ui.Box(c, new Rect2(size.X / 2 - tw / 2, cy - 16, tw, _bannerSub.Length > 0 ? 112 : 80), Ui.Panel with { A = 0.82f * a }, null, 0, 8);
            Color tc = _bannerTitle.StartsWith('✗') ? Limit : Ui.Txt;
            Centered(c, size.X / 2, cy, _bannerTitle, 49, tc with { A = a }, Ui.Bold);
            if (_bannerSub.Length > 0) Centered(c, size.X / 2, cy + 62, _bannerSub, 26, Ui.Txt with { A = a });
            return;
        }
        // Run end: "CONTAINMENT CLEARED / SURVIVED" for 2 s after the boss banner.
        if (w.RunOutcome is RunOutcome.Cleared or RunOutcome.Survived && _outcome.Length > 0 && since < BannerSeconds + OutcomeSeconds)
        {
            float tw = Ui.Width(_outcome, 49, Ui.Bold) + 80;
            Ui.Box(c, new Rect2(size.X / 2 - tw / 2, cy - 16, tw, 80), Ui.Panel with { A = 0.85f }, null, 0, 8);
            Centered(c, size.X / 2, cy, _outcome, 49, Ui.Txt, Ui.Bold);
        }
    }

    /// <summary>What a fail costs, for Pause › THIS WAVE: the branch reward, or a boss slot's reward by its role.</summary>
    private static string? LimitConsequence(World w, WaveTypeDef type)
    {
        if (w.Run is not RunView rv) return null;
        string? lost = RewardAtStake(w, rv.WaveIndex) is string rw ? $"lose {rw}" : rv.Role != null ? $"lose the {w.Content.SlotRoleWord(rv.Role).ToLowerInvariant()} prize" : null;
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

    /// <summary>"⬡ HOLD      A ▓▓░  B ▓░░": the objective, then a letter and a meter per zone at the right (the rings on the floor show who is in).</summary>
    private static void ZoneRow(CanvasItem c, List<ObjectiveZone> zones, string name, float x, float y, float room, float lh)
    {
        float letter = Ui.Width("W", TMin, Ui.Bold) + S1, tw = MathF.Min(Ui.Width(name, TLabel, Ui.Bold), room - zones.Count * (S3 + letter + 24));
        float meter = Math.Clamp((room - tw) / zones.Count - letter - S3, 24, 84);
        Ui.TextMid(c, new Vector2(x, y), lh, name, TLabel, Ui.Txt, Ui.Bold, tw + 0.5f);
        x += room - zones.Count * (S3 + letter + meter);
        for (int i = 0; i < zones.Count; i++)
        {
            x += S3;
            Ui.TextMid(c, new Vector2(x, y), lh, ((char)('A' + i)).ToString(), TMin, Ui.Txt, Ui.Bold);
            x += letter;
            Meter(c, new Rect2(x, y + lh / 2 - 5, meter, 10), Math.Clamp(zones[i].Fill, 0f, 1f), Theme.C(UiTokens.HudZone));
            x += meter;
        }
    }

    /// <summary>Your second wind (1P, §14): the revive icon while you have it; dim and struck once it's spent.</summary>
    public static void Pip(CanvasItem c, World w, Vector2 at)
    {
        if (w.Setup.PlayerCount != 1 || w.Run == null) return;
        bool ready = w.ReviveCharges > 0;
        at += new Vector2(-1, 2);
        Ui.Draw(c, G.Revive, at, IconMin, ready ? Ui.Txt : Ui.Off);
        if (!ready) c.DrawLine(at + new Vector2(2, IconMin - 2), at + new Vector2(IconMin - 2, 2), Ui.Txt2, 2f);
    }
}
