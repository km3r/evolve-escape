using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Replay;
using Evolve.Core.Simulation;

namespace Evolve.Core.Runs;

/// <summary>One parameter to sweep: a path into a rules registry (<c>progression.currencyPerThreat</c>, <c>shop.inflation</c>,
/// <c>progression.rerolls.step</c>), or any numeric field of any content file as <c>&lt;file&gt;:&lt;json.path&gt;</c>
/// (<c>enemies/vent.json:stats.maxHp</c>, <c>waves/warden-unit.json:spawns.budget.threat</c>; array items by index), and the
/// values to try. A file path may list several files joined by <c>+</c>, all set to the same value.</summary>
public sealed record EconomySweep(string Path, double[] Values);

public sealed record EconomyOptions
{
    /// <summary>The run; null = the content's <c>economyRun</c> (<c>presentation/defaults.json</c>).</summary>
    public string? Run { get; init; }
    public int Seeds { get; init; } = 20;
    public ulong FirstSeed { get; init; } = 1;
    public int[] Players { get; init; } = [1, 4];
    /// <summary>Bots can't die, so the numbers measure the economy, not survival.</summary>
    public bool God { get; init; } = true;
    public EconomySweep? Sweep { get; init; }
    public int MaxSecondsPerWave { get; init; } = 300;
    /// <summary>How well the bots play (difficulty.md C1): perfect (the original bots), human-normal, novice.</summary>
    public BotProfile Profile { get; init; } = BotProfile.Perfect;
    /// <summary>Every player plays this character with its own starting kit; null = the content's <c>botWeapons</c> loadout.</summary>
    public string? Character { get; init; }
    /// <summary>Console lines run once at the start (a playtest scenario's setup: <c>run goto 4</c>, <c>give currency 300</c>).</summary>
    public string[] Console { get; init; } = [];
    /// <summary>The team's difficulty (<c>difficulty/…</c>, M4 Issue 4); null = the registry default.</summary>
    public string? Difficulty { get; init; }
}

/// <summary>One player at the end of one break (after that break's purchases): the run's totals so far.</summary>
public sealed record EconomyRow(string Setting, int Players, ulong Seed, int Wave, int Player, int Earned, int Spent, int Left,
                                int Level, int BestTier, bool Evolved, int Items, int Mutations, int Weapons,
                                string WaveId = "", int WaveTicks = 0, string Result = "", int RunTicks = 0,
                                float HpLost = 0, int Downs = 0, float BossHpLeft = -1, string RunOutcome = "",
                                string DamageBy = "", int ShopWeapons = 0, int ShopOnBuild = 0, int ShopFresh = 0, int ShopCards = 0, float Xp = 0);

/// <summary>
/// The economy simulator (M2 Issue 18; user request 2026-11-05): whole runs with the build-craft bots, recording the drop
/// side (currency and XP per kill, pickups, the wave-end split) against the growth side (prices, rerolls, fees, the
/// XP curve) per wave and per player, optionally sweeping one parameter. The CSV is for balance-analyst's own tools; the
/// Markdown summary is for reading.
/// </summary>
public static class EconomySim
{
    /// <summary>Run every sweep value × player count × seed. Content is reloaded per value, so data files never change.</summary>
    public static IReadOnlyList<EconomyRow> Run(string contentRoot, EconomyOptions o)
    {
        var rows = new List<EconomyRow>();
        double[] values = o.Sweep?.Values ?? [double.NaN];
        foreach (double v in values)
        {
            bool filePatch = o.Sweep != null && o.Sweep.Path.Contains(':');
            string root = filePatch ? PatchedCopy(contentRoot, o.Sweep!.Path, v) : contentRoot;
            LoadResult load = ContentLoader.Load(root);
            if (!load.Ok) throw new InvalidOperationException("content failed to load:\n" + load.Report);
            ContentSet content = load.Content!;
            string setting = "base";
            if (o.Sweep != null)
            {
                if (!filePatch) Apply(content, o.Sweep.Path, v);
                setting = $"{o.Sweep.Path}={v.ToString(CultureInfo.InvariantCulture)}";
            }
            foreach (int players in o.Players)
                for (int i = 0; i < o.Seeds; i++)
                    rows.AddRange(RunOne(content, o, players, o.FirstSeed + (ulong)i, setting));
        }
        return rows;
    }

