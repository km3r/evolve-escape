using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Evolve.Core.Effects;
using Evolve.Core.Encounters.Patterns;
using Evolve.Core.Simulation;

namespace Evolve.Core.Content;

/// <summary>Boss patterns (ADR-0004 §2–§4 and §9, N1 Issue 8): the <c>boss</c> block's attacks, fragments and phase fields, compiled and validated.</summary>
public static partial class ContentLoader
{
    private static readonly string[] StepKinds = ["telegraph", "use", "do", "wait", "repeat", "ref"];

    private sealed record TelegraphStepDef
    {
        public required string Shape { get; init; }
        public string Aim { get; init; } = "target";
        public JsonElement Length { get; init; }
        public float Width { get; init; }
        public int Count { get; init; }
        public required Adaptive WindupFrames { get; init; }
        public StrikeDef? Strike { get; init; }
        public bool Async { get; init; }
    }

    private sealed record StrikeDef
    {
        public string Mode { get; init; } = "once";
        public float Damage { get; init; }
        public float Start { get; init; }
        public float Speed { get; init; }
        public float Max { get; init; }
        public float Band { get; init; } = 1f;
        /// <summary>Frames after impact before the first strike tick (as coded for the Lockdown AI's purge ring).</summary>
        public int DelayFrames { get; init; }
    }

    private sealed record WaitStepDef
    {
        public required Adaptive Frames { get; init; }
        public string Move { get; init; } = "hold";
    }

    private sealed record RepeatStepDef
    {
        public required Adaptive Times { get; init; }
        public required JsonElement[] Steps { get; init; }
    }

    /// <summary>The ID of every channel in <c>registries/channels.json</c>, by ID.</summary>
    private static List<ChannelDef> BuildChannels(SortedDictionary<string, (ChannelDef Def, string File)> defs, ValidationReport report)
    {
        // The engine's channels (ADR-0004 §4) no pack defines are built in with today's rows (a warning), so an older pack
        // set such as the frozen m6 fixture still loads its migrated bosses.
        foreach (ChannelDef builtIn in EngineChannels)
            if (!defs.ContainsKey(builtIn.Id))
            {
                report.Warn("registries/channels.json", builtIn.Id, $"the core uses {builtIn.Id}, but no pack defines it (built in)");
                defs[builtIn.Id] = (builtIn, "(built in)");
            }
        foreach ((string id, (ChannelDef def, string file)) in defs)
            if (def.Role is not (null or "immune" or "damage-taken" or "phase" or "breather"))
                report.Error(file, $"channels[{id}].role", "immune | damage-taken | phase | breather, or none");
        return [.. defs.Values.Select(d => d.Def)];
    }

    /// <summary>The engine's boss channels (ADR-0004 §4), as base's <c>registries/channels.json</c> defines them.</summary>
    public static readonly ChannelDef[] EngineChannels =
    [
        new() { Id = "channel/shell", Role = "immune", Display = "Shell" },
        new() { Id = "channel/vuln", Role = "damage-taken", Display = "Vulnerable" },
        new() { Id = "channel/jammed", Display = "Jammed (pose)" },
        new() { Id = "channel/window-left", Display = "Window left (s)" },
        new() { Id = "channel/sync-need", Display = "Sync need" },
        new() { Id = "channel/sync-armed", Display = "Sync armed" },
        new() { Id = "channel/phase", Role = "phase", Display = "Phase" },
        new() { Id = "channel/breather", Role = "breather", Display = "Breather" },
    ];

    /// <summary>Per enemy: its pattern, or null (a boss with no <c>attacks</c>, or not a boss).</summary>
    private static CompiledPattern? CompilePattern(EnemyDef e, string file, EffectCompileContext ctx, CombatRulesDef combat, IReadOnlyList<ChannelDef> channels)
    {
        if (e.Boss is not BossDef boss || boss.Attacks == null) return null;
        return new PatternCompiler(e, boss, file, ctx, combat, channels).Compile();
    }

