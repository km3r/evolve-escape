using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using Evolve.Core.Characters;
using Evolve.Core.Content;
using Evolve.Core.Effects;
using Evolve.Core.Encounters;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

namespace Evolve.Core.Feedback;

// M6 SFX pass (docs/audio/direction.md): which sound plays for what. Presentation only and engine-free, so the mapping,
// the fallbacks and the coverage lint are testable; the client only turns SoundPlay values into voices. Nothing here
// writes to the world: the sim and its hash never see sound.

/// <summary>One sound to play: a cue index into <see cref="SoundMap.Cues"/>, who caused it (-1 = nobody) and where.</summary>
public readonly record struct SoundPlay(int Cue, int Owner, float X = 0f, float Y = 0f);

/// <summary>A cue with its group's defaults applied.</summary>
public readonly record struct CueMix(string On, int Group, int Priority, float VolumeDb, int MaxVoices, int MinGapFrames, int PerOwnerMaxVoices,
                                     int GroupMax, bool Duckable, float PitchJitter, bool Ui, bool Silent,
                                     float RepeatDb = 0f, int RepeatPlays = 1, int RepeatRecoverFrames = 1, int RepeatGapFrames = 0);

/// <summary>The event keys (direction.md §2). A key falls back by trimming its last <c>/segment</c> until one has a cue.</summary>
public static class SoundKeys
{
    /// <summary>The base key of a sim event type; null = not mapped (a test keeps this total for every type).</summary>
    public static string? ForEvent(SimEventType t) => t switch
    {
        SimEventType.Shot => "shot",
        SimEventType.Hit => "hit",
        SimEventType.Kill => "kill",
        SimEventType.StatusTick => "statusTick",
        SimEventType.PlayerHurt => "playerHurt",
        SimEventType.PlayerOut => "playerOut",
        SimEventType.Dash => "dash",
        SimEventType.Telegraph => "telegraph",
        SimEventType.Attack => "attack",
        SimEventType.Reaction => "reaction",
        SimEventType.Mechanic => "mechanic",
        SimEventType.WaveEnd => "waveEnd",
        SimEventType.LevelUp => "levelUp",
        SimEventType.Pickup => "pickup",
        SimEventType.Fused => "fused",
        SimEventType.HealPickup => "healPickup",
        SimEventType.Fed => "fed",
        SimEventType.AimState => "aim",
        SimEventType.Trade => "trade",
        SimEventType.ChargeBuy => "chargeBuy",
        SimEventType.PlayerLeft => "playerLeft",
        SimEventType.Cue => "cue",
        SimEventType.StatusAdded => "statusAdded",
        SimEventType.DroneShot => "droneShot",
        SimEventType.Healed => "healed",
        _ => null,
    };

    public static string Camel(string name) => JsonNamingPolicy.CamelCase.ConvertName(name);
    public static string Shape(TelegraphShape s) => Camel(s.ToString());

    /// <summary>N1 Issue 23: the key of an aimed weapon's fallback (plain) shot: <c>shot/fallback/&lt;weaponId&gt;</c> → <c>shot/fallback</c>.</summary>
    public static string FallbackShot(string weaponId) => "shot/fallback/" + weaponId;

    /// <summary>
    /// N1 Issue 5: a sim cue sounds as its own ID, refined by its subject enemy when it has one:
    /// <c>cue/boss-phase/enemy/warden-unit</c> → <c>cue/boss-phase</c>.
    /// </summary>
    public static string Cue(string cueId, string? subjectEnemyId) => subjectEnemyId == null ? cueId : cueId + "/" + subjectEnemyId;

    /// <summary>N1 Issue 6: an arena feature kind's sound: <c>feature/door/warning</c>, <c>…/on</c>, <c>…/off</c> (falling back to the kind's ID).</summary>
    public static string Feature(string kindId, string change) => kindId + "/" + change;

    /// <summary>interactions.md §16.4: the ally-combo layer over a reaction's own cue, a sub-key of the reaction event's key.</summary>
    public static readonly string ReactionCombo = ForEvent(SimEventType.Reaction) + "/combo";

    /// <summary>The key one level up, or null at the top.</summary>
    public static string? Parent(string key) => key.LastIndexOf('/') is int i and > 0 ? key[..i] : null;

