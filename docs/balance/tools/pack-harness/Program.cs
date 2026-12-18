using System.Globalization;
using System.Reflection;
using Evolve.Core.Bots;
using Evolve.Core.Content;
using Evolve.Core.Encounters;
using Evolve.Core.Replay;
using Evolve.Core.Runs;
using Evolve.Core.Simulation;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
string Root = Path.Combine(Environment.CurrentDirectory, "game", "content"); // run from the repo root, or set EVOLVE_CONTENT
string root = Environment.GetEnvironmentVariable("EVOLVE_CONTENT") ?? Root;
var load = ContentLoader.Load(root);
if (!load.Ok) { Console.WriteLine(load.Report); return 2; }
ContentSet content = load.Content!;
var hpField = typeof(World).GetField("_hp", BindingFlags.NonPublic | BindingFlags.Instance)!;

string mode = args[0];
if (mode == "pack") return Pack(args[1], int.Parse(args[2]), int.Parse(args[3]), args.Length > 4 ? args[4] : "human-normal", args.Length > 5 ? int.Parse(args[5]) : 12);
if (mode == "heal") return Heal(args);
if (mode == "wave") return WaveDps(args);
if (mode == "s4") return S4(int.Parse(args[1]), int.Parse(args[2]), args.Length > 3 ? int.Parse(args[3]) : 300);
return 2;

// 2026-12-15 (N1 Issue 24, interactions.md §8 S-4): s4 <seconds> <seeds> [crawlers]
// 4P, god mode: P1 Cryo Failure (Security SMG), P2-P4 Bone Saw T4 + Galvanic + Ionized + Synapse Relay (Volt 3), crawlers
// topped up to the count around the team. Pass: no effect-queue carry-over lasting > 1 tick; <= 2 Shatters/s per target.
int S4(int seconds, int seeds, int crowd)
{
    int shatter = -1;
    for (int r = 0; r < content.Reactions.Count; r++) if (content.Reactions[r].Id == "reaction/shatter") shatter = r;
    Console.WriteLine($"S-4 {seconds}s x {seeds} seeds, {crowd} crawlers");
    Console.WriteLine("| seed | reactions/s | shatters/s | max shatters/s/target | longest carry-over (ticks) | queue peak | dropped | team DPS |");
    Console.WriteLine("|---|---|---|---|---|---|---|---|");
    for (int s = 1; s <= seeds; s++)
    {
        var session = new RunSession(content, new WorldSetup
        {
            PlayerCount = 4, Seed = (ulong)s,
            PlayerCharacters = ["character/cryo-failure", "character/baseline", "character/baseline", "character/baseline"],
            PlayerLoadouts = [["weapon/security-smg"], [], [], []],
        });
        World w = session.World;
        w.ExplainHits = false;
        session.Console("god all on");
        for (int p = 2; p <= 4; p++)
        {
            while (w.WeaponCount(p - 1) > 0) w.RemoveWeapon(p - 1, 0);
            var g = session.Console($"give weapon weapon/bone-saw {p} 4"); if (!g.Ok) throw new Exception(g.ToString());
            foreach (string m in new[] { "galvanic-serum", "ionized-serum", "synapse-relay" })
            { var r = session.Console($"give mutation mutation/{m} {p}"); if (!r.Ok) throw new Exception(r.ToString()); }
        }
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        int total = seconds * SimConstants.TickRate, spawnI = 0, run = 0, longest = 0, reactions = 0, shatters = 0;
        double dmg = 0;
        var perTarget = new Dictionary<int, Queue<int>>();
        int maxPerTarget = 0;
        var added = new int[32];
        for (int t = 0; t < total; t++)
        {
            for (int k = 0; k < 20 && w.Enemies.Length < crowd; k++, spawnI++)
            {
                double a = (spawnI * 2.399963) % (2 * Math.PI), rad = 3 + (spawnI % 9);
                float ex = Math.Clamp((float)(Math.Cos(a) * rad), -w.Arena.HalfWidth + 1f, w.Arena.HalfWidth - 1f);
                float ey = Math.Clamp((float)(Math.Sin(a) * rad), -w.Arena.HalfDepth + 1f, w.Arena.HalfDepth - 1f);
                w.SpawnEnemy("enemy/crawler", ex, ey);
            }
            BotInput.Fill(w, commands, profile: BotProfile.ByName("human-normal"));
            session.Step(commands);
            run = w.EffectQueue.CarriedOver > 0 ? run + 1 : 0;
            longest = Math.Max(longest, run);
            foreach (SimEvent ev in w.Events)
            {
                if (ev.Owner >= 0 && ev.Type is SimEventType.Hit or SimEventType.StatusTick) dmg += ev.Amount;
                if (ev.Type == SimEventType.StatusAdded && ev.Owner >= 0) added[ev.Owner * 8 + Math.Min(6, ev.Flags)]++;
                if (ev.Type == SimEventType.Hit && ev.Owner >= 0) added[ev.Owner * 8 + 7]++;
                if (ev.Type != SimEventType.Reaction) continue;
                reactions++;
                if ((int)ev.Amount != shatter) continue;
                shatters++;
                if (!perTarget.TryGetValue(ev.EntityId, out var q)) perTarget[ev.EntityId] = q = new Queue<int>();
                q.Enqueue(t);
                while (q.Peek() <= t - SimConstants.TickRate) q.Dequeue();
                maxPerTarget = Math.Max(maxPerTarget, q.Count);
            }
        }
        if (Environment.GetEnvironmentVariable("S4_DEBUG") != null)
            for (int p = 0; p < 4; p++) Console.WriteLine($"  P{p + 1} {w.WeaponId(p)} {string.Join(",", w.Mutations(p))} stacks added by status (last = hits): {string.Join(" ", Enumerable.Range(0, 8).Select(i => added[p * 8 + i]))}");
        Console.WriteLine($"| {s} | {reactions / (double)seconds:0.0} | {shatters / (double)seconds:0.0} | {maxPerTarget} | {longest} | {w.EffectQueue.PeakPending} | {w.EffectQueue.DroppedByDepth + w.EffectQueue.DroppedByCap} | {dmg / seconds:0} |");
    }
    return 0;
}

