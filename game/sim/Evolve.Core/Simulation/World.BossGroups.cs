using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Evolve.Core.Content;
using Evolve.Core.Encounters;

namespace Evolve.Core.Simulation;

/// <summary>A linked fight for the HUD and the scene: the bosses in it (spawn order, the dead ones too), how many are up, the window and the rage.</summary>
public sealed record BossLinkView(IReadOnlyList<int> Members, IReadOnlyList<string> Names, int Alive, int WindowLeft, int WindowTotal, bool Enraged,
                                  float WindowSeconds = 0f, // the window a death would start now
                                  BossStageView? Stage = null); // shared phases: one bar for the whole fight

/// <summary>
/// Bosses that share a fight (<see cref="BossLinkParams"/>, brood.md): the kill window, the rage, one big attack at a time.
/// Only a boss wave with <c>partners</c> makes a group, so a fight with one boss runs and hashes exactly as it did.
/// </summary>
public sealed partial class World
{
    private sealed class BossGroup(BossLinkParams link)
    {
        public readonly BossLinkParams Link = link;
        public readonly List<int> Members = [];
        public int Alive;
        /// <summary>-1 = no window running.</summary>
        public int WindowLeft = -1;
        public int WindowTotal;
        public bool Enraged;
        // Shared stages (link.stages): the one running, who has left early (bits), whose turn it is and how long that lasts.
        public bool Staged => Link.Stages.Length > 0;
        public BossStageDef Now => Link.Stages[Stage];
        public int Stage, Left, Turn, TurnLeft;
        /// <summary>Each part's max HP, kept once it is dead (it leaves the enemy list then).</summary>
        public readonly List<float> MaxHp = [];
    }

    private BossGroup? _bossGroup;

    /// <summary>A bar for every living boss: a linked fight's in spawn order, else the one <see cref="BossBar"/>.</summary>
    public IReadOnlyList<BossBarView> BossBars
    {
        get
        {
            var bars = new List<BossBarView>();
            if (_bossGroup is not BossGroup g)
            {
                if (BossBar is BossBarView one) bars.Add(one);
                return bars;
            }
            foreach (int id in g.Members)
                if (FindEnemy(id) is EnemyState { Dead: false } e && _content.EnemyList[e.Def].Boss is BossDef b) bars.Add(BarOf(e, b));
            return bars;
        }
    }

    /// <summary>The linked fight, or null for a fight with one boss.</summary>
    public BossLinkView? BossLink
    {
        get
        {
            if (_bossGroup is not BossGroup g) return null;
            var names = new string[g.Members.Count];
            for (int i = 0; i < names.Length; i++) names[i] = _bossGroupNames[i];
            return new BossLinkView(g.Members.ToArray(), names, g.Alive, g.WindowLeft, g.WindowTotal, g.Enraged, ForPlayers(g.Link.WindowSeconds), g.Staged ? StageView(g) : null);
        }
    }

    /// <summary>The members' display names, kept because a dead one leaves the enemy list. Presentation only.</summary>
    private readonly List<string> _bossGroupNames = [];

    /// <summary>The wave's marked bosses fight as one group from here on.</summary>
    private void LinkBosses(BossLinkParams link)
    {
        // A stage whose turns end at a step of the ladder has none from there on: both are in at once.
        _bossGroup = new BossGroup(link with { Stages = [.. link.Stages.Select(s => s.TurnsBefore is string step && StepReached(step) ? s with { Turns = [] } : s)] });
        _bossGroupNames.Clear();
        foreach (int id in _marked)
        {
            _bossGroup.Members.Add(id);
            _bossGroupNames.Add(FindEnemy(id) is EnemyState e ? _content.EnemyList[e.Def].Display : "");
            _bossGroup.MaxHp.Add(FindEnemy(id)?.MaxHp ?? 0f);
        }
        _bossGroup.Alive = _bossGroup.Members.Count;
        if (_bossGroup.Staged) StartStage(_bossGroup, 0);
    }

    /// <summary>
    /// Each tick at the objective's place (after the enemies): a death starts the window for the rest, or ends the fight when
    /// nobody is left (two dying on one tick are simply both dead). The clock stands still while every one left is shielded in
    /// a phase breather: time nobody can use isn't taken away.
    /// </summary>
    private BossLinkState TickBossGroup()
    {
        if (_bossGroup is not BossGroup g) return new BossLinkState(0, -1, false);
        int alive = 0, open = 0;
        foreach (int id in g.Members)
            if (FindEnemy(id) is EnemyState { Dead: false } e) { alive++; if (e.BreatherTicks <= 0) open++; }
        bool died = alive < g.Alive;
        g.Alive = alive;
        if (alive == 0) { g.WindowLeft = -1; return new BossLinkState(0, -1, g.Enraged); }
        if (g.Staged) return TickStage(g, alive);
        int window = Math.Max(1, (int)MathF.Round(ForPlayers(g.Link.WindowSeconds) * SimConstants.TickRate));
        if (died && !g.Enraged)
        {
            g.WindowLeft = g.WindowTotal = window;
            foreach (int id in g.Members) OwePause(id, g.Link.PauseFrames);
            RaiseGroupCue(EngineCues.BossAlone, window / (float)SimConstants.TickRate);
        }
        else if (g.WindowLeft >= 0)
        {
            if (window > g.WindowTotal) // someone went out: longer at once, never shorter
            {
                g.WindowLeft += window - g.WindowTotal;
                g.WindowTotal = window;
            }
            if (open > 0 && --g.WindowLeft <= 0)
            {
                g.WindowLeft = -1;
                g.Enraged = true;
                RaiseGroupCue(EngineCues.BossEnraged, alive);
            }
        }
        return new BossLinkState(alive, g.WindowLeft, g.Enraged);
    }