    /// <summary>Keys every build must map exactly (the generic sounds every fallback ends at, and the derived events).</summary>
    public static readonly string[] Fixed =
    [
        "shot", "shot/fallback", "hit", "hit/heavy", "hit/auto", "kill", "statusTick", "playerHurt", "playerOut", "dash", "telegraph", "impact", "attack",
        "reaction", "status", "frozen", "stunned",
        "waveStart", "waveEnd", "runWon", "runLost", "levelUp", "pickup", "healPickup", "fused", "fed", "aim/hand", "aim/fallback", "playerLeft", "droneShot",
        "revive", "reviveStart", "bossSpawn", "bossVulnerable",
        "feature/door/warning", "feature/door/off", "feature/door/on", "escape/exit", "feature/gas/warning", "feature/gas/on",
        "zone/appear", "zone/progress", "zone/complete", "target/marked",
        "action", "action/pick/stat", "action/pick/mutation/serum", "action/pick/mutation/implant", "action/pick/item",
        "ui/navigate", "ui/confirm", "ui/back", "ui/tab", "ui/pause", "ui/resume", "ui/denied",
    ];
}

/// <summary>The cues of <c>feedback.json</c> by key, with fallback resolution (cached) and the mix defaults applied.</summary>
public sealed class SoundMap
{
    public FeedbackDef Def { get; }
    public CueMix[] Cues { get; }
    /// <summary>Bad data the loader found (unknown group, duplicate key): the cue is skipped, the game still runs.</summary>
    public List<string> Problems { get; } = [];
    private readonly Dictionary<string, int> _exact = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _cache = new(StringComparer.Ordinal);

    public SoundMap(FeedbackDef def)
    {
        Def = def;
        var groups = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int g = 0; g < def.Groups.Length; g++)
            if (!groups.TryAdd(def.Groups[g].Id, g)) Problems.Add($"group '{def.Groups[g].Id}' is defined twice");
        Cues = new CueMix[def.Cues.Length];
        for (int c = 0; c < def.Cues.Length; c++)
        {
            CueDef cue = def.Cues[c];
            if (!groups.TryGetValue(cue.Group, out int gi))
            {
                Problems.Add($"cue '{cue.On}': unknown group '{cue.Group}' (skipped)");
                Cues[c] = new CueMix(cue.On, -1, 0, 0f, 0, 0, 0, 0, false, 0f, false, Silent: true);
                continue;
            }
            CueGroupDef g = def.Groups[gi];
            Cues[c] = new CueMix(cue.On, gi, cue.Priority ?? g.Priority, g.VolumeDb + cue.VolumeDb, cue.MaxVoices ?? g.CueMaxVoices,
                                 cue.MinGapFrames ?? g.MinGapFrames, cue.PerOwnerMaxVoices ?? g.PerOwnerMaxVoices, g.MaxVoices,
                                 cue.Duckable ?? g.Duckable, cue.PitchJitter ?? g.PitchJitter, g.Ui, cue.Silent || (cue.Synth == null && cue.File == null),
                                 cue.RepeatDb ?? g.RepeatDb, Math.Max(1, g.RepeatPlays), Math.Max(1, g.RepeatRecoverFrames), g.RepeatGapFrames);
            if (!_exact.TryAdd(cue.On, c)) Problems.Add($"two cues answer '{cue.On}' (the first wins)");
        }
    }

    /// <summary>The cue for a key (falling back up the key), or -1 when nothing answers. Silent cues count as answers.</summary>
    public int Resolve(string key)
    {
        if (_cache.TryGetValue(key, out int hit)) return hit;
        int found = -1;
        for (string? k = key; k != null && found < 0; k = SoundKeys.Parent(k))
            if (_exact.TryGetValue(k, out int c)) found = c;
        _cache[key] = found;
        return found;
    }

    /// <summary>The cue for exactly this key, or -1.</summary>
    public int Exact(string key) => _exact.TryGetValue(key, out int c) ? c : -1;

    /// <summary>Whether a resolved cue would make a sound.</summary>
    public bool Audible(int cue) => cue >= 0 && !Cues[cue].Silent;
}