// 2026-11-25 (idle cone fallback): wave <players> <seeds> <wave,wave> <cfg> [firstSeed]
// cfg lines: label | weapon | base profile | knobs or - | patches or -   (patches: file.json:json.path=v;file.json:json.path=v)
// Every player carries only that weapon (tier 1 or evolved as listed); god mode; a real wave per seed from WorldSetup.Wave.
// eDPS = Hit + StatusTick damage by players / players / wave seconds (overkill included), averaged over seeds, per wave.
int WaveDps(string[] a)
{
    int players = int.Parse(a[1]), seeds = int.Parse(a[2]);
    string[] waves = a[3].Split(',').Select(x => x.StartsWith("wave/") ? x : "wave/" + x).ToArray();
    ulong first = a.Length > 5 ? ulong.Parse(a[5]) : 1UL;
    Console.WriteLine($"wave eDPS {players}P, seeds {first}-{first + (ulong)seeds - 1}, waves {string.Join(",", waves)}");
    Console.WriteLine("| label | " + string.Join(" | ", waves.Select(x => x.Replace("wave/", ""))) + " | mean | sd(seed means) |");
    Console.WriteLine("|---|" + string.Concat(waves.Select(_ => "---|")) + "---|---|");
    foreach (string raw in File.ReadAllLines(a[4]))
    {
        if (raw.Trim().Length == 0 || raw.TrimStart().StartsWith('#')) continue;
        string[] c = raw.Split('|').Select(x => x.Trim()).ToArray();
        string label = c[0], weapon = "weapon/" + c[1];
        BotProfile prof = BotProfile.ByName(c[2]);
        if (c[3] != "-") prof = BotProfile.With(prof, c[3]);
        ContentSet cs = content;
        if (c.Length > 4 && c[4] != "-")
        {
            string r = root;
            foreach (string patch in c[4].Split(';'))
            {
                int eq = patch.LastIndexOf('=');
                r = EconomySim.PatchedCopy(r, patch[..eq], double.Parse(patch[(eq + 1)..]));
            }
            var l = ContentLoader.Load(r);
            if (!l.Ok) { Console.WriteLine(l.Report); return 2; }
            cs = l.Content!;
        }
        var perWave = new List<double>();
        var perSeed = new double[seeds];
        foreach (string wave in waves)
        {
            double sum = 0;
            for (int i = 0; i < seeds; i++)
            {
                var session = new RunSession(cs, new WorldSetup
                {
                    PlayerCount = players, Seed = first + (ulong)i, Wave = wave,
                    PlayerLoadouts = Enumerable.Repeat(new[] { weapon }, players).ToArray(),
                });
                World w = session.World;
                w.ExplainHits = false;
                session.Console("god all on");
                var commands = new PlayerCommand[SimConstants.MaxPlayers];
                double dmg = 0;
                int limit = 300 * SimConstants.TickRate;
                while (w.Tick < limit && (w.Wave?.Status ?? ObjectiveStatus.Running) == ObjectiveStatus.Running)
                {
                    BotInput.Fill(w, commands, profile: prof);
                    session.Step(commands);
                    foreach (SimEvent ev in w.Events)
                        if (ev.Owner >= 0 && ev.Owner < players && ev.Type is SimEventType.Hit or SimEventType.StatusTick) dmg += ev.Amount;
                }
                double e = dmg / players / (w.Tick / (double)SimConstants.TickRate);
                sum += e; perSeed[i] += e / waves.Length;
            }
            perWave.Add(sum / seeds);
        }
        double mean = perSeed.Average(), sd = Math.Sqrt(perSeed.Select(x => (x - mean) * (x - mean)).Sum() / Math.Max(1, seeds - 1));
        Console.WriteLine($"| {label} | " + string.Join(" | ", perWave.Select(x => x.ToString("0.00"))) + $" | {mean:0.00} | {sd:0.00} |");
    }
    return 0;
}

