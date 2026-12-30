using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Evolve.Core.Content;

namespace Evolve.Core.Simulation;

/// <summary>What the HUD's boss bar shows: name, HP, the phase thresholds (HP shares) and whether it's in a breather.</summary>
public readonly record struct BossBarView(int EnemyId, string Name, float Hp, float MaxHp, IReadOnlyList<float> Thresholds, int Phase, bool Breather,
                                          int PhaseCount = 1, bool Sealed = false, bool Vulnerable = false);

/// <summary>
/// Bosses (M3 Issue 13; levels-and-bosses.md boss rules): an enemy with a <c>boss</c> block. Phases by HP share: HP clamps
/// at each threshold (overflow is lost, a single burst can't skip a phase), then a breather: shielded, behaviours paused.
/// Per-phase armor; HP scales by the run's player count. Resist flags are the normal <c>enemy:boss</c> rules (§5.8).
/// </summary>
public sealed partial class World
{
    private static bool IsBoss(EnemyDef def) => def.Boss != null;

    private readonly Dictionary<int, float[]> _bossThresholds = [];

    /// <summary>The bar for the first living boss, or null.</summary>
    public BossBarView? BossBar
    {
        get
        {
            foreach (EnemyState e in _enemies)
            {
                EnemyDef def = _content.EnemyList[e.Def];
                if (e.Dead || def.Boss is not BossDef b) continue;
                return BarOf(e, b);
            }
            return null;
        }
    }

    private BossBarView BarOf(in EnemyState e, BossDef b)
    {
        if (!_bossThresholds.TryGetValue(e.Def, out float[]? thresholds))
        {
            thresholds = new float[Math.Max(0, b.Phases.Length - 1)];
            for (int i = 1; i < b.Phases.Length; i++) thresholds[i - 1] = b.Phases[i].FromHp;
            _bossThresholds[e.Def] = thresholds; // derived from content, lookup only (not state)
        }
        return new BossBarView(e.Id, _content.EnemyList[e.Def].Display, MathF.Max(0f, e.Hp), e.MaxHp, thresholds, e.BossPhase, e.BreatherTicks > 0,
                               b.Phases.Length, ShellShut(e), e.Pattern?.DamageTakenFrames > 0);
    }

    /// <summary>True while an enemy's shell is shut (a closed shell takes no damage, statuses or hits; never auto-targeted).</summary>
    public bool IsShelled(int enemyId) => FindEnemy(enemyId) is EnemyState e && ShellShut(e);

    /// <summary>Spawn a boss: HP × its player-count row, phase 0.</summary>
    internal int SpawnBoss(string enemyId, float x, float y)
    {
        EnemyDef def = _content.Enemy(enemyId);
        float scale = def.Boss is BossDef b ? _scaling.BossHp(b.HpByPlayers) : 1f; // × the difficulty's bossHpMultiplier
        return SpawnEnemy(enemyId, x, y, -1, scale);
    }

    /// <summary>A boss would die (or drop past its threshold): clamp to the threshold and start the breather. True = it lives.</summary>
    private bool BossHoldsThreshold(ref EnemyState e)
    {
        if (_content.EnemyList[e.Def].Boss is not BossDef b) return false;
        if (_bossGroup is { Staged: true } && InGroup(e.Id)) return HoldsStageFloor(ref e);
        if (e.BreatherTicks > 0) { e.Hp = MathF.Max(e.Hp, b.Phases[e.BossPhase].FromHp * e.MaxHp); return true; } // shielded
        if (e.BossPhase + 1 >= b.Phases.Length) return false; // the last phase: it can die
        float threshold = b.Phases[e.BossPhase + 1].FromHp * e.MaxHp;
        if (e.Hp > threshold) return false;
        e.Hp = threshold; // overflow is lost
        if (OwesItsMove(ref e)) return true;
        e.BossPhase++;
        e.BreatherTicks = b.BreatherTicks;
        InterruptBehaviours(ref e);
        if (e.Behaviour != null && _enemyIndexById.TryGetValue(e.Id, out int index))
        {
            IReadOnlyList<Enemies.CompiledBehaviour> behaviours = _content.EnemyBehaviours(e.Def);
            for (int k = 0; k < behaviours.Count; k++)
            {
                _enemyRunner.Begin(index, behaviours[k].Behaviour, k);
                behaviours[k].Behaviour.OnBossPhase(behaviours[k].Params, ref e.Behaviour[k], _enemyRunner);
            }
        }
        RaiseCue(_cueBossPhase, -1, e.Id, e.X, e.Y, e.BossPhase); // presentation and audio subscribe by cue ID
        return true;
    }

