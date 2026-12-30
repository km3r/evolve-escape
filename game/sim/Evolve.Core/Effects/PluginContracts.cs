using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Evolve.Core.Content;
using Evolve.Core.Encounters;
using Evolve.Core.Simulation;

namespace Evolve.Core.Effects;

/// <summary>
/// The contract every plug-in must meet (ADR-0003 §5), as a checker that tests run for every registered plug-in and
/// that add-on authors can run on their own. Each check returns a list of problems; empty = passes.
/// Checks: ID format; no static or mutable instance state; parameters read with unknown fields rejected; validation
/// never throws; and execution is deterministic and goes only through the context.
/// </summary>
public static class PluginContracts
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    /// <summary>Check a verb. <paramref name="sampleParamsJson"/> is a valid parameter object used to run it.</summary>
    public static IReadOnlyList<string> CheckVerb(IEffectVerb verb, string sampleParamsJson, ContentSet? content = null)
    {
        var problems = new List<string>();
        CheckId(verb.Id, "verb/", problems);
        CheckState(verb.GetType(), problems);
        CheckState(verb.ParamsType, problems, allowInstanceState: true);
        object? p = ReadParams(verb.ParamsType, sampleParamsJson, problems);
        RejectsUnknownFields(verb.ParamsType, sampleParamsJson, problems);
        if (p == null) return problems;

        try { verb.Validate(p, ParamValidation.Standalone(content, new ValidationReport())); }
        catch (Exception ex) { problems.Add($"Validate threw {ex.GetType().Name}: {ex.Message}"); }

        // Deterministic and context-only: two runs on identical contexts must make identical calls.
        string? first = null;
        for (int run = 0; run < 2; run++)
        {
            var ctx = new RecordingContext(content);
            try { verb.Execute(p, ctx); }
            catch (Exception ex)
            {
                problems.Add($"Execute threw {ex.GetType().Name}: {ex.Message}");
                return problems;
            }
            string calls = string.Join(";", ctx.Calls);
            if (first == null) first = calls;
            else if (first != calls) problems.Add($"Execute is not deterministic: '{first}' vs '{calls}'");
        }

        // A target that's gone must not throw.
        try { verb.Execute(p, new RecordingContext(content, target: -1)); }
        catch (Exception ex) { problems.Add($"Execute with no target threw {ex.GetType().Name}: {ex.Message}"); }
        return problems;
    }

    /// <summary>Check an enemy behaviour: run it 240 ticks twice against a fake world and compare every call.</summary>
    public static IReadOnlyList<string> CheckBehaviour(Enemies.IEnemyBehaviour behaviour, string sampleParamsJson, int telegraphFloor = 24)
    {
        var problems = new List<string>();
        CheckId(behaviour.Id, "behaviour/", problems);
        CheckState(behaviour.GetType(), problems);
        CheckState(behaviour.ParamsType, problems, allowInstanceState: true);
        object? p = ReadParams(behaviour.ParamsType, sampleParamsJson, problems);
        RejectsUnknownFields(behaviour.ParamsType, sampleParamsJson, problems);
        if (p == null) return problems;
        try { behaviour.Validate(p, ParamValidation.Standalone(null, new ValidationReport())); }
        catch (Exception ex) { problems.Add($"Validate threw {ex.GetType().Name}: {ex.Message}"); }
        foreach (int w in behaviour.WindupTicks(p))
            if (w < telegraphFloor) problems.Add($"sample wind-up {w} is under the {telegraphFloor}-tick floor");

        string? first = null;
        for (int run = 0; run < 2; run++)
        {
            var ctx = new RecordingEnemyContext(playerAt: 3f);
            var state = new Enemies.BehaviourState { Telegraph = -1 };
            try
            {
                for (int t = 0; t < 240; t++)
                {
                    ctx.Tick = t;
                    behaviour.Tick(p, ref state, ctx);
                }
            }
            catch (Exception ex)
            {
                problems.Add($"Tick threw {ex.GetType().Name}: {ex.Message}");
                return problems;
            }
            string calls = string.Join(";", ctx.Calls);
            if (first == null) first = calls;
            else if (first != calls) problems.Add("Tick is not deterministic for the same inputs");
            if (ctx.EarlyHits > 0) problems.Add($"{ctx.EarlyHits} attack(s) tried to land before their telegraph's impact");
        }
        try
        {
            var lonely = new RecordingEnemyContext(playerAt: null);
            var state = new Enemies.BehaviourState { Telegraph = -1 };
            for (int t = 0; t < 60; t++)
            {
                lonely.Tick = t;
                behaviour.Tick(p, ref state, lonely);
            }
        }
        catch (Exception ex) { problems.Add($"Tick with no players threw {ex.GetType().Name}: {ex.Message}"); }
        try
        {
            // The core's gate (G13 on screen, G23 tokens): with it closed, nothing may start; off screen, no death fuse.
            var closed = new RecordingEnemyContext(playerAt: 3f) { Gate = false };
            var state = new Enemies.BehaviourState { Telegraph = -1 };
            for (int t = 0; t < 240; t++)
            {
                closed.Tick = t;
                behaviour.Tick(p, ref state, closed);
            }
            if (closed.Calls.Any(c => c.Contains(" telegraph "))) problems.Add("started a telegraph while CanStartAttack / OnScreen was false (G13, G23)");
            behaviour.OnKilled(p, ref state, closed);
            if (closed.Calls.Any(c => c.Contains(" burst "))) problems.Add("started a death burst off screen (it must fizzle, G13)");
        }
        catch (Exception ex) { problems.Add($"Tick with the attack gate closed threw {ex.GetType().Name}: {ex.Message}"); }
        return problems;
    }

    private sealed class RecordingEnemyContext(float? playerAt) : Enemies.IEnemyContext
    {
        private readonly Dictionary<int, int> _impact = new();
        private Pcg32 _random = new(99, 3);
        private int _next;
        public List<string> Calls { get; } = [];
        public int EarlyHits { get; private set; }
        public ContentSet Content => throw new InvalidOperationException("this contract check runs without content");
        public int Tick { get; set; }
        public int EnemyId => 1;
        public float X => 0f;
        public float Y => 0f;
        public float Radius => 0.4f;
        public ref Pcg32 Random => ref _random;
        public (float HalfWidth, float HalfDepth) ArenaHalfSize => (20f, 13f);
        public bool TargetPlayer(out float x, out float y, out float distance)
        {
            x = playerAt ?? 0f;
            y = 0f;
            distance = playerAt ?? float.MaxValue;
            return playerAt != null;
        }
        public bool ClearShot(float x, float y) => true;
        public bool Gate { get; init; } = true;
        public bool OnScreen => Gate;
        public bool CanStartAttack => Gate;
        public void MoveAlongFlow(float speedScale = 1f) => Calls.Add($"{Tick} flow {speedScale}");
        public void MoveDirection(float dx, float dy, float speed, bool dash = false) => Calls.Add($"{Tick} move {dx:0.###} {dy:0.###} {speed}");
        public void Hold() => Calls.Add($"{Tick} hold");
        public int BeginTelegraph(TelegraphShape shape, float dirX, float dirY, float length, float width, int windupTicks, int count = 0)
        {
            int id = _next++;
            _impact[id] = Tick + Math.Max(windupTicks, 24);
            Calls.Add($"{Tick} telegraph {shape} {windupTicks}");
            return id;
        }
        public bool TelegraphReady(int telegraph) => _impact.TryGetValue(telegraph, out int at) && Tick >= at;
        public void MoveTelegraph(int telegraph, float x, float y, float dirX, float dirY) => Calls.Add($"{Tick} retarget {telegraph}");
        public void DelayedBurst(float radius, int windupTicks, float damage, DamageKind kind) => Calls.Add($"{Tick} burst {radius} {windupTicks}");
        public void DelayedBurstAt(float x, float y, float radius, int windupTicks, float damage, DamageKind kind) => Calls.Add($"{Tick} burst {radius} {windupTicks}");
        public void SetTelegraphRing(int telegraph, float radius) { }
        public void SetTelegraphSweep(int telegraph, float from, float turn, int beams = 1) { }
        public float RayLength(float dirX, float dirY, float max) => max;
        public bool NearestAlly(out float x, out float y, out float distance)
        {
            x = 1f;
            y = 1f;
            distance = 1.414f;
            return true;
        }
        public int ShieldAllies(float radius, int maxTargets, float fraction, float min, float max, int lockoutTicks, float leash, string? priorityTag, string? excludeTag)
        {
            Calls.Add($"{Tick} shield {radius} {maxTargets}");
            return 0;
        }
        public int HitPlayersInTelegraph(int telegraph, float damage, DamageKind kind, float knockback = 0f, bool targeted = true)
        {
            if (!TelegraphReady(telegraph)) EarlyHits++;
            Calls.Add($"{Tick} hit {telegraph} {damage} {kind}");
            return 0;
        }
        public void FireBullet(int telegraph, float dirX, float dirY, float speed, float damage, int lifeTicks, DamageKind kind, float radius = 0.2f)
        {
            if (!TelegraphReady(telegraph)) EarlyHits++;
            Calls.Add($"{Tick} bullet {telegraph} {dirX:0.###} {dirY:0.###} {damage}");
        }
        public void EndTelegraph(int telegraph) => Calls.Add($"{Tick} end {telegraph}");
        public void SetTelegraphPhase(int telegraph, TelegraphPhase phase) => Calls.Add($"{Tick} phase {telegraph} {phase}");
        public void Die() => Calls.Add($"{Tick} die");
        public int BossPhase => 0;
        public int PlayerCount => 1;
        public int PlayersUp => 1;
        public int HitPlayersInRing(int telegraph, float inner, float outer, float damage, DamageKind kind) { Calls.Add($"{Tick} ring {inner:0.#}-{outer:0.#}"); return 0; }
        public void SpawnAdd(string enemyId, float x, float y, int markerTicks) => Calls.Add($"{Tick} add {enemyId}");
        public int HitPlayersNearBody(int telegraph, float reach, float damage, DamageKind kind) { Calls.Add($"{Tick} body {reach:0.#}"); return 0; }
        public (float X, float Y) FreePoint(float minPlayerDistance) => (5f, 5f);
        public void AddFeature(string kind, float minX, float minY, float maxX, float maxY, int warnTicks, int liveTicks, float? damage = null) =>
            Calls.Add($"{Tick} feature {kind} {minY:0.#}-{maxY:0.#}");
        public void EndFeatures() => Calls.Add($"{Tick} end features");
    }

    /// <summary>
    /// Check a character mechanic: drive it through a scripted run (cycles, dashes, idle ticks) twice and compare its state
    /// and signals each tick; its bonuses must be finite and its move scale in 0–1.
    /// </summary>
    public static IReadOnlyList<string> CheckMechanic(Characters.ICharacterMechanic mechanic, string sampleParamsJson)
    {
        var problems = new List<string>();
        CheckId(mechanic.Id, "mechanic/", problems);
        CheckState(mechanic.GetType(), problems);
        CheckState(mechanic.ParamsType, problems, allowInstanceState: true);
        object? p = ReadParams(mechanic.ParamsType, sampleParamsJson, problems);
        RejectsUnknownFields(mechanic.ParamsType, sampleParamsJson, problems);
        if (p == null) return problems;
        try { mechanic.Validate(p, ParamValidation.Standalone(null, new ValidationReport())); }
        catch (Exception ex) { problems.Add($"Validate threw {ex.GetType().Name}: {ex.Message}"); }
        string? first = null;
        for (int run = 0; run < 2; run++)
        {
            var ctx = new RecordingMechanicContext();
            Characters.MechanicState s = Characters.MechanicState.Fresh;
            var trace = new System.Text.StringBuilder();
            try
            {
                for (int t = 0; t < 1200; t++)
                {
                    ctx.Tick = t;
                    ctx.IsDashing = t % 97 < 10;
                    if (t % 97 == 0) mechanic.OnDash(p, ref s, ctx);
                    mechanic.Tick(p, ref s, ctx);
                    if (t < 900 && !mechanic.WeaponsStopped(p, s)) mechanic.OnCycle(p, ref s, 2f + t % 3, ctx);
                    float bonus = mechanic.AttackSpeedBonus(p, s), move = mechanic.MoveSpeedScale(p, s);
                    if (!float.IsFinite(bonus)) problems.Add($"tick {t}: attack-speed bonus is not finite");
                    if (!(move >= 0f && move <= 1f)) problems.Add($"tick {t}: move scale {move} is outside 0-1");
                    Characters.MechanicView v = mechanic.View(p, s);
                    trace.Append(System.Globalization.CultureInfo.InvariantCulture, $"{t}:{v.Gauge:0.####}{(v.Active ? "A" : "")}{(v.Warning ? "W" : "")};");
                }
            }
            catch (Exception ex)
            {
                problems.Add($"Tick/OnCycle/OnDash threw {ex.GetType().Name}: {ex.Message}");
                return problems;
            }
            string all = trace + string.Join(";", ctx.Calls);
            if (first != null && first != all) problems.Add("the mechanic is not deterministic for the same inputs");
            first = all;
            if (problems.Count > 0) break;
        }
        return problems;
    }

    private sealed class RecordingMechanicContext : Characters.ICharacterMechanicContext
    {
        public List<string> Calls { get; } = [];
        public int Tick { get; set; }
        public int Slot => 0;
        public bool IsDashing { get; set; }
        public void Signal(Characters.MechanicSignal signal) => Calls.Add($"{Tick} {signal}");
    }

    /// <summary>Check a weapon delivery: fire and tick it against a fake weapon context twice and compare every call.</summary>
    public static IReadOnlyList<string> CheckDelivery(Weapons.IWeaponDelivery delivery, string sampleParamsJson)
    {
        var problems = new List<string>();
        CheckId(delivery.Id, "delivery/", problems);
        CheckState(delivery.GetType(), problems);
        CheckState(delivery.ParamsType, problems, allowInstanceState: true);
        object? p = ReadParams(delivery.ParamsType, sampleParamsJson, problems);
        RejectsUnknownFields(delivery.ParamsType, sampleParamsJson, problems);
        if (p == null) return problems;
        try { delivery.Validate(p, ParamValidation.Standalone(null, new ValidationReport())); }
        catch (Exception ex) { problems.Add($"Validate threw {ex.GetType().Name}: {ex.Message}"); }
        string? first = null;
        foreach (bool byHand in new[] { true, false, true, false })
        {
            var ctx = new RecordingWeaponContext(byHand, enemies: true);
            try
            {
                for (int t = 0; t < 120; t++)
                {
                    ctx.Tick = t;
                    delivery.Tick(p, ctx);
                    if (t % 20 == 0) delivery.Fire(p, ctx);
                }
            }
            catch (Exception ex)
            {
                problems.Add($"Fire/Tick threw {ex.GetType().Name}: {ex.Message}");
                return problems;
            }
            string calls = byHand + ":" + string.Join(";", ctx.Calls);
            if (byHand && first != null && first != calls) problems.Add("Fire/Tick are not deterministic for the same inputs");
            if (byHand) first = calls;
        }
        try
        {
            var empty = new RecordingWeaponContext(byHand: false, enemies: false);
            delivery.Tick(p, empty);
            if (delivery.Fire(p, empty) && empty.Calls.Count == 0) problems.Add("Fire reported a shot with no targets and did nothing");
        }
        catch (Exception ex) { problems.Add($"Fire with no enemies threw {ex.GetType().Name}: {ex.Message}"); }
        return problems;
    }

    private sealed class RecordingWeaponContext(bool byHand, bool enemies) : Weapons.IWeaponContext
    {
        private Pcg32 _random = new(5, 9);
        private readonly Dictionary<int, int> _memory = new();
        public List<string> Calls { get; } = [];
        public ContentSet Content => throw new InvalidOperationException("this contract check runs without content");
        public int Tick { get; set; }
        public int Owner => 0;
        public int Weapon => 0;
        public float X => 0f;
        public float Y => 0f;
        public float Range => 8f;
        public bool ByHand => byHand;
        public bool OnFallback => false;
        public int TargetEnemy => enemies ? 3 : -1;
        public bool ClearShot(float x, float y) => true;
        public float AimX => enemies || byHand ? 1f : 0f;
        public float AimY => 0f;
        public float AttackRate => 2f;
        public ref Pcg32 Random => ref _random;
        public bool NearestEnemy(float range, out int enemyId, out float x, out float y)
        {
            (enemyId, x, y) = enemies ? (3, 4f, 0f) : (-1, 0f, 0f);
            return enemies;
        }
        public (float X, float Y) EnemyPosition(int enemyId) => (4f, 0f);
        public void Cycle() => Calls.Add($"{Tick} cycle");
        public IReadOnlyList<int> NearestEnemies(float x, float y, float range, int count) => enemies ? new[] { 3, 4, 5 }[..Math.Min(3, count)] : [];
        public void Projectile(float dirX, float dirY, int pierce = 0, float fromX = float.NaN, float fromY = float.NaN) => Calls.Add($"{Tick} proj {dirX:0.##} {dirY:0.##} {pierce}");
        public float HitEnemy(int enemyId, float damageScale = 1f, int extraStatusStacks = 0, float fromX = float.NaN, float fromY = float.NaN)
        {
            Calls.Add($"{Tick} hit {enemyId} {damageScale}");
            return 1f;
        }
        public int HitLine(float dirX, float dirY, float length, float width, int maxTargets, float damageScale = 1f, float pull = 0f, float pullTo = 0f)
        {
            Calls.Add($"{Tick} line {maxTargets} {pull}");
            return 1;
        }
        public int HitCone(float dirX, float dirY, float range, float halfAngleRadians, int maxTargets, float damageScale = 1f, float knockback = 0f)
        {
            Calls.Add($"{Tick} cone {maxTargets} {knockback}");
            return 1;
        }
        public void Push(int enemyId, float distance) => Calls.Add($"{Tick} push {enemyId} {distance}");
        public int HitCircle(float x, float y, float radius, float damageScale = 1f, float coreRadius = 0f, int coreExtraStacks = 0)
        {
            Calls.Add($"{Tick} circle {radius}");
            return 1;
        }
        public void Lob(float targetX, float targetY, float speed, Weapons.LobLanding landing, string? kind = null) => Calls.Add($"{Tick} lob {targetX:0.##} {targetY:0.##}");
        public void Zone(float x, float y, float radius, float seconds, float damagePerTick, int cap, int intervalTicks = 0) => Calls.Add($"{Tick} zone {radius}");
        public void PlaceMine(float x, float y, int armTicks, float triggerRadius, float burstRadius, int cap, string? kind = null) => Calls.Add($"{Tick} mine {x:0.##}");
        public (float X, float Y) Drone(float orbitRadius, string? kind = null) => (orbitRadius, 0f);
        public bool Turret(float leash, int setUpTicks, string? kind, out float x, out float y)
        {
            (x, y) = (0f, 0f);
            return true;
        }
        public bool Leech(Weapons.LeechParams leech, float x, float y, float range)
        {
            if (enemies) Calls.Add($"{Tick} leech {x:0.##} {leech.Cap}");
            return enemies;
        }
        public void Fuse(float x, float y, int ticks, float burstRadius, string? kind = null) => Calls.Add($"{Tick} fuse {x:0.##} {ticks}");
        public void FaceTurret(float dirX, float dirY, string? kind = null) => Calls.Add($"{Tick} face {dirX:0.##} {dirY:0.##}");
        public void Marker(float x, float y) => Calls.Add($"{Tick} marker {x:0.##} {y:0.##}");
        public int LastHitTick(int key) => _memory.TryGetValue(key, out int t) ? t : int.MinValue / 2;
        public void SetLastHitTick(int key, int tick) => _memory[key] = tick;
    }

    /// <summary>Check a status logic with a valid parameter object.</summary>
    public static IReadOnlyList<string> CheckStatusLogic(IStatusLogic logic, string sampleParamsJson)
    {
        var problems = new List<string>();
        CheckId(logic.Id, "status-logic/", problems);
        CheckState(logic.GetType(), problems);
        CheckState(logic.ParamsType, problems, allowInstanceState: true);
        object? p = ReadParams(logic.ParamsType, sampleParamsJson, problems);
        RejectsUnknownFields(logic.ParamsType, sampleParamsJson, problems);
        if (p == null) return problems;

        try { logic.Validate(p, ParamValidation.Standalone(null, new ValidationReport())); }
        catch (Exception ex) { problems.Add($"Validate threw {ex.GetType().Name}: {ex.Message}"); }

        string? first = null;
        foreach (int stacks in new[] { 1, 5, 99, 1, 5, 99 })
        {
            var ctx = new RecordingStatusContext(stacks, withCause: true);
            try { logic.OnStacksAdded(p, ctx); }
            catch (Exception ex)
            {
                problems.Add($"OnStacksAdded threw {ex.GetType().Name}: {ex.Message}");
                return problems;
            }
            string calls = stacks + ":" + string.Join(";", ctx.Calls);
            if (stacks == 1 && first != null && first != calls) problems.Add($"OnStacksAdded is not deterministic: '{first}' vs '{calls}'");
            if (stacks == 1) first = calls;
        }
        try { logic.OnStacksAdded(p, new RecordingStatusContext(3, withCause: false)); }
        catch (Exception ex) { problems.Add($"OnStacksAdded without a cause threw {ex.GetType().Name}: {ex.Message}"); }
        return problems;
    }

    private sealed class RecordingStatusContext(int stacks, bool withCause) : IStatusContext
    {
        public float FreezeDurationBonus => 0.3f;
        public float OwnerStat(StatRole role) => role == StatRole.ChainJumps ? 1f : 0f;
        public List<string> Calls { get; } = [];
        public ContentSet Content => throw new InvalidOperationException("this contract check runs without content");
        public int EnemyId => 7;
        public int Status => 0;
        public int Stacks => stacks;
        public int Owner => 0;
        public EffectEvent? Cause => withCause ? new EffectEvent(Triggers.OnHit, 0, 0, 0, 7, 1f, 2f, 10f, 1f) : null;
        public bool EnemyHasTag(string tag)
        {
            Calls.Add("tag " + tag);
            return false;
        }
        public void Freeze(int ticks, int refreezeMinTicks) => Calls.Add($"freeze {ticks} {refreezeMinTicks}");
        public bool IsFrozen => false;
        public bool FreezeLockedOut => false;
        public void SetStacks(int n) => Calls.Add($"set {n}");
        public void ClearStacks() => Calls.Add("clear");
        public void ChainHit(float radius, float damage) => Calls.Add($"chain {radius} {damage}");
    }

    /// <summary>Check an objective type with a valid parameter object.</summary>
    public static IReadOnlyList<string> CheckObjective(IObjectiveType objective, string sampleParamsJson)
    {
        var problems = new List<string>();
        CheckId(objective.Id, "objective/", problems);
        CheckState(objective.GetType(), problems);
        CheckState(objective.ParamsType, problems, allowInstanceState: true);
        object? p = ReadParams(objective.ParamsType, sampleParamsJson, problems);
        RejectsUnknownFields(objective.ParamsType, sampleParamsJson, problems);
        if (p == null) return problems;

        try { objective.Validate(p, ParamValidation.Standalone(null, new ValidationReport())); }
        catch (Exception ex) { problems.Add($"Validate threw {ex.GetType().Name}: {ex.Message}"); }

        // Pure: the same context gives the same result, before and after other calls.
        ObjectiveContext[] samples =
        [
            new(0, 0, 0, 0, 1, 1),
            new(600, 10, 20, 10, 2, 2),
            new(6000, 200, 300, 5, 4, 4),
            new(1200, 5, 5, 0, 0, 3),
        ];
        try
        {
            ObjectiveResult[] a = samples.Select(c => objective.Evaluate(p, c)).ToArray();
            ObjectiveResult[] b = samples.Reverse().Select(c => objective.Evaluate(p, c)).Reverse().ToArray();
            if (!a.SequenceEqual(b)) problems.Add("Evaluate is not pure: the same context gave different results");
            if (a.Any(r => string.IsNullOrWhiteSpace(r.Text))) problems.Add("Evaluate must always return HUD text");
        }
        catch (Exception ex)
        {
            problems.Add($"Evaluate threw {ex.GetType().Name}: {ex.Message}");
        }
        return problems;
    }

    /// <summary>
    /// Check a challenge plug-in (M4 Issue 8; meta-unlocks.md §3): it evaluates a set of hand-built run results (plus
    /// <paramref name="samples"/>) with no world and no content, twice in different orders, from no state and from the state
    /// it wrote. Evaluate must be pure (same verdict, same state), never change the state it was given, and never throw;
    /// Progress must give 0 ≤ current ≤ target with target ≥ 1, and current = target after a completion.
    /// </summary>
    public static IReadOnlyList<string> CheckChallenge(Profile.IChallengeLogic challenge, string sampleParamsJson, IEnumerable<Profile.RunResult>? samples = null)
    {
        var problems = new List<string>();
        CheckId(challenge.Id, "challenge/", problems);
        CheckState(challenge.GetType(), problems);
        CheckState(challenge.ParamsType, problems, allowInstanceState: true);
        object? p = ReadParams(challenge.ParamsType, sampleParamsJson, problems);
        RejectsUnknownFields(challenge.ParamsType, sampleParamsJson, problems);
        if (p == null) return problems;
        try { challenge.Validate(p, ParamValidation.Standalone(null, new ValidationReport())); }
        catch (Exception ex) { problems.Add($"Validate threw {ex.GetType().Name}: {ex.Message}"); }

        List<Profile.RunResult> results = [.. SampleRunResults(), .. samples ?? []];
        string Run(IEnumerable<Profile.RunResult> order, System.Text.Json.Nodes.JsonObject? start)
        {
            var trace = new System.Text.StringBuilder();
            foreach (Profile.RunResult r in order)
            {
                string given = start?.ToJsonString() ?? "null";
                Profile.ChallengeEvaluation e = challenge.Evaluate(r, start, p);
                if ((start?.ToJsonString() ?? "null") != given) problems.Add("Evaluate changed the state it was given (return a new one)");
                Profile.ChallengeProgress before = challenge.Progress(start, p), after = challenge.Progress(e.State, p);
                foreach (Profile.ChallengeProgress pr in new[] { before, after })
                    if (pr.Target < 1 || pr.Current < 0 || pr.Current > pr.Target) problems.Add($"Progress {pr.Current}/{pr.Target} is outside 0..target (target >= 1)");
                if (e.Completed && after.Current != after.Target) problems.Add($"completed, but Progress says {after.Current}/{after.Target}");
                if (e.Slot < -1 || e.Slot >= SimConstants.MaxPlayers) problems.Add($"credited slot {e.Slot} is not -1..{SimConstants.MaxPlayers - 1}");
                trace.Append(System.Globalization.CultureInfo.InvariantCulture, $"{r.Seed}:{e.Completed}:{e.Slot}:{e.State?.ToJsonString()}|");
                // And again from the state it wrote: the same verdict (a run can't count twice differently).
                Profile.ChallengeEvaluation again = challenge.Evaluate(r, e.State, p);
                if (again.Completed != e.Completed) problems.Add("re-evaluating a run from its own state changed the verdict");
            }
            return trace.ToString();
        }
        try
        {
            foreach (System.Text.Json.Nodes.JsonObject? start in new System.Text.Json.Nodes.JsonObject?[] { null, new(), new() { ["zz"] = 1 } })
            {
                string a = Run(results, start);
                string b = string.Join("|", Run(Enumerable.Reverse(results), start).Split('|', StringSplitOptions.RemoveEmptyEntries).Reverse()) + "|";
                if (a != b) problems.Add("Evaluate is not pure: the same run and state gave different results");
            }
        }
        catch (Exception ex)
        {
            problems.Add($"Evaluate/Progress threw {ex.GetType().Name}: {ex.Message}");
        }
        return problems.Distinct().ToList();
    }

    /// <summary>Hand-built run results (no world): empty, abandoned, scenario-shaped, odd slots and builds.</summary>
    private static IEnumerable<Profile.RunResult> SampleRunResults()
    {
        Profile.PlayerBuild Build(int slot, string? ch, bool up, int n, params string[] sets) =>
            new(slot, ch, up, new SortedDictionary<string, int> { ["test-a"] = n, ["test-b"] = 1 }, [new Profile.WeaponRecord("weapon/x", 2)]) { ActiveSets = sets };
        Profile.RunResult R(ulong seed, RunOutcome o, params Profile.SlotRecord[] slots) => new()
        {
            Run = "run/x", Seed = seed, PlayerCount = 4, Outcome = o, Ticks = 1000, Characters = ["character/a", null, "character/b", "character/a"], Slots = slots,
        };
        yield return R(1, RunOutcome.Lost);
        yield return R(2, RunOutcome.Lost, new Profile.SlotRecord("", null, SlotResult.NotReached, -1, 0, []));
        yield return R(3, RunOutcome.Cleared, new Profile.SlotRecord("wave/a", "boss", SlotResult.Cleared, -1, 900, [Build(0, "character/a", true, 2, "test-a#2"), Build(3, null, false, 3, "test-a#2", "test-a#3")]));
        yield return R(4, RunOutcome.Survived, new Profile.SlotRecord("wave/a", "boss", SlotResult.Failed, -1, 900, [Build(1, "character/a", true, 5, "test-a#2")]));
        yield return R(5, RunOutcome.Lost, new Profile.SlotRecord("wave/a", "mini-boss", SlotResult.Cleared, 2, 900, []),
                       new Profile.SlotRecord("wave/b", null, SlotResult.Lost, -1, 10, [Build(2, "character/b", false, 1)]));
        yield return R(6, RunOutcome.Running, new Profile.SlotRecord("wave/a", "boss", SlotResult.Cleared, -1, 900, [Build(0, null, true, 0)])) with { Abandoned = true };
    }

    private static void CheckId(string id, string prefix, List<string> problems)
    {
        string name = id.StartsWith(prefix, StringComparison.Ordinal) ? id[prefix.Length..] : "";
        if (name.Length == 0 || name.Any(c => !(char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-')))
            problems.Add($"id '{id}' must look like {prefix}<kebab-case-name>");
    }

    /// <summary>Plug-ins must hold no state: no mutable static fields anywhere, no mutable instance fields on the plug-in.</summary>
    private static void CheckState(Type type, List<string> problems, bool allowInstanceState = false)
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        for (Type? t = type; t != null && t != typeof(object); t = t.BaseType)
        {
            foreach (FieldInfo f in t.GetFields(all | BindingFlags.Static))
                if (!f.IsLiteral && !f.IsInitOnly) problems.Add($"{t.Name}.{f.Name} is mutable static state");
            if (allowInstanceState) continue;
            foreach (FieldInfo f in t.GetFields(all | BindingFlags.Instance))
                if (!f.IsInitOnly) problems.Add($"{t.Name}.{f.Name} is mutable instance state (plug-ins are shared; keep state in the world)");
        }
    }

    private static object? ReadParams(Type type, string json, List<string> problems)
    {
        try
        {
            object? p = JsonSerializer.Deserialize(json, type, Json);
            if (p == null) problems.Add("sample parameters read as null");
            return p;
        }
        catch (Exception ex)
        {
            problems.Add($"sample parameters don't read: {ex.Message}");
            return null;
        }
    }

    private static void RejectsUnknownFields(Type type, string json, List<string> problems)
    {
        string withExtra = json.TrimEnd().TrimEnd('}').TrimEnd();
        withExtra += (withExtra.EndsWith('{') ? "" : ",") + "\"zzUnknownField\":1}";
        try
        {
            JsonSerializer.Deserialize(withExtra, type, Json);
            problems.Add("parameters accept unknown fields (typos would pass silently)");
        }
        catch (JsonException) { }
    }

    /// <summary>A fake world that records every call a verb makes.</summary>
    private sealed class RecordingContext(ContentSet? content, int target = 7) : IEffectContext
    {
        private Pcg32 _random = new(12345, 1);

        public List<string> Calls { get; } = [];
        public ContentSet Content => content ?? throw new InvalidOperationException("this contract check runs without content");
        public int Tick => 100;
        public EffectEvent Event { get; } = new(Triggers.OnHit, 0, 0, 0, target, 1f, 2f, 10f, 1f);
        public ref Pcg32 Random => ref _random;
        public bool LogEnabled => true;

        public float PlayerStat(int slot, string statId)
        {
            Calls.Add($"stat {slot} {statId}");
            return 1f;
        }

        public int PlayerLevel(int slot) => 3;
        public int PlayerCurrency(int slot) => 50;
        public void GrantCurrency(int slot, int amount) => Calls.Add($"currency {slot} {amount}");
        public bool BounceHit(float range, float share, int jumps = 1, float drag = 0f)
        {
            Calls.Add($"bounce {range} {share}");
            return true;
        }

        public int DamageArea(float x, float y, in AreaHit a)
        {
            Calls.Add($"area {x} {y} {a.Radius} {a.Damage} {string.Join(",", a.Tags)} {a.Status} {a.StatusStacks} {a.Knockback}");
            return 0;
        }

        public int SeekHits(int count, float radius, float share, string? statusId, int stacks)
        {
            Calls.Add($"seek {count} {radius} {share} {statusId} {stacks}");
            return 0;
        }

        public int HatchLeeches(int count, Weapons.LeechParams leech)
        {
            Calls.Add($"hatch {count} {leech.Cap}");
            return count;
        }
        public int DetonateDeployables(float radius, bool onlyArmed)
        {
            Calls.Add($"detonate {radius} {onlyArmed}");
            return 0;
        }

        public int ExtraShots(int count, float spreadDegrees, float share)
        {
            Calls.Add($"extra {count} {spreadDegrees} {share}");
            return 0;
        }

        public void SpawnZone(float x, float y, in ZoneSpawn z) =>
            Calls.Add($"zone {x} {y} {z.Key} {z.Radius} {z.Frames} {z.Damage} {z.Status} {z.Cap}");

        public void BuffPlayer(int slot, string key, Content.ModifierDef modifier, int frames, int maxStacks, float radius = 0f) =>
            Calls.Add($"buff {slot} {key} {modifier.Stat} {modifier.Value} {frames} {maxStacks}");

        public bool ApplyStatus(int enemyId, string statusId, int owner, int weapon, int stacks)
        {
            Calls.Add($"status {enemyId} {statusId} {owner} {weapon} {stacks}");
            return enemyId >= 0;
        }

        public void Raise(string trigger, int targetId, float amount) => Calls.Add($"raise {trigger} {targetId} {amount}");
        public float HealPlayer(int slot, float amount) { Calls.Add($"heal {slot} {amount}"); return amount; }
        public float HealMostHurt(int slot, float self, float ally, float radius, int rest) { Calls.Add($"mend {slot} {self} {ally} {radius}"); return self; }
        public int SpreadStatus(string? statusId, int count, float radius, int stacks) { Calls.Add($"spread {statusId} {count} {radius} {stacks}"); return 0; }
        public void PlayCue(string cueId, float value) => Calls.Add($"cue {cueId} {value}");
        public bool AddFeature(string kind, float minX, float minY, float maxX, float maxY, float radius, int warningFrames, int frames, string? handle, float? damage)
        {
            Calls.Add($"feature {kind} {minX:0.#} {minY:0.#} {maxX:0.#} {maxY:0.#} r{radius:0.#} {frames}");
            return true;
        }
        public int SetFeature(string handle, string op) { Calls.Add($"feature-set {handle} {op}"); return 0; }
        public void Log(string text) => Calls.Add("log " + text);
    }
}
