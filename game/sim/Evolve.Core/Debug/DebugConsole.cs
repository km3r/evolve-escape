using System;
using System.Collections.Generic;
using System.Globalization;
using Evolve.Core.Simulation;

namespace Evolve.Core.Debug;

/// <summary>The outcome of one console line. When <see cref="Ok"/> is false, nothing in the world changed.</summary>
public readonly record struct DebugResult(bool Ok, string Output);

/// <summary>
/// The debug console (PRD module 13, M0 Issue 12). Each line is a sim command: <c>RunSession.Console</c> runs it between
/// ticks and records it in the replay, so it behaves the same in Godot, headless and on playback. Every line is parsed
/// and checked in full before anything changes. Slots are written 1-4 (P1-P4).
/// </summary>
public static class DebugConsole
{
    public const string Usage =
        "commands:\n" +
        "  spawn <enemy> [count] [x y]     e.g. spawn crawler 20  (default: 6 u above P1)\n" +
        "  spawn <enemy> [count] [x y] elite <trait>   e.g. spawn brute 1 elite armored\n" +
        "  give weapon <id> [slot] [tier]  add a weapon to a player's free weapon slot (default P1, tier 1)\n" +
        "  drop weapon <n> [slot]          remove a player's n-th weapon (1-based; default P1)\n" +
        "  strip [slot|all]                take a player's weapons, items and mutations (default P1)\n" +
        "  drop heal [x y]                 a heal pickup (default 2 u right of P1)\n" +
        "  give item <id> [slot]           give a player an item (default P1)\n" +
        "  give mutation <id> [slot]       give a mutation (an implant replaces the one in its slot, no confirm)\n" +
        "  give xp <n> [slot]              XP (level-ups queue picks)\n" +
        "  give currency <n> [slot]        currency (negative takes it)\n" +
        "  level [slot]                    one level up (default P1)\n" +
        "  god [slot|all] [on|off]         toggle god mode (default P1, toggle)\n" +
        "  zone acid <x> <y> <w> <d> [dmg]  a hostile acid strip (debug; default 10 per tick)\n" +
        "  wave win|lose                   end the current wave now (runs go to the break, or end)\n" +
        "  wave time <s>                   set the running wave's clock to s seconds (limits, bonus, Survive timer)\n" +
        "  run goto <n>                    win every wave up to run slot n (1-based) and start it (votes resolve as usual)\n" +
        "  out <slot>                      put a player out now (2P+ runs: leaves a revive marker)\n" +
        "  revive <slot>                   bring an out player back now (full HP, no charge spent)\n" +
        "  leave <slot>                    continue without that player for the rest of the run\n" +
        "  charges <n>                     set the team's revive charges\n" +
        "  hp <slot> <n>                   set a player's HP (1 up to their max)\n" +
        "  vote <p> <n>                    in a break: vote for branch n of the next choice point (0 clears)\n" +
        "  branch force <n>                in a break: the next choice point plays branch n\n" +
        "  boss phase <n>                  the boss drops to phase n's threshold now (1-based; breather and cue as usual)\n" +
        "  tune                            list the live tuning knobs and their values (playtest)\n" +
        "  tune <knob> <value>             scale a difficulty knob from now on, e.g. tune enemyHp 1.2 (1 = untuned)\n" +
        "  tune reset                      clear every live knob\n" +
        "  seed                            show the seed\n" +
        "  seed <n>                        restart every random stream from seed n\n" +
        "  help";

    private const int MaxSpawn = 500;

    public static DebugResult Execute(World world, string line)
    {
        string[] t = line.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (t.Length == 0) return Fail("empty command");
        return t[0].ToLowerInvariant() switch
        {
            "help" => new DebugResult(true, Usage),
            "spawn" => Spawn(world, t),
            "give" when t.Length > 3 && t[3] == "all" => GiveAll(world, t),
            "give" => Give(world, t),
            "drop" => Drop(world, t),
            "strip" => Strip(world, t),
            "god" => God(world, t),
            "seed" => Seed(world, t),
            "zone" => Zone(world, t),
            "wave" when t.Length == 3 && t[1] == "time" => WaveTime(world, t),
            "wave" => Wave(world, t),
            "run" => RunGoto(world, t),
            "level" => LevelUp(world, t),
            "vote" => Vote(world, t),
            "branch" => Branch(world, t),
            "out" => SetOut(world, t, true),
            "revive" => SetOut(world, t, false),
            "charges" => Charges(world, t),
            "hp" => SetHp(world, t),
            "leave" => Leave(world, t),
            "boss" => BossPhase(world, t),
            "tune" => Tune(world, t),
            _ => Fail($"unknown command '{t[0]}'"),
        };
    }