    private float ForPlayers(Encounters.Patterns.Adaptive a) => a.On(StepReached).Resolve(_objWorld.PlayersUp, Setup.PlayerCount, 0);

    private void OwePause(int id, int frames)
    {
        if (!_enemyIndexById.TryGetValue(id, out int i)) return;
        ref EnemyState e = ref CollectionsMarshal.AsSpan(_enemies)[i];
        if (!e.Dead) e.Pattern?.OwePause(frames);
    }

    private void RaiseGroupCue(string cue, float value)
    {
        foreach (int id in _bossGroup!.Members)
            if (FindEnemy(id) is EnemyState { Dead: false } e) RaiseCue(_content.CueIndex(cue), -1, e.Id, e.X, e.Y, value);
    }

    /// <summary>One of the bosses of a linked fight.</summary>
    public bool InBossGroup(int enemyId) => InGroup(enemyId);

    private bool InGroup(int enemyId) => _bossGroup != null && _bossGroup.Members.Contains(enemyId);

    /// <summary>The window's extra damage taken (0 outside a linked fight).</summary>
    private float GroupDamageTaken(in EnemyState e) => _bossGroup is { WindowLeft: > 0 } g && InGroup(e.Id) ? g.Link.DamageTaken : 0f;

    /// <summary>The rage's walking speed (1 outside a linked fight).</summary>
    private float GroupWalkScale(in EnemyState e) => _bossGroup is { Enraged: true } g && InGroup(e.Id) ? g.Link.EnragedSpeedScale : 1f;

    private float GroupPauseScale(int enemyId) =>
        _bossGroup is not BossGroup g || !InGroup(enemyId) ? 1f : ForPlayers(g.Link.PauseScale) * (g.Enraged ? g.Link.EnragedPauseScale : 1f)
            * (g.Staged && g.Now.AlonePauseScale != 1f && FindEnemy(enemyId) is EnemyState e && AloneInFight(e) ? g.Now.AlonePauseScale : 1f);

    /// <summary>The fight's big attacks are all taken by the others.</summary>
    private bool BigAttacksTaken(int enemyId)
    {
        if (_bossGroup is not BossGroup g || !InGroup(enemyId)) return false;
        int running = 0;
        foreach (int id in g.Members)
            if (id != enemyId && FindEnemy(id) is EnemyState { Dead: false, Pattern: { Attack: >= 0 } s } e && _content.EnemyPattern(e.Def)!.Big[s.Attack]) running++;
        return running >= (int)ForPlayers(g.Link.BigAttacks);
    }

    /// <summary>Another boss's lane or sweep covers the spot, warned or live (a lob on top of it would leave no way out).</summary>
    private bool InOtherBossLane(int enemyId, float x, float y)
    {
        foreach (TelegraphState t in _telegraphs)
            if (t.EnemyId != enemyId && (t.Shape is TelegraphShape.Line or TelegraphShape.Arc) && t.Contains(x, y, PlayerRadius)
                && FindEnemy(t.EnemyId) is EnemyState e && IsBoss(_content.EnemyList[e.Def])) return true;
        return false;
    }

    /// <summary>Debug (<c>boss kill &lt;n&gt;</c>): the nth living boss of the fight dies where it stands (1 = the first).</summary>
    internal bool ForceBossDeath(int n)
    {
        IReadOnlyList<BossBarView> bars = BossBars;
        if (n < 1 || n > bars.Count || !_enemyIndexById.TryGetValue(bars[n - 1].EnemyId, out int i)) return false;
        ref EnemyState e = ref CollectionsMarshal.AsSpan(_enemies)[i];
        if (_bossGroup is { Staged: true } g) ForceStage(g.Link.Stages.Length - 1);
        e.BossPhase = bars[n - 1].PhaseCount - 1; // past its thresholds, which would hold it up
        e.BreatherTicks = 0;
        e.Hp = 0f;
        return KillEnemy(e.Id);
    }

    /// <summary>Tests: the extra damage an enemy takes now (statuses, windows; capped).</summary>
    internal float VulnerabilityForTest(int enemyId) => FindEnemy(enemyId) is EnemyState e ? Vulnerability(e) : 0f;

    private void MixBossGroupHash(ref ulong h)
    {
        if (_bossGroup is not BossGroup g) return; // one-boss fights hash as before
        foreach (int id in g.Members) StateHash.Mix(ref h, id);
        StateHash.Mix(ref h, g.Alive);
        StateHash.Mix(ref h, g.WindowLeft);
        StateHash.Mix(ref h, g.WindowTotal);
        StateHash.Mix(ref h, g.Enraged ? 1 : 0);
        if (!g.Staged) return;
        StateHash.Mix(ref h, g.Stage);
        StateHash.Mix(ref h, g.Left);
        StateHash.Mix(ref h, g.Turn);
        StateHash.Mix(ref h, g.TurnLeft);
    }
}