/// <summary>
/// Turns a world's events and state changes into sounds, once per step (direction.md §2). Events come from
/// <see cref="World.Events"/>; the rest is derived by comparing with the last step (wave start, revives, boss phases,
/// doors, zones, status onsets, telegraph impacts). Read-only on the world.
/// </summary>
public sealed class SoundWatch
{
    private readonly SoundMap _map;
    private readonly ContentSet _c;
    private readonly int[] _shot, _shotFallback, _kill, _tele, _impact, _reaction, _status, _bossSpawn, _bossVuln, _cue, _cueBySubject;
    private readonly bool[] _aimed;
    private readonly int _hit, _hitHeavy, _hitAuto, _statusTick, _hurt, _out, _dash, _attack, _pickup, _heal, _levelUp, _fused, _fed,
        _aimHand, _aimFallback, _waveEnd, _runWon, _runLost, _left, _frozen, _stunned, _revive, _reviveStart,
        _exit, _zoneAppear, _zoneProgress, _zoneDone, _marked, _denied, _combo;
    private readonly int[] _mechanic, _trade, _charge;
    private const int Shapes = 4, FrozenBit = 62, StunBit = 63;
    /// <summary>A Shot event's amount for an aimed weapon on fallback (World.FireWeapon: 0 auto, 1 by hand, 2 fallback).</summary>
    private const float ShotFallbackKind = 2f;

    private struct Track { public int Def; public long Mask; public int Seen; }
    private readonly Dictionary<int, Track> _enemies = [];
    private readonly Dictionary<int, (int Cue, int Impact, float X, float Y, bool Fired, int Seen)> _teles = [];
    private readonly List<int> _drop = [];
    private readonly bool[] _wasOut = new bool[SimConstants.MaxPlayers], _wasChannelling = new bool[SimConstants.MaxPlayers], _wasExited = new bool[SimConstants.MaxPlayers];
    private readonly List<float> _fills = [];
    private int _waveSig = -1, _bossId = -1, _markedCount;
    /// <summary>Per arena feature kind (N1 Issue 6): its warning / on / off sounds and last step's on and warned counts.</summary>
    private readonly int[] _featureWarn, _featureOn, _featureOff, _featureSolid, _featureWarned;
    private bool _bossWasVuln, _lost, _primed;