    /// <summary><c>give &lt;what&gt; &lt;id&gt; all [n]</c>: the same for every player in the run (playtest scenarios); the first failure stops it.</summary>
    private static DebugResult GiveAll(World world, string[] t)
    {
        DebugResult r = Fail("nobody is playing");
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (!world.IsActive(p)) continue;
            string[] one = [.. t];
            one[3] = (p + 1).ToString(CultureInfo.InvariantCulture);
            r = Give(world, one);
            if (!r.Ok) return r;
        }
        return r;
    }

    /// <summary><c>boss phase &lt;n&gt;</c> (N1 Issue 8): the living boss crosses into phase n (1-based) now. <c>boss kill &lt;n&gt;</c>: the nth living boss dies.</summary>
    private static DebugResult BossPhase(World world, string[] t)
    {
        if (t.Length == 3 && t[1] == "kill" && int.TryParse(t[2], out int k))
            return world.ForceBossDeath(k) ? new DebugResult(true, $"boss {k} dies") : Fail($"no living boss {k}");
        if (t.Length != 3 || t[1] != "phase" || !int.TryParse(t[2], out int n) || n < 1) return Fail("boss phase <n, 1-based>");
        return world.ForceBossPhase(n - 1) ? new DebugResult(true, $"boss phase {n}") : Fail($"no living boss before phase {n}");
    }

    /// <summary><c>vote &lt;p&gt; &lt;branch&gt;</c>: vote for branch n (1-based; 0 clears) of the upcoming choice point.</summary>
    private static DebugResult Vote(World world, string[] t)
    {
        if (t.Length != 3 || !int.TryParse(t[1], out int p) || !int.TryParse(t[2], out int b)) return Fail("vote <player 1-4> <branch, 1-based; 0 clears>");
        if (p is < 1 or > 4 || !world.IsActive(p - 1)) return Fail($"no player {p}");
        Runs.ActionResult r = world.CastVote(p - 1, b - 1);
        return r.Ok ? new DebugResult(true, b == 0 ? $"P{p} cleared their vote" : $"P{p} votes for branch {b}") : Fail(r.Reason ?? "can't vote");
    }

    /// <summary><c>branch force &lt;n&gt;</c>: the upcoming choice point plays branch n (1-based), whatever the votes.</summary>
    private static DebugResult Branch(World world, string[] t)
    {
        if (t.Length != 3 || t[1] != "force" || !int.TryParse(t[2], out int b)) return Fail("branch force <n, 1-based>");
        return world.ForceBranch(b - 1) ? new DebugResult(true, $"the next choice plays branch {b}") : Fail("no such branch (or no choice point after this break)");
    }

    /// <summary><c>out &lt;slot&gt;</c> / <c>revive &lt;slot&gt;</c> (M5 Issue 2): force a down or a return.</summary>
    private static DebugResult SetOut(World world, string[] t, bool isOut)
    {
        if (t.Length != 2 || !TrySlot(world, t, 1, out int slot, out string? error)) return Fail(isOut ? "out <slot 1-4>" : "revive <slot 1-4>");
        if (world.HasLeft(slot)) return Fail($"P{slot + 1} left the run");
        if (world.IsOut(slot) == isOut) return Fail($"P{slot + 1} is already {(isOut ? "out" : "up")}");
        if (isOut) world.ForceOut(slot);
        else world.SetPlayerOut(slot, false);
        return new DebugResult(true, $"P{slot + 1} is {(isOut ? "out" : "back up")}");
    }

    /// <summary><c>leave &lt;slot&gt;</c> (M5 Issue 8): continue without that player for the rest of the run.</summary>
    private static DebugResult Leave(World world, string[] t)
    {
        if (t.Length != 2 || !int.TryParse(t[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int s) || s is < 1 or > SimConstants.MaxPlayers)
            return Fail("leave <slot 1-4>");
        if (world.WhyCannotLeave(s - 1) is string why) return Fail(why);
        world.LeaveRun(s - 1);
        return new DebugResult(true, $"continuing without P{s}");
    }

    /// <summary><c>tune</c> / <c>tune &lt;knob&gt; &lt;value&gt;</c> / <c>tune reset</c>: live difficulty knobs (playtest tools).</summary>
    private static DebugResult Tune(World world, string[] t)
    {
        if (t.Length == 1)
        {
            var lines = new List<string> { "live knobs (tune <knob> <value>; multipliers: 1 = untuned, additive: 0):" };
            foreach (TuneKnob k in World.TuneKnobs)
                lines.Add($"  {k.Name,-16} now {world.CurrentValue(k).ToString("0.###", CultureInfo.InvariantCulture),-7}" +
                          (world.Tuning.TryGetValue(k.Name, out float v) ? $" (tuned {(k.Additive ? v.ToString("+0;-0", CultureInfo.InvariantCulture) : "×" + v.ToString("0.###", CultureInfo.InvariantCulture))})" : ""));
            return new DebugResult(true, string.Join("\n", lines));
        }
        if (t.Length == 2 && t[1].Equals("reset", StringComparison.OrdinalIgnoreCase))
        {
            world.ResetTuning();
            return new DebugResult(true, "live tuning cleared");
        }
        if (t.Length != 3 || !float.TryParse(t[2].TrimStart('x', '×'), NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
            return Fail("tune <knob> <value> | tune reset | tune");
        return world.Tune(t[1], value, out string msg) ? new DebugResult(true, msg) : Fail(msg);
    }

    /// <summary><c>charges &lt;n&gt;</c>: set the team's revive charges.</summary>
    private static DebugResult Charges(World world, string[] t)
    {
        if (t.Length != 2 || !int.TryParse(t[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) || n < 0) return Fail("charges <n ≥ 0>");
        world.SetReviveCharges(n);
        return new DebugResult(true, $"revive charges: {world.ReviveCharges}");
    }

    private static DebugResult SetHp(World world, string[] t)
    {
        if (t.Length != 3) return Fail("hp <slot> <n >= 1>");
        if (!TrySlot(world, t[..2], 1, out int slot, out string? error)) return Fail(error!);
        if (!float.TryParse(t[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float hp) || !(hp >= 1f)) return Fail("hp <slot> <n >= 1>");
        if (world.IsOut(slot)) return Fail($"P{slot + 1} is out: revive them first");
        world.SetHpForTest(slot, MathF.Min(hp, world.MaxHp(slot)));
        return new DebugResult(true, $"P{slot + 1} has {world.Hp(slot):0} HP");
    }

    private static DebugResult LevelUp(World world, string[] t)
    {
        if (!TrySlot(world, t, 1, out int slot, out string? error)) return Fail(error!);
        world.GiveXp(slot, world.XpToNext(slot) - world.Xp(slot) + 1e-3f);
        return new DebugResult(true, $"P{slot + 1} is level {world.Level(slot)}");
    }

    private static DebugResult WaveTime(World world, string[] t)
    {
        if (!float.TryParse(t[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float s) || s < 0f) return Fail("wave time <seconds>");
        return world.DebugSetWaveTime(s) ? new DebugResult(true, $"wave clock set to {s:0.#} s") : Fail("no running wave");
    }

    private static DebugResult RunGoto(World world, string[] t)
    {
        if (t.Length != 3 || t[1] != "goto" || !int.TryParse(t[2], out int n)) return Fail("run goto <slot, 1-based>");
        return world.DebugGotoSlot(n - 1) ? new DebugResult(true, $"slot {n} started") : Fail("no such slot ahead (or no run)");
    }

    private static DebugResult Wave(World world, string[] t)
    {
        if (t.Length != 2 || t[1] is not ("win" or "lose")) return Fail("wave win | wave lose");
        return world.EndWaveNow(t[1] == "win") ? new DebugResult(true, $"wave {(t[1] == "win" ? "won" : "lost")}") : Fail("no running wave");
    }

    private static DebugResult Spawn(World world, string[] t)
    {
        if (t.Length < 2) return Fail("spawn needs an enemy");
        // "elite <trait>" anywhere after the enemy: spawn elites with that trait (M1 Issue 21).
        string? trait = null;
        int at = Array.IndexOf(t, "elite");
        if (at > 1)
        {
            if (at + 1 >= t.Length) return Fail("elite needs a trait (armored, hasted, explosive, ...)");
            trait = t[at + 1].Contains('/') ? t[at + 1] : "elite-trait/" + t[at + 1];
            if (world.Content.EliteTraitIndex(trait) < 0) return Fail($"unknown elite trait '{t[at + 1]}'");
            t = [.. t[..at], .. t[(at + 2)..]];
        }
        string id = t[1].Contains('/') ? t[1] : "enemy/" + t[1];
        if (!world.Content.HasEnemy(id)) return Fail($"unknown enemy '{t[1]}'");
        int count = 1;
        if (t.Length >= 3 && (!int.TryParse(t[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out count) || count < 1 || count > MaxSpawn))
            return Fail($"count must be 1-{MaxSpawn}");
        (float cx, float cy) = FirstActivePosition(world);
        cy += 6f;
        if (t.Length == 4 || t.Length > 5) return Fail("give both x and y, or neither");
        if (t.Length == 5 && (!TryFloat(t[3], out cx) || !TryFloat(t[4], out cy))) return Fail("x and y must be numbers");

        // A ring around the point (doubles, computed once: identical everywhere).
        double radius = count == 1 ? 0.0 : 1.0 + count * 0.12;
        for (int i = 0; i < count; i++)
        {
            double a = 2.0 * Math.PI * i / count;
            float sx = cx + (float)(SimMath.Cos(a) * radius), sy = cy + (float)(SimMath.Sin(a) * radius);
            if (trait == null) world.SpawnEnemy(id, sx, sy);
            else
            {
                try { world.SpawnElite(id, trait, sx, sy); }
                catch (ArgumentException ex) { return Fail(ex.Message); }
            }
        }
        string what = trait == null ? id : $"{id} (elite, {trait})";
        return new DebugResult(true, string.Create(CultureInfo.InvariantCulture, $"spawned {count} × {what} at ({cx:0.#}, {cy:0.#})"));
    }

    private static DebugResult Give(World world, string[] t)
    {
        if (t.Length >= 3 && t[1] is "xp" or "currency")
        {
            // M2 Issue 3: give xp <n> [slot] | give currency <n> [slot] (a negative amount takes currency)
            if (!float.TryParse(t[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float amount)) return Fail($"give {t[1]} <amount> [slot]");
            if (!TrySlot(world, t, 3, out int s, out string? err)) return Fail(err!);
            if (t[1] == "xp") world.GiveXp(s, amount);
            else world.AddCurrency(s, (int)amount);
            return new DebugResult(true, string.Create(CultureInfo.InvariantCulture,
                $"P{s + 1}: level {world.Level(s)}, xp {world.Xp(s):0.#}/{world.XpToNext(s):0}, currency {world.Currency(s)}"));
        }
        if (t.Length >= 3 && t[1] == "mutation")
        {
            string mid = t[2].Contains('/') ? t[2] : "mutation/" + t[2];
            if (!world.Content.HasMutation(mid)) return Fail($"unknown mutation '{t[2]}'");
            if (!TrySlot(world, t, 3, out int ms, out string? merr)) return Fail(merr!);
            world.GiveMutation(ms, mid);
            return new DebugResult(true, $"P{ms + 1} got {mid}");
        }
        if (t.Length < 3 || (t[1] != "weapon" && t[1] != "item")) return Fail("give weapon <id> [slot] | give item <id> [slot] | give mutation <id> [slot] | give xp <n> [slot] | give currency <n> [slot]");
        string kind = t[1];
        string id = t[2].Contains('/') ? t[2] : kind + "/" + t[2];
        // give weapon <id> <slot> <tier> (M2): an optional tier after the slot.
        int tier = 1;
        if (kind == "weapon" && t.Length == 5)
        {
            if (!int.TryParse(t[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out tier) || tier is < 1 or > 4) return Fail("tier must be 1-4");
            t = t[..4];
        }
        if (!TrySlot(world, t, 3, out int slot, out string? error)) return Fail(error!);
        if (kind == "weapon")
        {
            if (!world.Content.HasWeapon(id)) return Fail($"unknown weapon '{t[2]}'");
            if (world.WhyCannotHold(slot, id) is string why) return Fail($"P{slot + 1}: {why}");
            if (!world.AddWeapon(slot, id, tier)) return Fail($"P{slot + 1} has no free weapon slot ({world.WeaponSlotCount(slot)} in use); drop one first");
        }
        else
        {
            if (!world.Content.HasItem(id)) return Fail($"unknown item '{t[2]}'");
            world.GiveItem(slot, id);
        }
        return new DebugResult(true, $"P{slot + 1} got {id}");
    }

    private static DebugResult Drop(World world, string[] t)
    {
        if (t.Length >= 2 && t[1] == "heal")
        {
            // drop heal [x y]: a heal pickup (Q-108) at a point, default 2 u right of P1.
            (float px, float py) = world.Position(0);
            float x = px + 2f, y = py;
            if (t.Length >= 4 && (!float.TryParse(t[2], NumberStyles.Float, CultureInfo.InvariantCulture, out x) || !float.TryParse(t[3], NumberStyles.Float, CultureInfo.InvariantCulture, out y)))
                return Fail("drop heal [x y]");
            world.DropHealForTest(x, y);
            return new DebugResult(true, $"heal pickup at ({x:0.#}, {y:0.#})");
        }
        if (t.Length < 3 || t[1] != "weapon" || !int.TryParse(t[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int n))
            return Fail("drop weapon <n> [slot]");
        if (!TrySlot(world, t, 3, out int slot, out string? error)) return Fail(error!);
        string id = world.WeaponId(slot, n - 1);
        if (!world.RemoveWeapon(slot, n - 1)) return Fail($"P{slot + 1} has no weapon {n}");
        return new DebugResult(true, $"P{slot + 1} dropped {id}");
    }

    /// <summary><c>strip [slot|all]</c>: an empty build, so a review scenario's next station starts clean.</summary>
    private static DebugResult Strip(World world, string[] t)
    {
        if (t.Length == 2 && t[1] == "all")
        {
            for (int p = 0; p < SimConstants.MaxPlayers; p++)
                if (world.IsActive(p)) world.ClearBuild(p);
            return new DebugResult(true, "every player's build is empty");
        }
        if (!TrySlot(world, t, 1, out int slot, out string? error)) return Fail(error!);
        if (!world.IsActive(slot)) return Fail($"no player {slot + 1}");
        world.ClearBuild(slot);
        return new DebugResult(true, $"P{slot + 1}'s build is empty");
    }

    private static DebugResult God(World world, string[] t)
    {
        var slots = new List<int>();
        bool? state = null;
        foreach (string arg in t[1..])
        {
            if (arg is "on" or "off") state = arg == "on";
            else if (arg == "all")
            {
                for (int p = 0; p < SimConstants.MaxPlayers; p++)
                    if (world.IsActive(p)) slots.Add(p);
            }
            else if (int.TryParse(arg, NumberStyles.Integer, CultureInfo.InvariantCulture, out int s) && s >= 1 && s <= SimConstants.MaxPlayers && world.IsActive(s - 1))
                slots.Add(s - 1);
            else return Fail($"bad argument '{arg}' (slot 1-{SimConstants.MaxPlayers} of an active player, all, on or off)");
        }
        if (slots.Count == 0) slots.Add(0);
        var parts = new List<string>();
        foreach (int s in slots)
        {
            bool on = state ?? !world.IsGod(s);
            world.SetGodMode(s, on);
            parts.Add($"P{s + 1} god mode {(on ? "on" : "off")}");
        }
        return new DebugResult(true, string.Join(", ", parts));
    }

    private static DebugResult Zone(World world, string[] t)
    {
        if (t.Length is < 6 or > 7 || t[1] != "acid") return Fail("zone acid <x> <y> <w> <d> [dmg]");
        float dmg = 10f;
        if (!TryFloat(t[2], out float x) || !TryFloat(t[3], out float y) || !TryFloat(t[4], out float w) || !TryFloat(t[5], out float d) ||
            (t.Length == 7 && !TryFloat(t[6], out dmg)) || w <= 0f || d <= 0f || dmg < 0f)
            return Fail("zone acid needs numbers: x y width depth [damage]");
        int id = world.AddZone(hostile: true, x, y, w / 2f, d / 2f, dmg);
        return new DebugResult(true, string.Create(CultureInfo.InvariantCulture, $"zone#{id}: acid {w:0.#} x {d:0.#} at ({x:0.#}, {y:0.#}), {dmg:0.#} per tick"));
    }

    private static DebugResult Seed(World world, string[] t)
    {
        if (t.Length == 1) return new DebugResult(true, $"seed {world.Rng.Seed}");
        if (t.Length != 2 || !ulong.TryParse(t[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong seed))
            return Fail("seed takes one whole number");
        world.Rng.Reseed(seed);
        return new DebugResult(true, $"seed set to {seed}");
    }

    private static bool TrySlot(World world, string[] t, int index, out int slot, out string? error)
    {
        slot = 0;
        error = null;
        if (t.Length <= index) return true;
        if (t.Length > index + 1) { error = "too many arguments"; return false; }
        if (int.TryParse(t[index], NumberStyles.Integer, CultureInfo.InvariantCulture, out int s) && s >= 1 && s <= SimConstants.MaxPlayers && world.IsActive(s - 1))
        {
            slot = s - 1;
            return true;
        }
        error = $"slot must be the number of an active player (1-{SimConstants.MaxPlayers})";
        return false;
    }

    private static (float X, float Y) FirstActivePosition(World world)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            if (world.IsActive(p)) return world.Position(p);
        return (0f, 0f);
    }

    private static bool TryFloat(string s, out float v) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);

    private static DebugResult Fail(string why) => new(false, why + "\n" + Usage);
}