    /// <summary>
    /// A temporary copy of the content folder with one numeric field set in one or more files (<c>a.json+b.json:path</c>,
    /// paths relative to the first pack folder that has the file). The data files themselves never change.
    /// </summary>
    public static string PatchedCopy(string contentRoot, string spec, double value)
    {
        int colon = spec.LastIndexOf(':');
        string[] files = spec[..colon].Split('+');
        string[] parts = spec[(colon + 1)..].Split('.');
        string dir = Path.Combine(Path.GetTempPath(), "evolve-econ-" + Guid.NewGuid().ToString("N")[..12]);
        CopyDir(contentRoot, dir);
        foreach (string file in files)
        {
            string? path = Directory.GetDirectories(dir).Select(pack => Path.Combine(pack, file)).FirstOrDefault(File.Exists);
            if (path == null) throw new ArgumentException($"'{file}': no such file in any content pack");
            JsonNode root = JsonNode.Parse(File.ReadAllText(path), documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true })!;
            JsonNode target = root;
            for (int i = 0; i < parts.Length - 1; i++)
                target = (int.TryParse(parts[i], out int k) ? target[k] : target[parts[i]]) ?? throw new ArgumentException($"'{spec}': no '{parts[i]}' in {file}");
            string last = parts[^1];
            if (int.TryParse(last, out int idx)) target[idx] = value;
            else if (target[last] is JsonValue) target[last] = value;
            else throw new ArgumentException($"'{spec}': '{last}' is not a number field in {file}");
            File.WriteAllText(path, root.ToJsonString());
        }
        return dir;
    }

    private static void CopyDir(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (string f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)));
        foreach (string d in Directory.GetDirectories(from)) CopyDir(d, Path.Combine(to, Path.GetFileName(d)));
    }

    /// <summary>Set one numeric field of a rules registry in memory (<c>progression.*</c> or <c>shop.*</c>, nested with dots).</summary>
    public static void Apply(ContentSet content, string path, double value)
    {
        var json = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = false };
        string[] parts = path.Split('.');
        if (parts.Length < 2) throw new ArgumentException($"'{path}': use progression.<field> or shop.<field>");
        JsonNode node = parts[0] switch
        {
            "progression" => JsonSerializer.SerializeToNode(content.Progression, json)!,
            "shop" => JsonSerializer.SerializeToNode(content.Shop, json)!,
            _ => throw new ArgumentException($"'{parts[0]}' isn't a sweepable registry (progression, shop)"),
        };
        JsonNode target = node;
        for (int i = 1; i < parts.Length - 1; i++) target = target[parts[i]] ?? throw new ArgumentException($"'{path}': no '{parts[i]}'");
        if (target[parts[^1]] is not JsonValue) throw new ArgumentException($"'{path}' is not a number field");
        target[parts[^1]] = value;
        if (parts[0] == "progression") content.SetProgression(node.Deserialize<ProgressionRulesDef>(json)!);
        else content.SetShop(node.Deserialize<ShopRulesDef>(json)!);
    }

    private static IEnumerable<EconomyRow> RunOne(ContentSet content, EconomyOptions o, int players, ulong seed, string setting)
    {
        o = o with { Run = o.Run ?? content.Defaults.EconomyRun };
        var session = new RunSession(content, new WorldSetup
        {
            PlayerCount = players, Run = o.Run, Seed = seed, Difficulty = o.Difficulty,
            PlayerCharacters = o.Character != null ? Enumerable.Repeat(o.Character, players).ToArray() : [],
            PlayerLoadouts = o.Character != null ? [] : Enumerable.Repeat(content.Defaults.BotWeapons, players).ToArray(),
        });
        if (o.God) session.Console("god all on");
        foreach (string line in o.Console)
            if (!session.Console(line).Ok) throw new ArgumentException($"console line '{line}' failed");
        World w = session.World;
        w.ExplainHits = false; // nobody reads hit breakdowns in a sweep
        var rows = new List<EconomyRow>();
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        int limit = o.MaxSecondsPerWave * SimConstants.TickRate * content.RunSlotCount(o.Run!);
        int recordedWave = Math.Max(-1, (w.Run?.WaveIndex ?? 0) - 1); // a console "run goto" starts later
        // Per wave and player: HP lost as a share of max HP (summed drops), downs (out or second wind), the boss's HP left.
        var hpLost = new float[SimConstants.MaxPlayers];
        var downs = new int[SimConstants.MaxPlayers];
        var lastHp = new float[SimConstants.MaxPlayers];
        var wasDown = new bool[SimConstants.MaxPlayers];
        float bossLeft = -1;
        var damageBy = new Dictionary<string, float>[SimConstants.MaxPlayers];
        for (int p = 0; p < SimConstants.MaxPlayers; p++) damageBy[p] = [];
        var defOf = new Dictionary<int, int>();
        for (int p = 0; p < players; p++) lastHp[p] = w.Hp(p);
        // Q-140 check: what each player's shop showed when the break opened (before the bots buy or reroll).
        var shop = new (int Weapons, int OnBuild, int Fresh, int Cards)[SimConstants.MaxPlayers];
        bool wasBreak = false;
        while (w.Tick < limit && w.Run is RunView run && run.Phase is RunPhase.Wave or RunPhase.Break)
        {
            if (w.InBreak && !wasBreak)
                for (int p = 0; p < players; p++) shop[p] = ShopShown(w, p);
            wasBreak = w.InBreak;
            BotBreak.Act(session);
            BotInput.Fill(w, commands, profile: o.Profile);
            foreach (EnemyState e in w.Enemies) defOf[e.Id] = e.Def;
            session.Step(commands);
            foreach (SimEvent ev in w.Events)
                if (ev.Type == SimEventType.PlayerHurt && ev.Amount > 0f && ev.Owner is >= 0 and < SimConstants.MaxPlayers)
                {
                    string src = ev.EntityId >= 0 && defOf.TryGetValue(ev.EntityId, out int def) ? w.Content.EnemyList[def].Id.Replace("enemy/", "") : "other";
                    damageBy[ev.Owner][src] = damageBy[ev.Owner].GetValueOrDefault(src) + ev.Amount / Math.Max(1f, w.MaxHp(ev.Owner));
                }
            if (w.Run is RunView mid && mid.Phase == RunPhase.Wave)
            {
                for (int p = 0; p < players; p++)
                {
                    float hp = w.Hp(p);
                    if (hp < lastHp[p]) hpLost[p] += (lastHp[p] - hp) / Math.Max(1f, w.MaxHp(p));
                    bool down = w.IsOut(p) || w.SecondWindTicksLeft(p) >= 0;
                    if (down && !wasDown[p]) downs[p]++;
                    wasDown[p] = down;
                }
                if (w.BossBar is BossBarView bar) bossLeft = bar.Hp / Math.Max(1f, bar.MaxHp);
            }
            for (int p = 0; p < players; p++) lastHp[p] = w.Hp(p);
            // A break just ended (the next wave started): record the wave before it, purchases included.
            if (w.Run is RunView now && now.Phase == RunPhase.Wave && now.WaveIndex > 0 && now.WaveIndex - 1 > recordedWave)
            {
                recordedWave = now.WaveIndex - 1;
                rows.AddRange(Snapshot(w, setting, players, seed, recordedWave + 1, hpLost, downs, bossLeft, "", damageBy, shop));
                Array.Clear(shop);
                for (int p = 0; p < SimConstants.MaxPlayers; p++) damageBy[p] = [];
                Array.Clear(hpLost);
                Array.Clear(downs);
                bossLeft = -1;
            }
        }
        if (w.Run is RunView end && end.Phase is RunPhase.Won or RunPhase.Lost && end.WaveIndex > recordedWave)
            rows.AddRange(Snapshot(w, setting, players, seed, end.WaveIndex + 1, hpLost, downs, bossLeft, end.Phase.ToString(), damageBy, shop));
        return rows;
    }

    /// <summary>
    /// Q-140: a player's shop as the break opens: weapon cards, how many are on-build (affinity plug-ins), how many show a
    /// value of the explore namespace the player holds none of, and all cards.
    /// </summary>
    private static (int Weapons, int OnBuild, int Fresh, int Cards) ShopShown(World w, int p)
    {
        HashSet<string> onBuild = w.OnBuildWeapons(p);
        string? ns = w.Content.Shop.Explore?.Namespace;
        var held = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < w.WeaponCount(p); i++) held.UnionWith(w.EffectiveTags(p, w.WeaponAt(p, i).Weapon));
        int weapons = 0, ob = 0, fresh = 0, cards = 0;
        foreach (ShopOffer? o in w.ShopOffers(p))
        {
            if (o is not ShopOffer so) continue;
            cards++;
            if (so.Kind != ShopOfferKind.Weapon) continue;
            weapons++;
            if (onBuild.Contains(so.Id)) ob++;
            if (ns != null)
            {
                var vals = w.Content.Weapon(so.Id).Tags.Where(t => t.StartsWith(ns + ":", StringComparison.Ordinal)).ToList();
                if (vals.Count > 0 && !vals.Any(held.Contains)) fresh++;
            }
        }
        return (weapons, ob, fresh, cards);
    }

    private static IEnumerable<EconomyRow> Snapshot(World w, string setting, int players, ulong seed, int wave,
                                                    float[] hpLost, int[] downs, float bossLeft, string outcome, Dictionary<string, float>[] damageBy,
                                                    (int Weapons, int OnBuild, int Fresh, int Cards)[] shop)
    {
        for (int p = 0; p < players; p++)
        {
            int best = 0;
            bool evolved = false;
            for (int i = 0; i < w.WeaponCount(p); i++)
            {
                WeaponSlot s = w.WeaponAt(p, i);
                evolved |= Array.IndexOf(w.Content.WeaponList[s.Weapon].Tags, EngineTags.TierEvolved) >= 0;
                best = Math.Max(best, s.Tier);
            }
            SlotOutcome o = wave - 1 < w.SlotOutcomes.Count ? w.SlotOutcomes[wave - 1] : default;
            yield return new EconomyRow(setting, players, seed, wave, p + 1, w.CurrencyEarned(p), w.CurrencySpent(p), w.Currency(p),
                w.Level(p), best, evolved, w.Items(p).Count, w.Mutations(p).Count, w.WeaponCount(p),
                w.WaveIdAt(wave - 1), o.Ticks, o.Result.ToString(), w.RunTicks, hpLost[p], downs[p], bossLeft, outcome,
                string.Join(";", damageBy[p].OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => string.Create(CultureInfo.InvariantCulture, $"{kv.Key}={kv.Value:0.####}"))),
                shop[p].Weapons, shop[p].OnBuild, shop[p].Fresh, shop[p].Cards, w.XpEarned(p));
        }
    }

    public static string ToCsv(IEnumerable<EconomyRow> rows)
    {
        var sb = new StringBuilder("setting,players,seed,wave,player,earned,spent,left,level,best_tier,evolved,items,mutations,weapons,wave_id,wave_s,result,hp_lost,downs,boss_hp_left,run_outcome,shop_weapons,shop_on_build,shop_fresh,shop_cards,xp\n");
        foreach (EconomyRow r in rows)
            sb.Append(CultureInfo.InvariantCulture, $"{r.Setting},{r.Players},{r.Seed},{r.Wave},{r.Player},{r.Earned},{r.Spent},{r.Left},{r.Level},{r.BestTier},{(r.Evolved ? 1 : 0)},{r.Items},{r.Mutations},{r.Weapons},{r.WaveId},{r.WaveTicks / (double)SimConstants.TickRate:0.0},{r.Result},{r.HpLost:0.00},{r.Downs},{r.BossHpLeft:0.00},{r.RunOutcome},{r.ShopWeapons},{r.ShopOnBuild},{r.ShopFresh},{r.ShopCards},{r.Xp:0.0}\n");
        return sb.ToString();
    }

    /// <summary>Per setting × player count: per-wave averages (per player), then when tiers and fusion first happen.</summary>
    public static string ToMarkdown(IReadOnlyList<EconomyRow> rows, EconomyOptions o)
    {
        string F(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);
        var sb = new StringBuilder();
        sb.AppendLine($"# Economy simulation: {o.Run}, {o.Seeds} seeds, {o.Profile.Id} bots{(o.God ? " (god mode)" : "")}, {(o.Character ?? "default bot loadout")}{(o.Console.Length > 0 ? ", console: " + string.Join(" · ", o.Console) : "")}");
        sb.AppendLine();
        sb.AppendLine("Per player, at the end of each break (after that break's purchases). Earned = pickups + wave-end split + sales + refunds + grants.");
        foreach (var group in rows.GroupBy(r => (r.Setting, r.Players)))
        {
            sb.AppendLine();
            sb.AppendLine($"## {group.Key.Setting} · {group.Key.Players}P");
            sb.AppendLine();
            sb.AppendLine("| Wave | Earned | Spent | Left | Level | XP | T2+ owned | Fused | HP lost | Downs |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            foreach (var wave in group.GroupBy(r => r.Wave).OrderBy(x => x.Key))
            {
                var list = wave.ToList();
                sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
                    $"| {wave.Key} | {F(list.Average(r => r.Earned))} | {F(list.Average(r => r.Spent))} | {F(list.Average(r => r.Left))} | {F(list.Average(r => r.Level))} | {list.Average(r => r.Xp):0} | {list.Count(r => r.BestTier >= 2) * 100 / Math.Max(1, list.Count)}% | {list.Count(r => r.Evolved) * 100 / Math.Max(1, list.Count)}% | {list.Average(r => r.HpLost) * 100:0}% | {F(list.Average(r => r.Downs))} |"));
            }
            // Per (seed, player): the first wave each milestone happened.
            var runs = group.GroupBy(r => (r.Seed, r.Player)).ToList();
            double? First(Func<EconomyRow, bool> hit)
            {
                var waves = runs.Select(rs => rs.Where(hit).Select(r => (double?)r.Wave).Min()).Where(x => x != null).ToList();
                return waves.Count == 0 ? null : waves.Average();
            }
            string Ms(double? v) => v is double d ? F(d) : "never";
            sb.AppendLine();
            sb.AppendLine($"First T2 weapon: wave {Ms(First(r => r.BestTier >= 2))} · first T3: wave {Ms(First(r => r.BestTier >= 3))} · first fusion: wave {Ms(First(r => r.Evolved))} · runs: {runs.Count}");
            // Q-140 check (shop.json affinity / explore / pity): what the shops showed as each break opened.
            var shops = group.Where(r => r.ShopCards > 0).ToList();
            if (shops.Count > 0)
            {
                int longest = 0;
                foreach (var rs in runs)
                {
                    int dry = 0;
                    foreach (EconomyRow r in rs.Where(r => r.ShopCards > 0).OrderBy(r => r.Wave))
                    {
                        dry = r.ShopOnBuild > 0 ? 0 : dry + 1;
                        longest = Math.Max(longest, dry);
                    }
                }
                double share = shops.Sum(r => r.ShopOnBuild) / (double)Math.Max(1, shops.Sum(r => r.ShopWeapons));
                sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
                    $"Shops (Q-140): on-build weapon cards {share * 100:0}% of weapon cards · shops with an on-build card {shops.Count(r => r.ShopOnBuild > 0) * 100 / shops.Count}% · with a new-family card {shops.Count(r => r.ShopFresh > 0) * 100 / shops.Count}% · longest run of shops with nothing on-build: {longest}"));
            }
            // M3 Issue 17: time per fight (median over seeds) by the wave that played, fails at the hard limit, and the run total.
            var fights = group.Where(r => r.Player == 1 && r.WaveId.Length > 0).ToList();
            if (fights.Count == 0) continue;
            static double Median(List<double> v) { v.Sort(); return v.Count == 0 ? 0 : v.Count % 2 == 1 ? v[v.Count / 2] : (v[v.Count / 2 - 1] + v[v.Count / 2]) / 2; }
            sb.AppendLine();
            sb.AppendLine("| Slot | Wave | Played | Median s | Max s | Failed (hard limit) | Boss HP left (median) |");
            sb.AppendLine("|---|---|---|---|---|---|---|");
            foreach (var slot in fights.GroupBy(r => (r.Wave, r.WaveId)).OrderBy(x => x.Key.Wave).ThenBy(x => x.Key.WaveId, StringComparer.Ordinal))
            {
                var secs = slot.Select(r => r.WaveTicks / (double)SimConstants.TickRate).ToList();
                sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
                    $"| {slot.Key.Wave} | {slot.Key.WaveId} | {slot.Count()} | {F(Median(secs))} | {F(secs.Max())} | {slot.Count(r => r.Result == nameof(SlotResult.Failed))} | {(slot.Any(r => r.BossHpLeft >= 0) ? $"{Median(slot.Where(r => r.BossHpLeft >= 0).Select(r => (double)r.BossHpLeft * 100).ToList()):0}%" : "")} |"));
            }
            // Damage taken by source (share of max HP per player per wave, averaged over the waves played).
            sb.AppendLine();
            sb.AppendLine("Damage taken by source (max-HP shares per player-wave): " + string.Join(" · ", group
                .GroupBy(r => r.Wave).OrderBy(x => x.Key).Select(wv =>
                {
                    var list = wv.ToList();
                    var top = list.SelectMany(r => r.DamageBy.Split(';', StringSplitOptions.RemoveEmptyEntries)).Select(x => x.Split('='))
                        .GroupBy(kv => kv[0]).Select(g => (Key: g.Key, Share: g.Sum(kv => float.Parse(kv[1], CultureInfo.InvariantCulture)) / list.Count)).OrderByDescending(x => x.Share).Take(4);
                    return $"W{wv.Key} " + string.Join(", ", top.Select(t => string.Create(CultureInfo.InvariantCulture, $"{t.Key} {t.Share * 100:0}%")));
                })));
            var fightTotals = fights.GroupBy(r => r.Seed).Select(g => g.Sum(r => r.WaveTicks) / (double)SimConstants.TickRate).ToList();
            var runTotals = fights.GroupBy(r => r.Seed).Select(g => g.Max(r => r.RunTicks) / (double)SimConstants.TickRate).ToList();
            int complete = fights.GroupBy(r => r.Seed).Count(g => g.Count() == g.Max(r => r.Wave));
            int lost = group.Where(r => r.Player == 1).Count(r => r.RunOutcome == nameof(RunPhase.Lost));
            sb.AppendLine();
            sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
                $"Fight time per run: median {F(Median(fightTotals))} s (min {F(fightTotals.Min())}, max {F(fightTotals.Max())}) · run time incl. bot breaks: median {F(Median(runTotals))} s · runs reaching the end: {complete}/{fightTotals.Count} · runs lost: {lost}/{fightTotals.Count}"));
        }
        return sb.ToString();
    }
}