    public SoundWatch(SoundMap map, ContentSet content)
    {
        _map = map;
        _c = content;
        int R(string k) => map.Resolve(k);
        _shot = [.. content.WeaponList.Select(w => R("shot/" + w.Id))];
        _aimed = [.. content.WeaponList.Select(w => Array.IndexOf(w.Tags, EngineTags.ModeAimed) >= 0)];
        // N1 Issue 23: an aimed weapon's fallback shot is its own key, trimming to the generic thin shot/fallback.
        _shotFallback = [.. content.WeaponList.Select(w => R(SoundKeys.FallbackShot(w.Id)))];
        // A variant (Q-239) sounds like the enemy whose place it takes, unless it has a cue of its own.
        string Voice(string kind, int e) => map.Exact($"{kind}/{content.EnemyList[e].Id}") >= 0 ? content.EnemyList[e].Id : content.EnemyList[content.BaseOf(e)].Id;
        _kill = [.. content.EnemyList.Select((_, e) => R("kill/" + Voice("kill", e)))];
        _tele = new int[content.EnemyList.Count * Shapes];
        _impact = new int[content.EnemyList.Count * Shapes];
        for (int e = 0; e < content.EnemyList.Count; e++)
            for (int s = 0; s < Shapes; s++)
            {
                string shape = SoundKeys.Shape((TelegraphShape)s);
                _tele[e * Shapes + s] = R($"telegraph/{Voice("telegraph", e)}/{shape}");
                _impact[e * Shapes + s] = R($"impact/{Voice("impact", e)}/{shape}");
            }
        _bossSpawn = [.. content.EnemyList.Select(e => R("bossSpawn/" + e.Id))];
        // N1 Issue 5: cues by ID, and by ID + subject enemy type (cue × enemy; both lists are small).
        _cue = [.. content.Cues.Select(c => R(c.Id))];
        _cueBySubject = new int[content.Cues.Count * content.EnemyList.Count];
        for (int c = 0; c < content.Cues.Count; c++)
            for (int e = 0; e < content.EnemyList.Count; e++)
                _cueBySubject[c * content.EnemyList.Count + e] = R(SoundKeys.Cue(content.Cues[c].Id, content.EnemyList[e].Id));
        _bossVuln = [.. content.EnemyList.Select(e => R("bossVulnerable/" + e.Id))];
        _reaction = [.. content.Reactions.Select(r => R(r.Id))];
        _status = [.. content.Statuses.Select(s => R(s.Id))];
        _mechanic = [.. Enum.GetNames<MechanicSignal>().Select(n => R("mechanic/" + SoundKeys.Camel(n)))];
        _trade = [.. Enum.GetNames<TradeEvent>().Select(n => R("trade/" + SoundKeys.Camel(n)))];
        _charge = [.. Enum.GetNames<TradeEvent>().Select(n => R("chargeBuy/" + SoundKeys.Camel(n)))];
        (_hit, _hitHeavy, _hitAuto, _statusTick, _hurt, _out, _dash, _attack) = (R("hit"), R("hit/heavy"), R("hit/auto"), R("statusTick"), R("playerHurt"), R("playerOut"), R("dash"), R("attack"));
        (_pickup, _heal, _levelUp, _fused, _fed, _aimHand, _aimFallback) = (R("pickup"), R("healPickup"), R("levelUp"), R("fused"), R("fed"), R("aim/hand"), R("aim/fallback"));
        (_waveEnd, _runWon, _runLost, _left, _frozen, _stunned, _revive, _reviveStart) = (R("waveEnd"), R("runWon"), R("runLost"), R("playerLeft"), R("frozen"), R("stunned"), R("revive"), R("reviveStart"));
        _exit = R("escape/exit");
        _combo = R(SoundKeys.ReactionCombo); // §16.4: the ally-combo layer over a reaction's own cue
        // N1 Issue 6: arena features sound by kind: <kind>/warning (more warned), <kind>/on and <kind>/off (more or fewer on).
        _featureWarn = [.. content.FeatureKinds.Select(k => R(SoundKeys.Feature(k.Id, "warning")))];
        _featureOn = [.. content.FeatureKinds.Select(k => R(SoundKeys.Feature(k.Id, "on")))];
        _featureOff = [.. content.FeatureKinds.Select(k => R(SoundKeys.Feature(k.Id, "off")))];
        _featureSolid = new int[content.FeatureKinds.Count];
        _featureWarned = new int[content.FeatureKinds.Count];
        (_zoneAppear, _zoneProgress, _zoneDone, _marked, _denied) = (R("zone/appear"), R("zone/progress"), R("zone/complete"), R("target/marked"), R("ui/denied"));
    }

    /// <summary>Call after every sim step.</summary>
    public void Step(World w, List<SoundPlay> output)
    {
        TrackEnemies(w, output);
        Events(w, 0, output);
        TrackTelegraphs(w, output);
        TrackState(w, output);
        _primed = true;
    }