// Config lines: label | loadout (a,b) | character or - | mutations (a+b) or - | level | tier
int Pack(string cfgFile, int seconds, int seeds, string profileName, int K)
{
    BotProfile prof = BotProfile.ByName(profileName);
    string[] mix = (Environment.GetEnvironmentVariable("PACK_MIX") ?? "crawler,crawler,guard,crawler,lunger,crawler,guard,crawler").Split(',');
    Console.WriteLine($"pack {seconds}s x {seeds} seeds, {prof.Id}, K={K}");
    Console.WriteLine("| label | DPS | kills/min | dmg taken/s | dps sd | dashes/min |");
    Console.WriteLine("|---|---|---|---|---|---|");
    foreach (string raw in File.ReadAllLines(cfgFile))
    {
        if (raw.Trim().Length == 0 || raw.TrimStart().StartsWith('#')) continue;
        string[] c = raw.Split('|').Select(x => x.Trim()).ToArray();
        string label = c[0];
        string[] loadout = c[1].Split(',').Select(w => "weapon/" + w.Trim()).ToArray();
        string? ch = c[2] == "-" ? null : "character/" + c[2];
        string[] muts = c[3] == "-" ? [] : c[3].Split('+');
        int level = int.Parse(c[4]); int tier = int.Parse(c[5]);
        BotProfile cprof = c.Length > 6 && c[6] != "-" ? BotProfile.With(prof, c[6]) : prof;
        double dashEvery = c.Length > 7 ? double.Parse(c[7]) : 0;
        var dps = new List<double>(); double kills = 0, taken = 0, dashTot = 0;
        for (int s = 1; s <= seeds; s++)
        {
            var session = new RunSession(content, new WorldSetup
            {
                PlayerCount = 1, Seed = (ulong)s,
                PlayerCharacters = ch != null ? [ch] : [],
                PlayerLoadouts = [loadout],
            });
            World w = session.World;
            w.ExplainHits = false;
            if (tier > 1)
            {
                while (w.WeaponCount(0) > 0) w.RemoveWeapon(0, 0);
                foreach (string wid in loadout) { var r = session.Console($"give weapon {wid} 1 {tier}"); if (!r.Ok) throw new Exception(r.ToString()); }
            }
            for (int l = 0; l < level; l++) session.Console("level 1");
            foreach (string m in muts) { var r = session.Console($"give mutation {m} 1"); if (!r.Ok) throw new Exception(r.ToString()); }
            var commands = new PlayerCommand[SimConstants.MaxPlayers];
            int spawnI = 0; double dmg = 0; int k = 0; double tk = 0; int dashes = 0;
            float[] hp = (float[])hpField.GetValue(w)!;
            int total = seconds * SimConstants.TickRate;
            for (int t = 0; t < total; t++)
            {
                if (w.Enemies.Length < K && t % 6 == 0)
                {
                    (float px, float py) = w.Position(0);
                    double a = (spawnI * 2.399963) % (2 * Math.PI);
                    float ex = px + (float)(Math.Cos(a) * 8.5), ey = py + (float)(Math.Sin(a) * 8.5);
                    ex = Math.Clamp(ex, -w.Arena.HalfWidth + 1f, w.Arena.HalfWidth - 1f);
                    ey = Math.Clamp(ey, -w.Arena.HalfDepth + 1f, w.Arena.HalfDepth - 1f);
                    w.SpawnEnemy("enemy/" + mix[spawnI % mix.Length], ex, ey);
                    spawnI++;
                }
                BotInput.Fill(w, commands, profile: cprof);
                if (dashEvery > 0 && t % (int)(dashEvery * SimConstants.TickRate) == 37)
                {
                    PlayerCommand pc = commands[0];
                    float mx = pc.MoveX, my = pc.MoveY;
                    if (mx == 0 && my == 0) { mx = 1; }
                    commands[0] = new PlayerCommand(mx, my, pc.AimX, pc.AimY, pc.Buttons | (uint)Evolve.Core.Input.CommandButtons.Dash);
                }
                session.Step(commands);
                foreach (SimEvent ev in w.Events)
                {
                    if (ev.Type == SimEventType.Dash && ev.Owner == 0 && t >= 5 * SimConstants.TickRate) dashes++;
                    if (ev.Owner != 0) continue;
                    if (t < 5 * SimConstants.TickRate) continue; // warm-up
                    if (ev.Type is SimEventType.Hit or SimEventType.StatusTick) dmg += ev.Amount;
                    else if (ev.Type == SimEventType.Kill) k++;
                    else if (ev.Type == SimEventType.PlayerHurt) tk += ev.Amount;
                }
                if (w.IsOut(0)) throw new Exception("player out");
                hp[0] = w.MaxHp(0); // never dies; on-hurt still fires
            }
            double secs = seconds - 5;
            dps.Add(dmg / secs); kills += k / secs * 60; taken += tk / secs; dashTot += dashes / secs * 60;
        }
        double mean = dps.Average(), sd = Math.Sqrt(dps.Select(x => (x - mean) * (x - mean)).Sum() / Math.Max(1, dps.Count - 1));
        Console.WriteLine($"| {label} | {mean:0.0} | {kills / seeds:0.0} | {taken / seeds:0.00} | {sd:0.0} | {dashTot / seeds:0.0} |");
    }
    return 0;
}