    private sealed class PatternCompiler(EnemyDef enemy, BossDef boss, string file, EffectCompileContext ctx, CombatRulesDef combat, IReadOnlyList<ChannelDef> registry)
    {
        private readonly List<PatternStep[]> _lists = [];
        private readonly List<string> _pending = [];
        private readonly Dictionary<string, int> _clocks = new(StringComparer.Ordinal);
        private readonly Stack<string> _refs = new();
        private string[] _channels = [];
        private ValidationReport Report => ctx.Report;

        public CompiledPattern? Compile()
        {
            int before = Report.ErrorCount;
            if (enemy.Behaviours.Length > 0) Report.Error(file, "behaviours", "a patterned boss (boss.attacks) is played by its pattern; remove behaviours");
            CheckChannels();
            CheckAdaptiveLengths();
            string[] names = [.. boss.Attacks!.Keys.OrderBy(k => k, StringComparer.Ordinal)];
            var attackLists = new int[names.Length];
            for (int a = 0; a < names.Length; a++)
                attackLists[a] = CompileList(boss.Attacks[names[a]].Steps, $"boss.attacks.{names[a]}.steps");
            var phases = new PatternPhase[boss.Phases.Length];
            for (int i = 0; i < boss.Phases.Length; i++) phases[i] = CompilePhase(boss.Phases[i], i, names);
            if (boss.Fragments != null)
                foreach (string f in boss.Fragments.Keys)
                    if (!_used.Contains(f)) Report.Warn(file, $"boss.fragments.{f}", "never used by a ref");
            if (_clocks.Count > PatternLimits.MaxClocks) Report.Error(file, "boss.phases", $"at most {PatternLimits.MaxClocks} clocks");
            if (boss.InterruptGapFrames is < 0) Report.Error(file, "boss.interruptGapFrames", "must be >= 0");
            int leave = boss.Leave == null ? -1 : Array.IndexOf(names, boss.Leave);
            if (boss.Leave != null && leave < 0) Report.Error(file, "boss.leave", $"'{boss.Leave}' is not one of boss.attacks");
            DirectorEntry[] director = CompileDirector();
            if (Report.ErrorCount != before) return null;
            return new CompiledPattern
            {
                Lists = [.. _lists], AttackNames = names, AttackLists = attackLists, Big = [.. names.Select(n => boss.Attacks[n].Big)], Phases = phases, Channels = _channels,
                ChannelDefs = [.. _channels.Select(c => registry.First(r => r.Id == c))], PendingEvents = [.. _pending], ClockCount = _clocks.Count,
                InterruptGapFrames = boss.InterruptGapFrames ?? PatternRunner.InterruptGap, Director = director, Leave = leave,
            };
        }

        private readonly HashSet<string> _used = new(StringComparer.Ordinal);