    /// <summary>Sounds for the world's events from <paramref name="from"/> on (break actions add events between steps).</summary>
    public void Events(World w, int from, List<SoundPlay> output)
    {
        IReadOnlyList<SimEvent> events = w.Events;
        for (int i = from; i < events.Count; i++)
        {
            SimEvent e = events[i];
            int cue = e.Type switch
            {
                SimEventType.Shot when e.Weapon >= 0 && e.Weapon < _shot.Length && _aimed[e.Weapon] && e.Amount == ShotFallbackKind => _shotFallback[e.Weapon],
                SimEventType.Shot => e.Weapon >= 0 && e.Weapon < _shot.Length ? _shot[e.Weapon] : _map.Resolve("shot"),
                SimEventType.Hit when e.Amount <= 0f => -1,
                // You hear what you aim: a weapon that fires itself lands under its own key (feedback.json keeps that one silent).
                SimEventType.Hit when e.Weapon < 0 || e.Weapon >= _aimed.Length || !_aimed[e.Weapon] || (e.Flags & SimEventFlags.ByHand) == 0 => _hitAuto,
                SimEventType.Hit => e.Amount >= _map.Def.HitStop.HeavyHitDamage ? _hitHeavy : _hit,
                SimEventType.Kill => _enemies.TryGetValue(e.EntityId, out Track k) ? _kill[k.Def] : _map.Resolve("kill"),
                SimEventType.StatusTick => _statusTick,
                SimEventType.PlayerHurt => e.Amount > 0f ? _hurt : -1,
                SimEventType.PlayerOut => _out,
                SimEventType.Dash => _dash,
                SimEventType.Telegraph => TelegraphStart(w, e),
                SimEventType.Attack => _attack,
                SimEventType.Reaction => (int)e.Amount is int r && r >= 0 && r < _reaction.Length ? _reaction[r] : _map.Resolve("reaction"),
                SimEventType.Mechanic => (int)e.Amount is int m && m >= 0 && m < _mechanic.Length ? _mechanic[m] : _map.Resolve("mechanic"),
                SimEventType.WaveEnd => e.Amount >= 1f ? _runWon : _waveEnd,
                SimEventType.LevelUp => _levelUp,
                SimEventType.Pickup => _pickup,
                SimEventType.Fused => _fused,
                SimEventType.HealPickup => _heal,
                SimEventType.Fed => _fed,
                SimEventType.AimState => e.Amount >= 1f ? _aimHand : _aimFallback,
                SimEventType.Trade => e.Flags >= 0 && e.Flags < _trade.Length ? _trade[e.Flags] : _map.Resolve("trade"),
                SimEventType.ChargeBuy => e.Flags >= 0 && e.Flags < _charge.Length ? _charge[e.Flags] : _map.Resolve("chargeBuy"),
                SimEventType.PlayerLeft => _left,
                SimEventType.Cue => CueSound(e),
                _ => SoundKeys.ForEvent(e.Type) is string key ? _map.Resolve(key) : -1,
            };
            Add(output, cue, e.Owner, e.X, e.Y);
            // interactions.md §16.4: a reaction that used an ally's stacks adds the short combo layer (its minGap throttles it).
            if (e.Type == SimEventType.Reaction && e.Owner >= 0 && (e.Flags & ~(1 << e.Owner)) != 0) Add(output, _combo, e.Owner, e.X, e.Y);
        }
    }

    /// <summary>A cue event's sound: its ID refined by the subject's enemy type (when the subject is a known enemy).</summary>
    private int CueSound(in SimEvent e)
    {
        if (e.Flags < 0 || e.Flags >= _cue.Length) return _map.Resolve("cue");
        if (e.EntityId >= 0 && _enemies.TryGetValue(e.EntityId, out Track t)) return _cueBySubject[e.Flags * _c.EnemyList.Count + t.Def];
        return _cue[e.Flags];
    }

    /// <summary>The key a break action would sound as, read before it runs (a pick's kind is gone after).</summary>
    public string ActionKey(World w, in BreakCommand c)
    {
        if (c.Action != "action/pick" || w.CurrentOffer(c.Slot) is not PickOffer offer) return c.Action;
        string kind = SoundKeys.Camel(offer.Kind.ToString());
        if (offer.Kind == PickKind.Mutation && c.Index >= 0 && c.Index < offer.Cards.Count && _c.HasMutation(offer.Cards[c.Index].Id))
            return $"action/pick/mutation/{SoundKeys.Camel(_c.Mutation(offer.Cards[c.Index].Id).Kind.ToString())}";
        return "action/pick/" + kind;
    }

    /// <summary>
    /// After a break action: a refusal buzzes; an action that raised sim events sounds through them (a fusion, a trade);
    /// anything else plays its own key. Returns whether anything played.
    /// </summary>
    public bool Action(World w, string key, bool ok, int slot, int eventsBefore, List<SoundPlay> output)
    {
        int n = output.Count;
        if (!ok) Add(output, _denied, slot, 0f, 0f);
        else
        {
            Events(w, eventsBefore, output);
            if (output.Count == n) Add(output, _map.Resolve(key), slot, 0f, 0f);
        }
        return output.Count > n;
    }

    private void Add(List<SoundPlay> output, int cue, int owner, float x, float y)
    {
        if (_map.Audible(cue)) output.Add(new SoundPlay(cue, owner, x, y));
    }

