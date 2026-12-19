using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Evolve.Core.Content;

/// <summary>
/// Content format migrations (N1 Issue 9, ADR-0004 "Data changes"): one step per format, applied to a pack folder's JSON.
/// Format 1 → 2: bosses lose their per-boss C# behaviours. A <c>behaviour/warden-unit</c> entry becomes the Warden's boss
/// pattern; a <c>behaviour/lockdown-ai</c> entry becomes the Lockdown AI's attacks, and the wave that played it through
/// <c>objective/lockdown-ai</c> gives the core its director (terminals, doors, sync, vents) and turns into an
/// <c>objective/boss</c> wave. Every number comes from the old params (or the old C# defaults, copied here), quirks kept
/// (Q-176 (b)); the old dead path (<c>segmentDropEvery</c>, <c>maxSegmentsDown</c>) is dropped. Used by
/// <c>evolve-runner migrate</c> (writes the files) and by the loader (old packs load through a migrated copy, with a note).
/// </summary>
public static class ContentMigrations
{
    public const int Latest = 2;

    private static readonly JsonSerializerOptions Write = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>A pack folder's content format (0 when its pack.json can't be read).</summary>
    public static int FormatOf(string packDir)
    {
        try { return JsonNode.Parse(File.ReadAllText(Path.Combine(packDir, "pack.json")))?["contentFormat"]?.GetValue<int>() ?? 0; }
        catch (Exception ex) when (ex is IOException or JsonException or InvalidOperationException) { return 0; }
    }

    /// <summary>
    /// Migrate one pack folder in place to <see cref="Latest"/>. <paramref name="lookup"/> finds files of earlier packs
    /// (relative path → full path, e.g. <c>arenas/lockdown-core.json</c>) for references outside this pack. Returns what changed.
    /// </summary>
    public static List<string> Migrate(string packDir, Func<string, string?>? lookup = null)
    {
        var notes = new List<string>();
        int format = FormatOf(packDir);
        if (format >= Latest || format < 1) return notes;
        if (format == 1) V1ToV2(packDir, lookup, notes);
        JsonNode pack = Load(Path.Combine(packDir, "pack.json"));
        pack["contentFormat"] = Latest;
        Save(Path.Combine(packDir, "pack.json"), pack);
        notes.Add($"pack.json: contentFormat {format} -> {Latest}");
        return notes;
    }

    private static JsonNode Load(string path) => JsonNode.Parse(File.ReadAllText(path), documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip })!;

    private static void Save(string path, JsonNode node) => File.WriteAllText(path, node.ToJsonString(Write) + "\n", new UTF8Encoding(false));

    private static string? Find(string packDir, string rel, Func<string, string?>? lookup)
    {
        string here = Path.Combine(packDir, rel);
        return File.Exists(here) ? here : lookup?.Invoke(rel);
    }

    private static string FileOf(string id) => id[(id.IndexOf('/') + 1)..] + ".json";

    // ------------------------------------------------------------------------------------------------ format 1 -> 2

    private static void V1ToV2(string packDir, Func<string, string?>? lookup, List<string> notes)
    {
        string enemiesDir = Path.Combine(packDir, "enemies"), wavesDir = Path.Combine(packDir, "waves");
        // 1. Wave types played by objective/lockdown-ai become objective/boss (this pack's registry rows).
        var lockdownTypes = new HashSet<string>(StringComparer.Ordinal) { "wave-type/lockdown-ai" };
        string typesPath = Path.Combine(packDir, "registries", "wave-types.json");
        if (File.Exists(typesPath))
        {
            JsonNode reg = Load(typesPath);
            bool changed = false;
            foreach (JsonNode? t in reg["waveTypes"]?.AsArray() ?? [])
                if (t?["objective"]?.GetValue<string>() == "objective/lockdown-ai")
                {
                    lockdownTypes.Add(t["id"]!.GetValue<string>());
                    t["objective"] = "objective/boss";
                    changed = true;
                }
            if (changed) { Save(typesPath, reg); notes.Add("registries/wave-types.json: objective/lockdown-ai -> objective/boss"); }
        }
        // 2. Lockdown waves: the director moves onto the core; the wave plays objective/boss.
        var directors = new Dictionary<string, JsonArray>(StringComparer.Ordinal);
        if (Directory.Exists(wavesDir))
            foreach (string path in Directory.GetFiles(wavesDir, "*.json").OrderBy(p => p, StringComparer.Ordinal))
            {
                JsonNode wave = Load(path);
                if (wave["type"]?.GetValue<string>() is not string type || !lockdownTypes.Contains(type) || wave["params"] is not JsonObject p) continue;
                string core = p["core"]?.GetValue<string>() ?? "";
                (float hw, float hd) = ArenaHalf(packDir, wave["arena"]?.GetValue<string>(), lookup);
                directors[core] = LockdownDirector(p, hw, hd);
                var bossParams = new JsonObject { ["boss"] = core, ["at"] = p["coreAt"]?.DeepClone() ?? new JsonArray(0, 0) };
                wave["params"] = bossParams;
                Save(path, wave);
                notes.Add($"waves/{Path.GetFileName(path)}: objective/lockdown-ai params -> objective/boss (boss, at); the cycle moves to {core}'s director");
            }
        // 3. Boss behaviours become patterns.
        if (Directory.Exists(enemiesDir))
            foreach (string path in Directory.GetFiles(enemiesDir, "*.json").OrderBy(p => p, StringComparer.Ordinal))
            {
                JsonNode enemy = Load(path);
                string id = enemy["id"]?.GetValue<string>() ?? "";
                if (enemy["behaviours"] is not JsonArray behaviours || enemy["boss"] is not JsonObject boss) continue;
                JsonNode? entry = behaviours.FirstOrDefault(b => b?["use"]?.GetValue<string>() is "behaviour/warden-unit" or "behaviour/lockdown-ai");
                if (entry == null) continue;
                JsonObject p = entry["params"] as JsonObject ?? [];
                if (entry["use"]!.GetValue<string>() == "behaviour/warden-unit") WardenPattern(boss, p);
                else LockdownPattern(boss, p, directors.GetValueOrDefault(id));
                behaviours.Remove(entry);
                if (behaviours.Count == 0) enemy.AsObject().Remove("behaviours");
                Save(path, enemy);
                notes.Add($"enemies/{Path.GetFileName(path)}: {entry["use"]} -> boss pattern");
            }
        // A director whose core lives in an earlier pack can't be written here.
        foreach (string core in directors.Keys)
            if (!File.Exists(Path.Combine(enemiesDir, FileOf(core))))
                notes.Add($"warning: {core}'s director comes from this pack's wave but the enemy is in another pack; migrate that pack too");
    }

    private static (float, float) ArenaHalf(string packDir, string? arena, Func<string, string?>? lookup)
    {
        if (arena != null && Find(packDir, Path.Combine("arenas", FileOf(arena)), lookup) is string path)
        {
            JsonNode a = Load(path);
            return ((a["width"]?.GetValue<float>() ?? 40f) * 0.5f, (a["depth"]?.GetValue<float>() ?? 26f) * 0.5f);
        }
        return (20f, 13f);
    }

    private static T Get<T>(JsonObject p, string name, T fallback) =>
        p[name] is JsonNode n ? n.Deserialize<T>() ?? fallback : fallback;

    private static JsonNode N<T>(T value) => JsonSerializer.SerializeToNode(value)!;

    private static JsonObject ByPhase<T>(IEnumerable<T> values) => new() { ["byPhase"] = N(values.ToArray()) };

    /// <summary>A by-phase value from an old per-phase array (the last value repeats, as the old code clamped).</summary>
    private static T[] PerPhase<T>(T[] values, int phases) => [.. Enumerable.Range(0, phases).Select(i => values[Math.Clamp(i, 0, values.Length - 1)])];

    private static JsonObject Step(string kind, JsonNode body) => new() { [kind] = body };

    private static JsonObject Do(params JsonObject[] calls) => Step("do", new JsonArray([.. calls]));

    private static JsonObject Wait(int frames) => Step("wait", new JsonObject { ["frames"] = frames, ["move"] = "hold" });

    private static JsonObject SetChannel(string ch, float value, int frames) => new() { ["verb"] = "verb/set-channel", ["channel"] = ch, ["value"] = value, ["frames"] = frames };

    /// <summary>The Warden (old WardenParams + its defaults) as a boss pattern; the same as Issue 8's warden-pattern pack.</summary>
    private static void WardenPattern(JsonObject boss, JsonObject p)
    {
        int phases = boss["phases"]!.AsArray().Count;
        float[] half = PerPhase(Get(p, "sweepHalfDegrees", new[] { 90f, 135f, 90f }), phases);
        int[] sweepTicks = PerPhase(Get(p, "sweepTicks", new[] { 72, 90, 90 }), phases);
        int twin = Get(p, "twinFromPhase", 2), chainFrom = Get(p, "chainFromPhase", 2), chain = Get(p, "chainLength", 3), ringFrom = Get(p, "ringFromPhase", 1);
        int overhead = Get(p, "overheatTicks", 60), wall = Get(p, "wallRecovery", 60);
        float jam = Get(p, "jamBonus", 0f);
        int[] gaps = PerPhase(Get(p, "gapTicks", new[] { 45, 45, 30 }), phases);
        int[] deployPhases = Get(p, "deployPhases", new[] { 0, 1 });
        var channels = new JsonArray("channel/vuln", "channel/jammed");
        var wallSteps = new JsonArray();
        if (jam > 0f) wallSteps.Add(Do(SetChannel("channel/vuln", jam, wall), SetChannel("channel/jammed", 1f, wall)));
        wallSteps.Add(Step("ref", "shock-ring"));
        wallSteps.Add(Wait(wall));
        boss["channels"] = channels;
        boss["attacks"] = new JsonObject
        {
            ["sweep"] = new JsonObject
            {
                ["notes"] = "Migrated from behaviour/warden-unit (content format 2): sweep and twin sweep, then Overheat (vuln + the jammed lean, as coded).",
                ["steps"] = new JsonArray(
                    Step("use", "piece/sweep-beam").Also(s => s["params"] = new JsonObject
                    {
                        ["aim"] = "target", ["windupFrames"] = Get(p, "sweepWindup", 40), ["radius"] = Get(p, "sweepRadius", 12f), ["width"] = Get(p, "sweepWidth", 0.6f),
                        ["damage"] = Get(p, "sweepDamage", 18f), ["halfDegrees"] = ByPhase(half), ["frames"] = ByPhase(sweepTicks),
                        ["beams"] = ByPhase(Enumerable.Range(0, phases).Select(i => i >= twin ? 2 : 1)),
                    }),
                    Do(SetChannel("channel/vuln", Get(p, "overheatBonus", 0.25f), overhead), SetChannel("channel/jammed", 1f, overhead)),
                    Wait(overhead)),
            },
            ["charge"] = new JsonObject
            {
                ["notes"] = "Migrated from behaviour/warden-unit: ram charge (a chain from chainFromPhase); the last link's outcome picks the recovery; a shock ring from ringFromPhase.",
                ["steps"] = new JsonArray(
                    Step("use", "piece/ram-charge").Also(s =>
                    {
                        s["params"] = new JsonObject
                        {
                            ["target"] = "target/not-last", ["chainTarget"] = "target/spread", ["windupFrames"] = Get(p, "chargeWindup", 45), ["chainWindupFrames"] = Get(p, "chainWindup", 30),
                            ["links"] = ByPhase(Enumerable.Range(0, phases).Select(i => i >= chainFrom ? chain : 1)), ["speed"] = Get(p, "chargeSpeed", 16f),
                            ["width"] = Get(p, "chargeWidth", 2.4f), ["maxLength"] = Get(p, "chargeMax", 26f), ["damage"] = Get(p, "chargeDamage", 28f),
                            ["breaksCover"] = true, ["probeOffset"] = 0.6f, ["probeRadius"] = 0.7f, ["wallTolerance"] = 0.1f,
                        };
                        s["on"] = new JsonObject
                        {
                            ["wall"] = wallSteps,
                            ["cover"] = new JsonArray(Step("ref", "shock-ring"), Wait(Get(p, "pillarRecovery", 40))),
                            ["none"] = new JsonArray(Step("ref", "shock-ring"), Wait(Get(p, "missRecovery", 30))),
                        };
                    })),
            },
        };
        boss["fragments"] = new JsonObject
        {
            ["shock-ring"] = new JsonObject
            {
                ["if"] = new JsonObject { ["phaseAtLeast"] = ringFrom },
                ["telegraph"] = new JsonObject
                {
                    ["shape"] = "circle", ["aim"] = "self", ["length"] = Get(p, "ringMax", 10f), ["windupFrames"] = Get(p, "ringWindup", 36), ["async"] = true,
                    ["strike"] = new JsonObject { ["mode"] = "ring", ["start"] = Get(p, "ringStart", 1.5f), ["speed"] = Get(p, "ringSpeed", 9f), ["max"] = Get(p, "ringMax", 10f), ["band"] = 1.0f, ["damage"] = Get(p, "ringDamage", 16f) },
                },
            },
            ["deploy"] = new JsonArray(
                Do(new JsonObject
                {
                    ["verb"] = "verb/spawn-enemy", ["enemy"] = Get(p, "deployEnemy", "enemy/sentry"), ["count"] = new JsonObject { ["byUp"] = N(Get(p, "pods", new[] { 2, 2, 3, 3 })) },
                    ["at"] = "free-point", ["minPlayerDistance"] = 4, ["markerFrames"] = Get(p, "deployWindup", 45),
                }),
                Wait(Get(p, "deployWindup", 45))),
        };
        JsonArray list = boss["phases"]!.AsArray();
        for (int i = 0; i < list.Count; i++)
        {
            var ph = (JsonObject)list[i]!;
            if (Array.IndexOf(deployPhases, i) >= 0) ph["onEnter"] = new JsonArray(Step("ref", "deploy"));
            ph["idle"] = "behaviour/chase";
            ph["gapFrames"] = gaps[i];
            ph["pick"] = "priority";
            ph["attacks"] = new JsonArray(
                new JsonObject { ["attack"] = "sweep", ["if"] = new JsonObject { ["clearShot"] = true, ["inRange"] = Get(p, "sweepRadius", 12f) }, ["maxStreak"] = 2 },
                new JsonObject { ["attack"] = "charge", ["maxStreak"] = 2 });
        }
    }

    /// <summary>The Lockdown AI's attacks (old LockdownAiAttackParams + defaults) and its director (old LockdownAiParams).</summary>
    private static void LockdownPattern(JsonObject boss, JsonObject p, JsonArray? director)
    {
        int phases = boss["phases"]!.AsArray().Count;
        int purgeFrom = Get(p, "purgeFromPhase", 2), floorFrom = Get(p, "liveFloorFromPhase", 2), floorUntil = Get(p, "liveFloorUntilPhase", 99);
        float floorEvery = Get(p, "liveFloorEvery", 12f);
        int deployWindup = Get(p, "deployWindup", 45), gap = Get(p, "gapTicks", 30);
        float purgeMax = Get(p, "purgeMax", 24f);
        boss["interruptGapFrames"] = 0;
        boss["channels"] = new JsonArray("channel/shell", "channel/window-left", "channel/sync-need", "channel/sync-armed");
        boss["attacks"] = new JsonObject
        {
            ["purge"] = new JsonObject
            {
                ["notes"] = "Migrated from behaviour/lockdown-ai (content format 2): the purge ring; as coded, its first strike tick is a frame after impact.",
                ["steps"] = new JsonArray(Step("telegraph", new JsonObject
                {
                    ["shape"] = "circle", ["aim"] = "self", ["length"] = purgeMax, ["windupFrames"] = Get(p, "purgeWindup", 36),
                    ["strike"] = new JsonObject { ["mode"] = "ring", ["start"] = Get(p, "purgeStart", 2f), ["speed"] = Get(p, "purgeSpeed", 12f), ["max"] = purgeMax, ["band"] = 1.0f, ["damage"] = Get(p, "purgeDamage", 22f), ["delayFrames"] = 1 },
                })),
            },
            ["deploy"] = new JsonObject
            {
                ["notes"] = "Turret deploy; the attack takes the wind-up + the gap (the entry's gapFrames).",
                ["steps"] = new JsonArray(Do(new JsonObject
                {
                    ["verb"] = "verb/spawn-enemy", ["enemy"] = Get(p, "deployEnemy", "enemy/sentry"), ["count"] = new JsonObject { ["byUp"] = N(Get(p, "pods", new[] { 1, 2, 2, 3 })) },
                    ["at"] = "free-point", ["minPlayerDistance"] = 4, ["markerFrames"] = deployWindup,
                    ["impact"] = new JsonObject { ["radius"] = Get(p, "podRadius", 1.2f), ["damage"] = Get(p, "podDamage", 8f) },
                })),
            },
            ["live-floor"] = new JsonObject
            {
                ["notes"] = "Live floor: stripes across the quadrant of the player nearest the core; the piece holds until the bands end.",
                ["steps"] = new JsonArray(Step("use", "piece/stripe-field").Also(s => s["params"] = new JsonObject
                {
                    ["target"] = "target/nearest", ["feature"] = Get(p, "liveFloorFeature", "feature/live-floor"), ["coreClearance"] = 2, ["stripeWidth"] = Get(p, "stripeWidth", 2.5f),
                    ["laneWidth"] = Get(p, "laneWidth", 2f), ["warnFrames"] = Get(p, "liveFloorWindup", 60), ["liveFrames"] = Get(p, "liveFloorTicks", 180), ["damagePerTick"] = Get(p, "liveFloorDamage", 6f),
                })),
            },
            ["sweep-laser"] = new JsonObject
            {
                ["notes"] = "Sweep laser (piece/sweep-beam); a threshold mid-turn leaves the frames turned as the gap (as coded).",
                ["steps"] = new JsonArray(Step("use", "piece/sweep-beam").Also(s => s["params"] = new JsonObject
                {
                    ["aim"] = "target", ["windupFrames"] = Get(p, "sweepWindup", 40), ["radius"] = Get(p, "sweepRadius", 24f), ["width"] = Get(p, "sweepWidth", 0.6f),
                    ["damage"] = Get(p, "sweepDamage", 16f), ["halfDegrees"] = Get(p, "sweepHalfDegrees", 60f), ["frames"] = Get(p, "sweepTicks", 60), ["beams"] = 1, ["interruptGap"] = "elapsed",
                })),
            },
        };
        float[] purgeEvery = PerPhase(Get(p, "purgeEvery", new[] { 0f }), phases);
        float[] deployEvery = PerPhase(Get(p, "deployEvery", new[] { 20f, 20f, 25f }), phases);
        float[] sweepEvery = PerPhase(Get(p, "sweepEvery", new[] { 6f, 6f, 8f }), phases);
        float[] floor = [.. Enumerable.Range(0, phases).Select(i => i >= floorFrom && i <= floorUntil ? floorEvery : 0f)];
        JsonArray list = boss["phases"]!.AsArray();
        foreach (JsonNode? node in list)
        {
            var ph = (JsonObject)node!;
            ph["idle"] = "hold";
            ph["pick"] = "priority";
            ph["usesAttackToken"] = false;
            ph["gapFrames"] = gap;
            ph["attacks"] = new JsonArray(
                new JsonObject { ["attack"] = "purge", ["if"] = new JsonObject { ["phaseAtLeast"] = Math.Min(purgeFrom, phases - 1), ["pending"] = "channel-closed:channel/shell" } },
                new JsonObject { ["attack"] = "purge", ["everySeconds"] = ByPhase(purgeEvery), ["clock"] = "c" },
                new JsonObject { ["attack"] = "deploy", ["everySeconds"] = ByPhase(deployEvery), ["gapFrames"] = deployWindup + gap },
                new JsonObject { ["attack"] = "live-floor", ["everySeconds"] = ByPhase(floor), ["clock"] = "c" },
                new JsonObject { ["attack"] = "sweep-laser", ["everySeconds"] = ByPhase(sweepEvery), ["resetAt"] = "end" });
        }
        if (director != null) boss["director"] = director;
    }

    /// <summary>The director from the old <c>objective/lockdown-ai</c> wave params (+ the old defaults).</summary>
    private static JsonArray LockdownDirector(JsonObject p, float hw, float hd)
    {
        string[] sectors = ["one", "halves", "quadrants", "one"];
        JsonNode segments = p["doorSegments"]?.DeepClone() ?? N(DefaultSegments(Get(p, "doorHalfThickness", 0.25f), Get(p, "coreRadius", 1.8f), hw, hd));
        float[] window = Get(p, "windowSeconds", new[] { 5f, 6f, 6f });
        int dropWarn = Get(p, "dropWarningTicks", 60);
        float lineDown = Get(p, "lineDownSeconds", 6f), relight = Get(p, "relightSeconds", 3f);
        JsonObject lines = p["phase2Lines"] as JsonObject ?? [];
        bool vertical = lines["first"]?.GetValue<string>() == "vertical";
        var cards = new JsonArray();
        foreach (JsonNode? d in p["doorPatterns"]?.AsArray() ?? [])
            cards.Add(new JsonObject { ["id"] = d?["id"]?.DeepClone() ?? "", ["weight"] = d?["weight"]?.DeepClone() ?? 1, ["downSeconds"] = d?["downSeconds"]?.DeepClone() ?? 8, ["sets"] = d?["sets"]?.DeepClone() ?? new JsonArray() });
        float segDown = Get(p, "segmentDownSeconds", 8f);
        return new JsonArray(
            new JsonObject
            {
                ["use"] = "piece/feature-deck",
                ["notes"] = "Migrated from objective/lockdown-ai (content format 2): the door cross.",
                ["params"] = new JsonObject
                {
                    ["segments"] = segments, ["feature"] = Get(p, "doorFeature", "feature/door"), ["pushDamage"] = Get(p, "doorPushDamage", 8f),
                    ["dropWarningFrames"] = dropWarn, ["riseWarningFrames"] = Get(p, "doorWarningTicks", 90),
                    ["mode"] = N(new[] { "none", "alternate", cards.Count > 0 ? "deck" : "alternate", "drop-all" }),
                    ["lines"] = N(new[] { new[] { 0, 1, 2, 3 }, new[] { 4, 5, 6, 7 } }), ["firstLine"] = vertical ? 1 : 0,
                    ["lineOrder"] = lines["order"]?.GetValue<string>() ?? "alternate",
                    ["downSeconds"] = ByPhase(new[] { segDown, lineDown, segDown, segDown }), ["cards"] = cards,
                    ["cardEverySeconds"] = p["patternEverySeconds"]?.DeepClone() ?? N(new[] { new[] { 5f, 7f }, new[] { 8f, 12f }, new[] { 8f, 12f }, new[] { 8f, 12f } }),
                    ["lineHandle"] = "door-line",
                },
            },
            new JsonObject
            {
                ["use"] = "piece/revive-path-doors",
                ["params"] = new JsonObject
                {
                    ["holdSeconds"] = Get(p, "reviveDoorSeconds", 6f), ["warningFrames"] = dropWarn, ["sectors"] = N(sectors), ["phases"] = N(new[] { 1, 2 }),
                    ["connectors"] = new JsonObject { ["0-1"] = N(new[] { 2, 3 }), ["1-2"] = N(new[] { 6, 7 }), ["2-3"] = N(new[] { 0, 1 }), ["0-3"] = N(new[] { 4, 5 }) },
                },
            },
            new JsonObject
            {
                ["use"] = "piece/terminal-sync",
                ["params"] = new JsonObject
                {
                    ["terminal"] = p["terminal"]?.DeepClone(), ["sockets"] = p["terminals"]?.DeepClone() ?? N(new[] { new[] { 12f, 7f }, new[] { 12f, -7f }, new[] { -12f, -7f }, new[] { -12f, 7f } }),
                    ["overrideDamage"] = Get(p, "overrideDamage", 80f), ["introSeconds"] = Get(p, "introSeconds", 8f),
                    ["lightMode"] = N(new[] { "one", "all", "all", "expose" }), ["sectors"] = N(sectors),
                    ["windowSeconds"] = ByPhase(PerPhase(window, 4)), ["soloWindowSeconds"] = Get(p, "soloWindowSeconds", 5f), ["relightSeconds"] = relight,
                    ["windowRelightSeconds"] = ByPhase(new[] { relight, (dropWarn + lineDown * 60f) / 60f, relight, relight }),
                    ["failRelightSeconds"] = Get(p, "failRelightSeconds", 2f), ["syncSeconds"] = new JsonObject { ["byUp"] = p["syncSeconds"]?.DeepClone() ?? N(new[] { 0f, 3f, 4f, 4f }) },
                    ["widenPerFailSeconds"] = Get(p, "widenPerFailSeconds", 1f), ["widenCapSeconds"] = Get(p, "widenCapSeconds", 4f), ["stallAfterFails"] = Get(p, "stallAfterFails", 3),
                    ["exposeFrames"] = 121, ["zoneRadius"] = 1.2f, ["shellChannel"] = "channel/shell",
                },
                ["on"] = new JsonObject { ["closed"] = new JsonArray(Do(new JsonObject { ["verb"] = "verb/feature-set", ["handle"] = "door-line", ["op"] = "drop" })) },
            },
            new JsonObject
            {
                ["use"] = "piece/occupied-sector-spawns",
                ["params"] = new JsonObject { ["vents"] = p["vents"]?.DeepClone() ?? N(new[] { new[] { 7f, 12f }, new[] { 7f, -12f }, new[] { -7f, -12f }, new[] { -7f, 12f } }), ["sectors"] = N(sectors) },
            });
    }

    /// <summary>The 8 door segments the old director computed from the arena when a wave gave none.</summary>
    private static float[][] DefaultSegments(float t, float c, float hw, float hd)
    {
        float mx = (c + hw) * 0.5f, my = (c + hd) * 0.5f;
        return
        [
            [-hw, -t, -mx, t], [-mx, -t, -c, t], [c, -t, mx, t], [mx, -t, hw, t],
            [-t, c, t, my], [-t, my, t, hd], [-t, -my, t, -c], [-t, -hd, t, -my],
        ];
    }

    private static JsonObject Also(this JsonObject o, Action<JsonObject> f)
    {
        f(o);
        return o;
    }

    /// <summary>An old pack that uses something a migration rewrites (format 1: the per-boss behaviours or objective). Others load as they are.</summary>
    public static bool NeedsMigration(string packDir)
    {
        if (FormatOf(packDir) is < 1 or >= Latest) return false;
        foreach (string sub in new[] { "enemies", "waves", "registries" })
        {
            string dir = Path.Combine(packDir, sub);
            if (!Directory.Exists(dir)) continue;
            foreach (string f in Directory.GetFiles(dir, "*.json"))
            {
                string text = File.ReadAllText(f);
                if (text.Contains("behaviour/warden-unit", StringComparison.Ordinal) || text.Contains("behaviour/lockdown-ai", StringComparison.Ordinal)
                    || text.Contains("objective/lockdown-ai", StringComparison.Ordinal) || text.Contains("wave-type/lockdown-ai", StringComparison.Ordinal)) return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Load support: if any pack in <paramref name="root"/> is older than <see cref="Latest"/>, copy the root to a temp folder,
    /// migrate the old packs there (in manifest order) and return that folder plus a note per pack; else null.
    /// </summary>
    public static (string Root, List<string> Notes)? MigratedCopy(string root, IReadOnlyList<string> packs)
    {
        if (!packs.Any(pk => Directory.Exists(Path.Combine(root, pk)) && NeedsMigration(Path.Combine(root, pk)))) return null;
        string copy = Path.Combine(Path.GetTempPath(), "evolve-migrated", Guid.NewGuid().ToString("N"));
        CopyDir(root, copy);
        var notes = new List<string>();
        var done = new List<string>();
        foreach (string pk in packs)
        {
            string dir = Path.Combine(copy, pk);
            if (!Directory.Exists(dir)) continue;
            int format = FormatOf(dir);
            List<string> changes = Migrate(dir, rel => done.Select(d => Path.Combine(copy, d, rel)).LastOrDefault(File.Exists));
            if (changes.Count > 0) notes.Add($"pack '{pk}' uses content format {format}: migrated to {Latest} in memory ({changes.Count} change(s); run `evolve-runner migrate` to update the files)");
            done.Add(pk);
        }
        return (copy, notes);
    }

    public static void CopyDir(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (string dir in Directory.GetDirectories(from, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(to, Path.GetRelativePath(from, dir)));
        foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            File.Copy(file, Path.Combine(to, Path.GetRelativePath(from, file)), overwrite: true);
    }
}