        /// <summary>The director (ADR-0004 §7): director pieces in list order; their <c>on</c> branches hold instant steps only.</summary>
        private DirectorEntry[] CompileDirector()
        {
            if (boss.Director.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null) return [];
            if (boss.Director.ValueKind != JsonValueKind.Array) { Report.Error(file, "boss.director", "a list of { \"use\": \"piece/…\", \"params\": {…}, \"on\": {…} }"); return []; }
            var entries = new List<DirectorEntry>();
            int i = 0;
            foreach (JsonElement el in boss.Director.EnumerateArray())
            {
                string field = $"boss.director[{i++}]";
                if (el.ValueKind != JsonValueKind.Object || !el.TryGetProperty("use", out JsonElement useEl) || useEl.ValueKind != JsonValueKind.String)
                {
                    Report.Error(file, field, "a director entry is { \"use\": \"piece/…\", \"params\": {…}, \"on\": {…} }");
                    continue;
                }
                foreach (JsonProperty prop in el.EnumerateObject())
                    if (prop.Name is not ("use" or "params" or "on" or "notes" or "fromDifficulty")) Report.Error(file, $"{field}.{prop.Name}", "unknown field (use, params, on, fromDifficulty, notes)");
                string? from = el.TryGetProperty("fromDifficulty", out JsonElement fd) ? fd.GetString() : null;
                CheckStep(from, $"{field}.fromDifficulty");
                string id = useEl.GetString() ?? "";
                if (!ctx.Plugins.TryGetDirectorPiece(id, out IDirectorPiece piece))
                {
                    string hint = ctx.Plugins.TryGetPiece(id, out _) ? $" ({id} is an attack piece: use it in boss.attacks)" : "";
                    Report.Error(file, $"{field}.use", $"unknown director piece '{id}'{hint} (known: {string.Join(", ", ctx.Plugins.DirectorPieces.Select(p => p.Id))})");
                    continue;
                }
                JsonElement pe = el.TryGetProperty("params", out JsonElement x) ? x : default;
                object? p;
                try { p = JsonSerializer.Deserialize(pe.ValueKind == JsonValueKind.Undefined ? "{}" : pe.GetRawText(), piece.ParamsType, Json); }
                catch (JsonException ex) { Report.Error(file, $"{field}.params", $"{id}: {CleanMessage(ex.Message)}"); continue; }
                if (p == null) continue;
                piece.Validate(p, new ParamValidation(ctx.Tags, ctx.KnownIds, Report, file, $"{field}.params"));
                CheckFloor(piece.WarningTicks(p), $"{field}.params");
                CheckDirectorChannels(pe, $"{field}.params");
                var on = new Dictionary<string, int>(StringComparer.Ordinal);
                if (el.TryGetProperty("on", out JsonElement onEl))
                {
                    if (onEl.ValueKind != JsonValueKind.Object) Report.Error(file, $"{field}.on", "{ outcome: [steps] }");
                    else
                        foreach (JsonProperty o in onEl.EnumerateObject())
                        {
                            if (!piece.Outcomes.Contains(o.Name)) Report.Error(file, $"{field}.on.{o.Name}", $"{id} has no outcome '{o.Name}' (outcomes: {string.Join(", ", piece.Outcomes)})");
                            if (o.Value.ValueKind != JsonValueKind.Array) { Report.Error(file, $"{field}.on.{o.Name}", "a list of steps"); continue; }
                            int list = CompileList([.. o.Value.EnumerateArray()], $"{field}.on.{o.Name}");
                            foreach (PatternStep step in _lists[list])
                                if (step is not DoStep || step.If != null) { Report.Error(file, $"{field}.on.{o.Name}", "a director branch runs instant steps only: do (no if)"); break; }
                            on[o.Name] = list;
                        }
                }
                entries.Add(new DirectorEntry(piece, p, on, from));
            }
            return [.. entries];
        }

        private void CheckStep(string? difficulty, string field)
        {
            if (difficulty != null && !DifficultyIdPattern.IsMatch(difficulty)) Report.Error(file, field, $"'{difficulty}' isn't a difficulty/… ID");
        }

        /// <summary>A director piece's channel params (<c>…Channel</c>) must be one of the boss's channels.</summary>
        private void CheckDirectorChannels(JsonElement pe, string field)
        {
            if (pe.ValueKind != JsonValueKind.Object) return;
            foreach (JsonProperty prop in pe.EnumerateObject())
                if (prop.Name.EndsWith("Channel", StringComparison.Ordinal) && prop.Value.ValueKind == JsonValueKind.String && !_channels.Contains(prop.Value.GetString()!))
                    Report.Error(file, $"{field}.{prop.Name}", $"'{prop.Value.GetString()}' isn't one of this boss's channels (boss.channels)");
        }