    private void TrackEnemies(World w, List<SoundPlay> output)
    {
        int tick = w.Tick;
        int statuses = Math.Min(_c.Statuses.Count, FrozenBit);
        ReadOnlySpan<EnemyState> enemies = w.Enemies;
        for (int i = 0; i < enemies.Length; i++)
        {
            ref readonly EnemyState e = ref enemies[i];
            if (e.Dead) continue;
            long mask = 0;
            if (e.Statuses != null)
                for (int s = 0; s < statuses; s++)
                    if (e.Statuses[s] is StatusSlot slot && (slot.RemainingTicks > 0 || slot.Stacks.Count > 0)) mask |= 1L << s;
            if (e.FrozenTicks > 0) mask |= 1L << FrozenBit;
            if (e.StunTicks > 0) mask |= 1L << StunBit;
            ref Track t = ref CollectionsMarshal.GetValueRefOrAddDefault(_enemies, e.Id, out bool known);
            long fresh = known ? mask & ~t.Mask : 0; // a new enemy's statuses aren't onsets
            if (fresh != 0)
            {
                for (int s = 0; s < statuses; s++) if ((fresh & (1L << s)) != 0) Add(output, _status[s], -1, e.X, e.Y);
                if ((fresh & (1L << FrozenBit)) != 0) Add(output, _frozen, -1, e.X, e.Y);
                if ((fresh & (1L << StunBit)) != 0) Add(output, _stunned, -1, e.X, e.Y);
            }
            t.Def = e.Def;
            t.Mask = mask;
            t.Seen = tick;
        }
        if (tick % 60 != 0) return;
        _drop.Clear();
        foreach ((int id, Track t) in _enemies) if (tick - t.Seen > 60) _drop.Add(id); // kills a step late still find their type
        foreach (int id in _drop) _enemies.Remove(id);
    }

    private int TelegraphStart(World w, in SimEvent e)
    {
        int def = _enemies.TryGetValue(e.EntityId, out Track k) ? k.Def : -1;
        TelegraphShape shape = TelegraphShape.Circle;
        foreach (ref readonly TelegraphState t in w.Telegraphs)
        {
            if (t.StartTick != w.Tick || _teles.ContainsKey(t.Id) || (t.EnemyId != e.EntityId && t.EnemyId != -1)) continue;
            shape = t.Shape;
            int impact = def >= 0 ? _impact[def * Shapes + (int)shape] : -1;
            if (_map.Audible(impact)) _teles[t.Id] = (impact, t.ImpactTick, t.X, t.Y, false, w.Tick);
            break;
        }
        return def >= 0 ? _tele[def * Shapes + (int)shape] : _map.Resolve("telegraph");
    }

    private void TrackTelegraphs(World w, List<SoundPlay> output)
    {
        if (_teles.Count == 0) return;
        foreach (ref readonly TelegraphState t in w.Telegraphs)
        {
            if (!_teles.TryGetValue(t.Id, out var tr)) continue;
            if (!tr.Fired && w.Tick >= tr.Impact) { Add(output, tr.Cue, -1, tr.X, tr.Y); tr.Fired = true; }
            tr.Seen = w.Tick;
            _teles[t.Id] = tr;
        }
        _drop.Clear();
        foreach ((int id, var tr) in _teles)
        {
            if (tr.Seen == w.Tick) continue;
            if (!tr.Fired && w.Tick >= tr.Impact - 1) Add(output, tr.Cue, -1, tr.X, tr.Y); // removed on its impact tick
            _drop.Add(id); // gone: landed, or its attacker died first (no impact then)
        }
        foreach (int id in _drop) _teles.Remove(id);
    }

    private void TrackState(World w, List<SoundPlay> output)
    {
        // Wave start: a new wave index in the Wave phase (or a run-less scene's first step).
        int sig = w.Run is RunView run ? (run.Phase == RunPhase.Wave ? run.WaveIndex : -1) : (w.Wave != null ? 0 : -1);
        bool started = sig >= 0 && sig != _waveSig;
        _waveSig = sig;
        if (started && w.Wave is WaveView wave) Add(output, _map.Resolve("waveStart/" + wave.Type), -1, 0f, 0f);

        bool lost = w.RunOutcome == RunOutcome.Lost;
        if (lost && !_lost && _primed) Add(output, _runLost, -1, 0f, 0f);
        _lost = lost;

        bool inWave = w.Run is not RunView rv || rv.Phase == RunPhase.Wave; // the break's reset is no revive
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            bool active = w.IsActive(p), isOut = active && w.IsOut(p), channelling = active && !isOut && w.RevivingMarker(p) >= 0, exited = active && w.IsExited(p);
            (float px, float py) = active ? w.Position(p) : (0f, 0f);
            if (_primed && inWave && !started && _wasOut[p] && !isOut && active) Add(output, _revive, p, px, py);
            if (_primed && channelling && !_wasChannelling[p]) Add(output, _reviveStart, p, px, py); // someone stepped onto a marker
            if (_primed && exited && !_wasExited[p]) Add(output, _exit, p, px, py);
            (_wasOut[p], _wasChannelling[p], _wasExited[p]) = (isOut, channelling, exited);
        }

