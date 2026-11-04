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
        public bool NearestPlayer(out float x, out float y, out float distance)
        {
            x = playerAt ?? 0f;
            y = 0f;
            distance = playerAt ?? float.MaxValue;
            return playerAt != null;
        }
        public bool ClearShot(float x, float y) => true;
        public void MoveAlongFlow(float speedScale = 1f) => Calls.Add($"{Tick} flow {speedScale}");
        public void MoveDirection(float dx, float dy, float speed) => Calls.Add($"{Tick} move {dx:0.###} {dy:0.###} {speed}");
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
        public int HitPlayersInTelegraph(int telegraph, float damage, DamageKind kind, float knockback = 0f)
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
        public void Die() => Calls.Add($"{Tick} die");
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

        public bool ApplyStatus(int enemyId, string statusId, int owner, int weapon, int stacks)
        {
            Calls.Add($"status {enemyId} {statusId} {owner} {weapon} {stacks}");
            return enemyId >= 0;
        }

        public void Raise(string trigger, int targetId, float amount) => Calls.Add($"raise {trigger} {targetId} {amount}");
        public void Log(string text) => Calls.Add("log " + text);
    }
}