        private void CheckChannels()
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string c in boss.Channels)
            {
                if (!registry.Any(r => r.Id == c)) Report.Error(file, "boss.channels", $"unknown channel '{c}' (registries/channels.json)");
                else if (registry.First(r => r.Id == c).Role is "phase" or "breather") Report.Error(file, "boss.channels", $"'{c}' is a runner built-in (read-only); don't list it");
                if (!seen.Add(c)) Report.Error(file, "boss.channels", $"'{c}' listed twice");
            }
            if (boss.Channels.Length > PatternLimits.MaxChannels) Report.Error(file, "boss.channels", $"at most {PatternLimits.MaxChannels} channels (encounters.maxChannels)");
            _channels = [.. boss.Channels.Where(c => registry.Any(r => r.Id == c)).Distinct()];
        }

        /// <summary>§9: byUp/byRun have 4 values, byPhase one per phase, anywhere in the pattern.</summary>
        private void CheckAdaptiveLengths()
        {
            foreach ((string name, BossAttackDef a) in boss.Attacks!)
                for (int i = 0; i < a.Steps.Length; i++) Walk(a.Steps[i], $"boss.attacks.{name}.steps[{i}]");
            if (boss.Fragments != null) foreach ((string name, JsonElement f) in boss.Fragments) Walk(f, $"boss.fragments.{name}");
            for (int p = 0; p < boss.Phases.Length; p++)
            {
                if (boss.Phases[p].OnEnter is JsonElement[] on) for (int i = 0; i < on.Length; i++) Walk(on[i], $"boss.phases[{p}].onEnter[{i}]");
                if (boss.Phases[p].Attacks is PatternAttackEntryDef[] entries)
                    for (int i = 0; i < entries.Length; i++)
                        if (entries[i].EverySeconds is Adaptive ev) CheckLength(ev.Kind, ev.Values.Length, $"boss.phases[{p}].attacks[{i}].everySeconds");
            }
        }

        private void Walk(JsonElement el, string path)
        {
            if (el.ValueKind == JsonValueKind.Array)
            {
                int i = 0;
                foreach (JsonElement x in el.EnumerateArray()) Walk(x, $"{path}[{i++}]");
                return;
            }
            if (el.ValueKind != JsonValueKind.Object) return;
            foreach (JsonProperty prop in el.EnumerateObject())
            {
                AdaptiveKind? kind = prop.Name switch { "byUp" => AdaptiveKind.ByUp, "byRun" => AdaptiveKind.ByRun, "byPhase" => AdaptiveKind.ByPhase, _ => null };
                if (prop.Name == "from" && prop.Value.ValueKind == JsonValueKind.Object && !el.TryGetProperty("to", out _))
                    foreach (JsonProperty step in prop.Value.EnumerateObject()) CheckStep(step.Name, $"{path}.from.{step.Name}");
                if (kind is AdaptiveKind k && prop.Value.ValueKind == JsonValueKind.Array) CheckLength(k, prop.Value.GetArrayLength(), $"{path}.{prop.Name}");
                else Walk(prop.Value, $"{path}.{prop.Name}");
            }
        }

        private void CheckLength(AdaptiveKind kind, int length, string path)
        {
            int want = kind == AdaptiveKind.ByPhase ? boss.Phases.Length : kind == AdaptiveKind.Plain ? length : SimConstants.MaxPlayers;
            if (length != want) Report.Error(file, path, $"needs {want} values ({(kind == AdaptiveKind.ByPhase ? "one per phase" : "1-4 players")}), has {length}");
        }

        private PatternPhase CompilePhase(BossPhaseDef ph, int index, string[] attackNames)
        {
            string field = $"boss.phases[{index}]";
            if (ph.Pick is not (null or "priority" or "weighted")) Report.Error(file, $"{field}.pick", "priority | weighted");
            if (ph.GapFrames is < 0) Report.Error(file, $"{field}.gapFrames", "must be >= 0");
            var entries = new List<PatternEntry>();
            PatternAttackEntryDef[] defs = ph.Attacks ?? [];
            for (int i = 0; i < defs.Length; i++)
            {
                PatternAttackEntryDef d = defs[i];
                string ef = $"{field}.attacks[{i}]";
                int attack = Array.IndexOf(attackNames, d.Attack);
                if (attack < 0) { Report.Error(file, $"{ef}.attack", $"unknown attack '{d.Attack}' (boss.attacks: {string.Join(", ", attackNames)})"); continue; }
                if (d.MaxStreak < 0) Report.Error(file, $"{ef}.maxStreak", "must be >= 0");
                if (!(d.Weight > 0f)) Report.Error(file, $"{ef}.weight", "must be > 0");
                if (d.GapFrames is < 0) Report.Error(file, $"{ef}.gapFrames", "must be >= 0");
                if (d.ResetAt is not (null or "start" or "end")) Report.Error(file, $"{ef}.resetAt", "start | end");
                if ((d.Clock != null || d.ResetAt != null) && d.EverySeconds == null) Report.Error(file, $"{ef}.clock", "clock and resetAt need everySeconds");
                if (d.EverySeconds is Adaptive ev && ev.All.Any(v => v < 0f)) Report.Error(file, $"{ef}.everySeconds", "must be >= 0 (0 = never in that phase)");
                int clock = -1;
                if (d.EverySeconds != null)
                {
                    string name = d.Clock ?? "attack:" + d.Attack;
                    if (!_clocks.TryGetValue(name, out clock)) _clocks[name] = clock = _clocks.Count;
                }
                entries.Add(new PatternEntry(attack, d.Weight, CompileCondition(d.If, $"{ef}.if"), d.MaxStreak, d.EverySeconds, clock, d.ResetAt == "end", d.GapFrames));
            }
            int first = ph.ShowFirst == null ? -1 : entries.FindIndex(e => attackNames[e.Attack] == ph.ShowFirst);
            if (ph.ShowFirst != null && (first < 0 || index == boss.Phases.Length - 1)) Report.Error(file, $"{field}.showFirst", "one of this phase's attacks; not in the last phase");
            int onEnter = ph.OnEnter is JsonElement[] on ? CompileList(on, $"{field}.onEnter") : -1;
            return new PatternPhase
            {
                OnEnter = onEnter, Idle = CompileIdle(ph.Idle, $"{field}.idle"), GapFrames = ph.GapFrames ?? 0, Weighted = ph.Pick == "weighted",
                UsesAttackToken = ph.UsesAttackToken, Attacks = [.. entries], ShowFirst = first,
            };
        }

        private Enemies.CompiledBehaviour? CompileIdle(JsonElement idle, string field)
        {
            if (idle.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null) return null;
            if (idle.ValueKind == JsonValueKind.String && idle.GetString() == "hold") return null;
            string? use = idle.ValueKind == JsonValueKind.String ? idle.GetString()
                : idle.ValueKind == JsonValueKind.Object && idle.TryGetProperty("use", out JsonElement u) ? u.GetString() : null;
            if (use == null || !ctx.Plugins.TryGetBehaviour(use, out Enemies.IEnemyBehaviour behaviour))
            {
                Report.Error(file, field, $"\"hold\", or a movement-only behaviour (unknown '{use}')");
                return null;
            }
            string json = idle.ValueKind == JsonValueKind.Object && idle.TryGetProperty("params", out JsonElement pe) ? pe.GetRawText() : "{}";
            if (idle.ValueKind == JsonValueKind.Object)
                foreach (JsonProperty prop in idle.EnumerateObject())
                    if (prop.Name is not ("use" or "params")) Report.Error(file, $"{field}.{prop.Name}", "unknown field (use, params)");
            try
            {
                object? p = JsonSerializer.Deserialize(json, behaviour.ParamsType, Json);
                if (p == null) return null;
                behaviour.Validate(p, new ParamValidation(ctx.Tags, ctx.KnownIds, Report, file, $"{field}.params"));
                if (behaviour.WindupTicks(p).Any()) Report.Error(file, field, $"{use} attacks; idle must be movement only");
                return new Enemies.CompiledBehaviour(behaviour, p);
            }
            catch (JsonException ex)
            {
                Report.Error(file, $"{field}.params", $"{use}: {CleanMessage(ex.Message)}");
                return null;
            }
        }

        private PatternCondition? CompileCondition(PatternConditionDef? c, string field)
        {
            if (c == null) return null;
            int pending = -1;
            if (c.Pending is string ev)
            {
                const string prefix = "channel-closed:";
                if (!ev.StartsWith(prefix, StringComparison.Ordinal) || !_channels.Contains(ev[prefix.Length..]))
                    Report.Error(file, $"{field}.pending", $"'{ev}': a runner event channel-closed:<one of boss.channels>");
                pending = _pending.IndexOf(ev);
                if (pending < 0) { pending = _pending.Count; _pending.Add(ev); }
            }
            if (c.PhaseAtLeast is int ph && (ph < 0 || ph >= boss.Phases.Length)) Report.Error(file, $"{field}.phaseAtLeast", $"0-{boss.Phases.Length - 1}");
            CheckStep(c.FromDifficulty, $"{field}.fromDifficulty");
            CheckStep(c.BeforeDifficulty, $"{field}.beforeDifficulty");
            if (c.PlayersUpAtLeast is < 1 or > SimConstants.MaxPlayers) Report.Error(file, $"{field}.playersUpAtLeast", "1-4");
            if (c.PlayersUpAtMost is < 1 or > SimConstants.MaxPlayers) Report.Error(file, $"{field}.playersUpAtMost", "1-4");
            if (c.InRange is < 0f || c.OutOfRange is < 0f) Report.Error(file, field, "ranges must be >= 0");
            return new PatternCondition(c, pending);
        }

        /// <summary>Compile a step list into the table; returns its ID.</summary>
        private int CompileList(JsonElement[] steps, string field)
        {
            int id = _lists.Count;
            _lists.Add([]);
            var result = new List<PatternStep>();
            for (int i = 0; i < steps.Length; i++) AddStep(steps[i], $"{field}[{i}]", result);
            _lists[id] = [.. result];
            return id;
        }

        private void AddStep(JsonElement el, string field, List<PatternStep> into)
        {
            if (el.ValueKind != JsonValueKind.Object) { Report.Error(file, field, "a step is an object"); return; }
            string[] kinds = [.. StepKinds.Where(k => el.TryGetProperty(k, out _))];
            if (kinds.Length != 1) { Report.Error(file, field, $"a step has exactly one of {string.Join(", ", StepKinds)}"); return; }
            string kind = kinds[0];
            foreach (JsonProperty prop in el.EnumerateObject())
                if (prop.Name != kind && prop.Name is not ("if" or "notes") && !(kind == "use" && prop.Name is "params" or "on"))
                    Report.Error(file, $"{field}.{prop.Name}", $"unknown field for a {kind} step");
            PatternCondition? cond = null;
            if (el.TryGetProperty("if", out JsonElement ifEl))
                cond = CompileCondition(Read<PatternConditionDef>(ifEl, $"{field}.if"), $"{field}.if");
            JsonElement body = el.GetProperty(kind);
            switch (kind)
            {
                case "ref":
                    string name = body.GetString() ?? "";
                    if (boss.Fragments == null || !boss.Fragments.TryGetValue(name, out JsonElement frag)) { Report.Error(file, $"{field}.ref", $"unknown fragment '{name}'"); return; }
                    if (_refs.Contains(name)) { Report.Error(file, $"{field}.ref", $"fragment '{name}' refers to itself (a cycle)"); return; }
                    if (cond != null) { Report.Error(file, $"{field}.if", "put the if on the fragment's steps"); return; }
                    _used.Add(name);
                    _refs.Push(name);
                    if (frag.ValueKind == JsonValueKind.Array)
                    {
                        int i = 0;
                        foreach (JsonElement s in frag.EnumerateArray()) AddStep(s, $"boss.fragments.{name}[{i++}]", into);
                    }
                    else AddStep(frag, $"boss.fragments.{name}", into);
                    _refs.Pop();
                    return;
                case "wait":
                    if (Read<WaitStepDef>(body, $"{field}.wait") is not WaitStepDef w) return;
                    if (w.Move is not ("hold" or "idle")) Report.Error(file, $"{field}.wait.move", "hold | idle");
                    if (w.Frames.All.Any(f => f < 0f)) Report.Error(file, $"{field}.wait.frames", "must be >= 0");
                    into.Add(new WaitStep { If = cond, Frames = w.Frames, Hold = w.Move == "hold" });
                    return;
                case "repeat":
                    if (Read<RepeatStepDef>(body, $"{field}.repeat") is not RepeatStepDef r) return;
                    if (r.Times.All.Any(t => t < 0f)) Report.Error(file, $"{field}.repeat.times", "must be >= 0");
                    into.Add(new RepeatStep { If = cond, Times = r.Times, Body = CompileList(r.Steps, $"{field}.repeat.steps") });
                    return;
                case "do":
                    if (body.ValueKind != JsonValueKind.Array) { Report.Error(file, $"{field}.do", "a list of verb calls"); return; }
                    into.Add(new DoStep { If = cond, Calls = CompileCalls(body, $"{field}.do") });
                    return;
                case "telegraph":
                    if (CompileTelegraph(body, $"{field}.telegraph") is TelegraphStep t) into.Add(t with { If = cond });
                    return;
                case "use":
                    if (CompileUse(el, body, field) is UseStep u) into.Add(u with { If = cond });
                    return;
            }
        }

        private T? Read<T>(JsonElement el, string field) where T : class
        {
            try { return JsonSerializer.Deserialize<T>(el.GetRawText(), Json); }
            catch (JsonException ex) { Report.Error(file, field, CleanMessage(ex.Message)); return null; }
        }

        private CompiledVerbCall[] CompileCalls(JsonElement list, string field)
        {
            var calls = new List<CompiledVerbCall>();
            int i = 0;
            foreach (JsonElement c in list.EnumerateArray())
            {
                string cf = $"{field}[{i++}]";
                if (Read<VerbCallDef>(c, cf) is not VerbCallDef call) continue;
                if (!ctx.Plugins.TryGetVerb(call.Verb, out IEffectVerb verb))
                {
                    Report.Error(file, $"{cf}.verb", $"unknown verb '{call.Verb}' (known: {string.Join(", ", ctx.Plugins.Verbs.Select(v => v.Id))})");
                    continue;
                }
                if ((verb.Contexts & VerbContexts.Encounter) == 0) { Report.Error(file, $"{cf}.verb", $"{verb.Id} runs in player effects only, not in a boss pattern"); continue; }
                object? parameters;
                try { parameters = JsonSerializer.Deserialize(JsonSerializer.SerializeToElement(call.Params, Json), verb.ParamsType, Json); }
                catch (JsonException ex) { Report.Error(file, cf, $"{verb.Id}: {CleanMessage(ex.Message)}"); continue; }
                if (parameters == null) { Report.Error(file, cf, $"{verb.Id}: missing parameters"); continue; }
                verb.Validate(parameters, new ParamValidation(ctx.Tags, ctx.KnownIds, Report, file, cf));
                if (parameters is Effects.Verbs.SetChannelParams sc && !_channels.Contains(sc.Channel))
                    Report.Error(file, $"{cf}.channel", $"'{sc.Channel}' isn't one of this boss's channels (boss.channels)");
                calls.Add(new CompiledVerbCall(verb, parameters));
            }
            return [.. calls];
        }

        private TelegraphStep? CompileTelegraph(JsonElement body, string field)
        {
            if (Read<TelegraphStepDef>(body, field) is not TelegraphStepDef t) return null;
            // §9: shapes come from the vfx-language.md §2 table (the sim's shapes); a new one is an engine change.
            TelegraphShape? shape = t.Shape switch { "line" => TelegraphShape.Line, "circle" => TelegraphShape.Circle, "arc" => TelegraphShape.Arc, "fan" => TelegraphShape.Fan, _ => null };
            if (shape == null) Report.Error(file, $"{field}.shape", $"'{t.Shape}' isn't in the vfx-language.md §2 shape table (line, circle, arc, fan)");
            TelegraphAim? aim = t.Aim switch { "target" => TelegraphAim.Target, "facing" => TelegraphAim.Facing, "self" => TelegraphAim.Self, _ => null };
            if (aim == null) Report.Error(file, $"{field}.aim", t.Aim.StartsWith("layout:", StringComparison.Ordinal) ? "layout aims come with the director (N1 Issue 9)" : "target | facing | self");
            CheckFloor(t.WindupFrames.All.Select(v => (int)v), $"{field}.windupFrames");
            float length = 0f;
            bool toWall = false;
            if (t.Length.ValueKind == JsonValueKind.Number) length = t.Length.GetSingle();
            else if (t.Length.ValueKind == JsonValueKind.Object && t.Length.TryGetProperty("toWall", out JsonElement tw) && tw.ValueKind == JsonValueKind.Number)
                (length, toWall) = (tw.GetSingle(), true);
            else Report.Error(file, $"{field}.length", "a number, or { \"toWall\": max }");
            if (!(length > 0f)) Report.Error(file, $"{field}.length", "must be > 0");
            StrikeDef strike = t.Strike ?? new StrikeDef();
            StrikeMode? mode = strike.Mode switch { "once" => StrikeMode.Once, "ring" => StrikeMode.Ring, "none" => StrikeMode.None, _ => null };
            if (mode == null) Report.Error(file, $"{field}.strike.mode", "once | ring | none");
            if (mode == StrikeMode.Ring)
            {
                if (shape != TelegraphShape.Circle) Report.Error(file, $"{field}.strike", "a ring strike needs a circle telegraph");
                if (!(strike.Speed > 0f) || !(strike.Max > strike.Start) || !(strike.Band > 0f)) Report.Error(file, $"{field}.strike", "ring: speed > 0, max > start, band > 0");
            }
            if (strike.Damage < 0f) Report.Error(file, $"{field}.strike.damage", "must be >= 0");
            if (strike.DelayFrames < 0) Report.Error(file, $"{field}.strike.delayFrames", "must be >= 0");
            return new TelegraphStep
            {
                Shape = shape ?? TelegraphShape.Circle, Aim = aim ?? TelegraphAim.Self, Length = length, ToWall = toWall, Width = t.Width, Count = t.Count,
                WindupFrames = t.WindupFrames, Strike = mode ?? StrikeMode.None, Damage = strike.Damage, RingStart = strike.Start, RingSpeed = strike.Speed,
                RingMax = strike.Max, RingBand = strike.Band, StrikeDelay = strike.DelayFrames, Async = t.Async,
            };
        }

        private void CheckFloor(IEnumerable<int> windups, string field)
        {
            foreach (int w in windups)
                if (w < combat.TelegraphFloorTicks) Report.Error(file, field, $"a {w}-frame wind-up is under the {combat.TelegraphFloorTicks}-frame telegraph floor");
        }

        private UseStep? CompileUse(JsonElement step, JsonElement body, string field)
        {
            string id = body.GetString() ?? "";
            if (!ctx.Plugins.TryGetPiece(id, out IPatternPiece piece))
            {
                Report.Error(file, $"{field}.use", $"unknown piece '{id}' (known: {string.Join(", ", ctx.Plugins.Pieces.Select(p => p.Id))})");
                return null;
            }
            object? p;
            JsonElement pe = step.TryGetProperty("params", out JsonElement x) ? x : default;
            try { p = JsonSerializer.Deserialize(pe.ValueKind == JsonValueKind.Undefined ? "{}" : pe.GetRawText(), piece.ParamsType, Json); }
            catch (JsonException ex) { Report.Error(file, $"{field}.params", $"{id}: {CleanMessage(ex.Message)}"); return null; }
            if (p == null) return null;
            piece.Validate(p, new ParamValidation(ctx.Tags, ctx.KnownIds, Report, file, $"{field}.params"));
            CheckFloor(piece.WindupTicks(p), $"{field}.params");
            if (pe.ValueKind == JsonValueKind.Object) CheckTargets(pe, $"{field}.params");
            var on = new Dictionary<string, int>(StringComparer.Ordinal);
            if (step.TryGetProperty("on", out JsonElement onEl))
            {
                if (onEl.ValueKind != JsonValueKind.Object) Report.Error(file, $"{field}.on", "{ outcome: [steps] }");
                else
                    foreach (JsonProperty o in onEl.EnumerateObject())
                    {
                        if (!piece.Outcomes.Contains(o.Name)) Report.Error(file, $"{field}.on.{o.Name}", $"{id} has no outcome '{o.Name}' (outcomes: {string.Join(", ", piece.Outcomes)})");
                        if (o.Value.ValueKind != JsonValueKind.Array) { Report.Error(file, $"{field}.on.{o.Name}", "a list of steps"); continue; }
                        on[o.Name] = CompileList([.. o.Value.EnumerateArray()], $"{field}.on.{o.Name}");
                    }
            }
            return new UseStep { Piece = piece, Params = p, On = on };
        }

        /// <summary>Any <c>target/…</c> string in a piece's params must be a registered selector.</summary>
        private void CheckTargets(JsonElement el, string field)
        {
            foreach (JsonProperty prop in el.EnumerateObject())
                if (prop.Value.ValueKind == JsonValueKind.String && prop.Value.GetString() is string s && s.StartsWith("target/", StringComparison.Ordinal)
                    && !ctx.Plugins.TryGetTarget(s, out _))
                    Report.Error(file, $"{field}.{prop.Name}", $"unknown target selector '{s}' (known: {string.Join(", ", ctx.Plugins.Targets.Select(t => t.Id))})");
        }
    }
}