// heal <players> <seeds> <profile> [character] [path=value ...]
int Heal(string[] a)
{
    int players = int.Parse(a[1]), seeds = int.Parse(a[2]);
    BotProfile prof = BotProfile.ByName(a[3]);
    string ch = a.Length > 4 ? a[4] : "character/baseline";
    for (int i = 5; i < a.Length; i++) { var kv = a[i].Split('='); EconomySim.Apply(content, kv[0], double.Parse(kv[1])); }
    var agg = new Dictionary<int, double[]>();
    for (int s = 1; s <= seeds; s++)
    {
        var session = new RunSession(content, new WorldSetup { PlayerCount = players, Run = "run/biome-1", Seed = (ulong)s, PlayerCharacters = Enumerable.Repeat(ch, players).ToArray() });
        World w = session.World; w.ExplainHits = false;
        var commands = new PlayerCommand[SimConstants.MaxPlayers];
        int limit = 300 * SimConstants.TickRate * content.RunSlotCount("run/biome-1");
        var elite = new Dictionary<int, bool>();
        var seenHeal = new HashSet<int>();
        double kills = 0, ek = 0, drops = 0, col = 0, healed = 0, lost = 0, downs = 0; int waveTicks = 0;
        var lastHp = new float[4]; var wasDown = new bool[4];
        for (int p = 0; p < players; p++) lastHp[p] = w.Hp(p);
        int curWave = -1;
        void Flush(int wv)
        {
            if (!agg.TryGetValue(wv, out var v)) agg[wv] = v = new double[10];
            v[0]++; v[1] += kills; v[2] += ek; v[3] += drops; v[4] += col; v[5] += healed / players; v[6] += lost / players; v[7] += downs / players; v[8] += waveTicks / (double)SimConstants.TickRate;
        }
        while (w.Tick < limit && w.Run is RunView run && run.Phase is RunPhase.Wave or RunPhase.Break)
        {
            BotBreak.Act(session);
            BotInput.Fill(w, commands, profile: prof);
            foreach (EnemyState e in w.Enemies) elite[e.Id] = e.Elite >= 0;
            if (run.Phase == RunPhase.Wave && run.WaveIndex != curWave)
            {
                if (curWave >= 0) Flush(curWave);
                curWave = run.WaveIndex; kills = ek = drops = col = healed = lost = downs = 0; waveTicks = 0;
            }
            session.Step(commands);
            if (!(w.Run is RunView r2 && r2.Phase == RunPhase.Wave)) { for (int p = 0; p < players; p++) lastHp[p] = w.Hp(p); continue; }
            waveTicks++;
            foreach (SimEvent ev in w.Events)
            {
                if (ev.Type == SimEventType.Kill) { kills++; if (elite.GetValueOrDefault(ev.EntityId)) ek++; }
                if (ev.Type == SimEventType.HealPickup) { col++; healed += ev.Amount / w.MaxHp(Math.Max(0, ev.Owner)); }
            }
            foreach (HealPickupState h in w.HealPickups) if (seenHeal.Add(h.Id)) drops++;
            for (int p = 0; p < players; p++)
            {
                float hp = w.Hp(p);
                if (hp < lastHp[p]) lost += (lastHp[p] - hp) / w.MaxHp(p);
                bool down = w.IsOut(p) || w.SecondWindTicksLeft(p) >= 0;
                if (down && !wasDown[p]) downs++;
                wasDown[p] = down; lastHp[p] = hp;
            }
        }
        if (curWave >= 0) Flush(curWave);
    }
    Console.WriteLine($"heal sweep {players}P {seeds} seeds {prof.Id} {ch}: " + string.Join(" ", a.Skip(5)));
    Console.WriteLine("| Wave | runs | kills | elite kills | heals dropped | collected | HP healed/player | HP lost/player | downs/player | s |");
    Console.WriteLine("|---|---|---|---|---|---|---|---|---|---|");
    foreach (var (wv, v) in agg.OrderBy(x => x.Key))
        Console.WriteLine($"| {wv + 1} | {v[0]} | {v[1] / v[0]:0.0} | {v[2] / v[0]:0.00} | {v[3] / v[0]:0.00} | {v[4] / v[0]:0.00} | {v[5] / v[0] * 100:0}% | {v[6] / v[0] * 100:0}% | {v[7] / v[0]:0.00} | {v[8] / v[0]:0.0} |");
    return 0;
}