        if (w.BossBar is BossBarView boss)
        {
            int def = _enemies.TryGetValue(boss.EnemyId, out Track bt) ? bt.Def : -1;
            if (boss.EnemyId != _bossId) { if (def >= 0 && !(_bossId >= 0 && w.InBossGroup(boss.EnemyId))) Add(output, _bossSpawn[def], -1, 0f, 0f); } // a linked fight announces itself once
            // A phase start is the cue/boss-phase event (N1 Issue 5), sounded in Events.
            if (boss.Vulnerable && !_bossWasVuln && boss.EnemyId == _bossId && def >= 0) Add(output, _bossVuln[def], -1, 0f, 0f);
            (_bossId, _bossWasVuln) = (boss.EnemyId, boss.Vulnerable);
        }
        else (_bossId, _bossWasVuln) = (-1, false);

        // Objectives: compare counts with the last step (skipped on the wave's first step, when they're set up).
        int marked = w.MarkedTargets.Count;
        Span<int> solid = stackalloc int[_featureSolid.Length], warned = stackalloc int[_featureSolid.Length];
        foreach (ArenaFeature f in w.Features)
        {
            if (f.Kind < 0 || f.Kind >= solid.Length) continue;
            if (f.Solid) solid[f.Kind]++;
            if (f.Warned) warned[f.Kind]++;
        }
        if (_primed && !started)
        {
            for (int k = 0; k < solid.Length; k++)
            {
                if (warned[k] > _featureWarned[k]) Add(output, _featureWarn[k], -1, 0f, 0f);
                if (solid[k] < _featureSolid[k]) Add(output, _featureOff[k], -1, 0f, 0f);
                else if (solid[k] > _featureSolid[k]) Add(output, _featureOn[k], -1, 0f, 0f);
            }
            if (marked > _markedCount) Add(output, _marked, -1, 0f, 0f);
        }
        solid.CopyTo(_featureSolid);
        warned.CopyTo(_featureWarned);
        _markedCount = marked;

        IReadOnlyList<ObjectiveZone> zones = w.ObjectiveZones;
        for (int z = 0; z < zones.Count; z++)
        {
            ObjectiveZone zone = zones[z];
            float fill = Math.Clamp(zone.Fill, 0f, 1f);
            if (z >= _fills.Count)
            {
                _fills.Add(fill);
                if (_primed && zone.Goal) Add(output, _zoneAppear, -1, zone.X, zone.Y);
                continue;
            }
            float was = _fills[z];
            _fills[z] = fill;
            if (!zone.Goal || !_primed || started) continue;
            if (fill >= 0.999f && was < 0.999f) Add(output, _zoneDone, -1, zone.X, zone.Y);
            else if ((int)(fill * 4f) > (int)(was * 4f)) Add(output, _zoneProgress, -1, zone.X, zone.Y);
        }
        if (_fills.Count > zones.Count) _fills.RemoveRange(zones.Count, _fills.Count - zones.Count);
    }
}