    /// <summary>The longest HP waits at a threshold for the phase's main move (nobody to aim it at, say).</summary>
    private const int ShowWaitMax = 480;

    /// <summary>The phase hasn't shown its main move yet (<see cref="BossPhaseDef.ShowFirst"/>): the threshold holds and the move is next.</summary>
    private bool OwesItsMove(ref EnemyState e)
    {
        if (e.Pattern is not { } s) return false;
        if (_content.EnemyPattern(e.Def)!.Phases[e.BossPhase].ShowFirst >= 0 && !s.Shown && s.ShowWait < ShowWaitMax)
        {
            s.MustShow = true;
            return true;
        }
        (s.Shown, s.MustShow, s.ShowWait) = (false, false, 0); // the next phase has its own
        return false;
    }

    /// <summary>Per tick: thresholds crossed by damage, breathers and damage windows running down.</summary>
    private void TickBosses()
    {
        Span<EnemyState> enemies = CollectionsMarshal.AsSpan(_enemies);
        for (int i = 0; i < enemies.Length; i++)
        {
            ref EnemyState e = ref enemies[i];
            if (e.Dead) continue;
            if (!IsBoss(_content.EnemyList[e.Def])) continue;
            if (e.Pattern is { DamageTakenFrames: > 0 } ps && --ps.DamageTakenFrames == 0) ps.DamageTaken = 0f; // the damage-taken window runs down
            if (e.Pattern != null) TickChannels(ref e); // pattern channels run down like the damage window (breathers too)
            if (e.Pattern is { MustShow: true } owing) owing.ShowWait++;
            if (e.BreatherTicks > 0)
            {
                e.BreatherTicks--;
                EndShotsOf(e.Id); // no damage in a breather
            }
            BossHoldsThreshold(ref e); // a threshold crossed this tick (one per tick; the breather shields the rest)
        }
    }

    /// <summary>Tests: damage an enemy the way a hit would (HP down, then the kill path, where a boss clamps). A boss counts as having
    /// shown its phase's main move, unless <paramref name="mayOwe"/>.</summary>
    internal void DamageEnemyForTest(int enemyId, float amount, bool mayOwe = false)
    {
        if (!_enemyIndexById.TryGetValue(enemyId, out int i)) return;
        ref EnemyState e = ref CollectionsMarshal.AsSpan(_enemies)[i];
        if (e.Dead) return;
        if (Immune(e)) return; // shielded, or out of reach
        if (!mayOwe && e.Pattern != null) e.Pattern.Shown = true;
        e.Hp -= amount;
        if (e.Hp <= 0f) Kill(ref e, 0, -1, default);
    }

    /// <summary>
    /// Debug (<c>boss phase &lt;n&gt;</c>, N1 Issue 8 screenshots and per-phase checks): the first living boss drops to phase
    /// <paramref name="phase"/>'s threshold as if damage crossed it (interrupt, cue, breather). False if there's no boss or
    /// it's already at or past that phase. In a linked fight every living boss drops.
    /// </summary>
    internal bool ForceBossPhase(int phase)
    {
        if (_bossGroup is { Staged: true }) return ForceStage(phase);
        bool any = false;
        Span<EnemyState> enemies = CollectionsMarshal.AsSpan(_enemies);
        for (int i = 0; i < enemies.Length; i++)
        {
            ref EnemyState e = ref enemies[i];
            if (e.Dead || _content.EnemyList[e.Def].Boss is not BossDef b) continue;
            if (phase <= e.BossPhase || phase >= b.Phases.Length)
            {
                if (_bossGroup == null) return false;
                continue;
            }
            while (e.BossPhase < phase)
            {
                e.BreatherTicks = 0;
                if (e.Pattern != null) e.Pattern.Shown = true; // a debug jump doesn't wait for the main move
                e.Hp = b.Phases[e.BossPhase + 1].FromHp * e.MaxHp;
                BossHoldsThreshold(ref e);
            }
            any = true;
            if (_bossGroup == null) break;
        }
        return any;
    }

    /// <summary>Armor for a boss's current phase, when the phase sets one.</summary>
    private float? BossArmor(in EnemyState e) =>
        _content.EnemyList[e.Def].Boss is BossDef b && b.Phases[Math.Min(e.BossPhase, b.Phases.Length - 1)].Armor is float a ? a : null;
}