/// <summary>The coverage lint (direction.md §6): which events have no sound, which use only the generic one, which cues answer nothing.</summary>
public static class SoundCoverage
{
    /// <summary>Every key the game can ask for, and whether it needs its own cue (true) or may fall back (false).</summary>
    public static List<(string Key, bool Own)> Required(ContentSet c)
    {
        var list = new List<(string, bool)>();
        foreach (string k in SoundKeys.Fixed) list.Add((k, true));
        list.Add((SoundKeys.ReactionCombo, true));
        foreach (string n in Enum.GetNames<MechanicSignal>()) list.Add(("mechanic/" + SoundKeys.Camel(n), true));
        foreach (string n in Enum.GetNames<TradeEvent>()) { list.Add(("trade/" + SoundKeys.Camel(n), true)); list.Add(("chargeBuy/" + SoundKeys.Camel(n), true)); }
        foreach (SimCueDef cue in c.Cues) list.Add((cue.Id, true)); // N1 Issue 5: every sim cue answers (a silent cue on purpose counts)
        foreach (WeaponDef w in c.WeaponList)
        {
            list.Add(("shot/" + w.Id, true));
            if (Array.IndexOf(w.Tags, EngineTags.ModeAimed) >= 0) list.Add((SoundKeys.FallbackShot(w.Id), false)); // may trim to shot/fallback
        }
        foreach (ReactionDef r in c.Reactions) list.Add((r.Id, true));
        foreach (StatusDef s in c.Statuses) list.Add((s.Id, true));
        foreach (EnemyDef e in c.EnemyList)
        {
            list.Add(("telegraph/" + e.Id, false));
            list.Add(("kill/" + e.Id, false));
            if (e.Boss == null) continue;
            foreach (string k in new[] { "telegraph", "impact", "kill", "bossSpawn", "bossVulnerable" }) list.Add(($"{k}/{e.Id}", true));
            list.Add((SoundKeys.Cue(EngineCues.BossPhase, e.Id), true)); // each boss's phase alarm
        }
        foreach (WaveTypeDef t in c.WaveTypes) list.Add(("waveStart/" + t.Id, false));
        foreach (IBreakAction a in c.Plugins.BreakActions) list.Add((a.Id, false));
        // An event's base key, unless it is only a family name its sub-keys refine (mechanic/*, aim/*, trade/*).
        foreach (SimEventType t in Enum.GetValues<SimEventType>())
            if (SoundKeys.ForEvent(t) is string k && !list.Any(r => r.Item1 == k || r.Item1.StartsWith(k + "/", StringComparison.Ordinal))) list.Add((k, false));
        return list;
    }

    /// <summary>Problems as text: errors (nothing answers) first, then warnings (generic only, unreachable cues, bad data).</summary>
    public static (List<string> Errors, List<string> Warnings) Check(SoundMap map, ContentSet c)
    {
        var errors = new List<string>();
        var warnings = new List<string>(map.Problems);
        List<(string Key, bool Own)> required = Required(c);
        foreach ((string key, bool own) in required)
        {
            int cue = map.Resolve(key);
            if (cue < 0) errors.Add($"no sound for '{key}' (it plays nothing)");
            else if (own && map.Exact(key) < 0) warnings.Add($"'{key}' has no cue of its own (plays '{map.Cues[cue].On}')");
        }
        // A cue whose key no event can reach is a typo or dead content (e.g. "shot/weapon/railgn").
        var reachable = new HashSet<string>(StringComparer.Ordinal);
        foreach ((string key, _) in required)
        {
            for (string? k = key; k != null; k = SoundKeys.Parent(k)) reachable.Add(k);
            if (key.StartsWith("telegraph/enemy/", StringComparison.Ordinal) || key.StartsWith("impact/enemy/", StringComparison.Ordinal))
                foreach (TelegraphShape s in Enum.GetValues<TelegraphShape>()) reachable.Add($"{key}/{SoundKeys.Shape(s)}");
        }
        foreach (EnemyDef e in c.EnemyList)
        {
            foreach (SimCueDef cue in c.Cues) reachable.Add(SoundKeys.Cue(cue.Id, e.Id)); // any cue may name an enemy subject
            reachable.Add($"impact/{e.Id}");
            foreach (TelegraphShape s in Enum.GetValues<TelegraphShape>()) reachable.Add($"impact/{e.Id}/{SoundKeys.Shape(s)}");
        }
        foreach (FeatureKindDef f in c.FeatureKinds)
            foreach (string change in (string[])["warning", "on", "off"]) reachable.Add(SoundKeys.Feature(f.Id, change));
        foreach (CueMix m in map.Cues)
            if (!reachable.Contains(m.On)) warnings.Add($"cue '{m.On}' answers no event (typo or removed content?)");
        return (errors, warnings);
    }
}
