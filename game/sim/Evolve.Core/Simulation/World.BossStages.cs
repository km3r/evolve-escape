using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Evolve.Core.Content;
using Evolve.Core.Encounters;

namespace Evolve.Core.Simulation;

/// <summary>A staged fight as one bar: the stage, the HP left of everything together, where each stage still
/// to come ends (shares), the breather, a part that takes extra damage now (-1 = none), and the parts that are in and still have HP to lose in this stage.</summary>
public sealed record BossStageView(int Stage, int Count, float Hp, float MaxHp, float[] Marks, bool Breather, int OpenPart, int[] Targets);

/// <summary>
/// Shared stages (<see cref="BossLinkParams.Stages"/>, retriever.md): several parts, one fight. The stage says who is in, who sits
/// out and who takes turns. Every part's HP stops at its own next phase until the stage's needed parts have all got there; then
/// everything leaves, a breather, and the next stage starts for all of them. No kill window and no rage.
/// </summary>
public sealed partial class World
{
    /// <summary>The HP a part can't fall below in this stage (0 = it can die).</summary>
    private float StageFloor(in EnemyState e, int stage)
    {
        BossDef b = _content.EnemyList[e.Def].Boss!;
        return _bossGroup is { } g && stage < g.Link.Stages.Length - 1 && stage + 1 < b.Phases.Length ? b.Phases[stage + 1].FromHp * e.MaxHp : 0f;
    }

    private bool HoldsStageFloor(ref EnemyState e)
    {
        float floor = StageFloor(e, _bossGroup!.Stage);
        if (floor <= 0f || e.Hp > floor) return false;
        if (e.Pattern != null) e.Pattern.Shrugged += floor - e.Hp;
        e.Hp = floor;
        return true;
    }

    /// <summary>The fight wants this part out of the way: it sits this stage out, has done its share, or it is another's turn.</summary>
    private bool SitsOut(in EnemyState e)
    {
        if (_bossGroup is not { Staged: true } g) return false;
        int i = g.Members.IndexOf(e.Id);
        if (i < 0) return false;
        BossStageDef s = g.Now;
        if (Array.IndexOf(s.Out, i) >= 0 || (g.Left & (1 << i)) != 0) return true;
        if (Array.IndexOf(s.Turns, i) < 0) return false;
        if (g.Turn != i) return true;
        foreach (int other in s.Turns) // its turn: once the one before it has gone
            if (other != i && FindEnemy(g.Members[other]) is EnemyState { Dead: false, Under: false }) return e.Under;
        return false;
    }

    private bool AloneInFight(in EnemyState e)
    {
        if (_bossGroup is not { } g || !InGroup(e.Id)) return false;
        foreach (int id in g.Members)
            if (id != e.Id && FindEnemy(id) is EnemyState { Dead: false } other && !SitsOut(other)) return false;
        return true;
    }

    private void StartStage(BossGroup g, int stage)
    {
        (g.Stage, g.Left) = (stage, 0);
        g.Turn = -1;
        NextTurn(g);
        Span<EnemyState> enemies = CollectionsMarshal.AsSpan(_enemies);
        foreach (int id in g.Members)
        {
            if (!_enemyIndexById.TryGetValue(id, out int i) || enemies[i].Dead) continue;
            ref EnemyState e = ref enemies[i];
            if (stage > 0)
            {
                InterruptBehaviours(ref e);
                EndShotsOf(id);
                e.BreatherTicks = g.Now.BreatherFrames;
                e.Under = true; // everything goes; it comes back by its own way in
            }
            else if (SitsOut(e)) e.Under = true;
            e.BossPhase = Math.Min(stage, _content.EnemyList[e.Def].Boss!.Phases.Length - 1);
        }
        if (stage > 0) RaiseStageCue(g, stage);
    }

    /// <summary>One announcement for the whole fight, at its first living part.</summary>
    private void RaiseStageCue(BossGroup g, int stage)
    {
        foreach (int id in g.Members)
            if (FindEnemy(id) is EnemyState { Dead: false } e) { RaiseCue(_cueBossPhase, -1, e.Id, e.X, e.Y, stage); return; }
    }

    private void NextTurn(BossGroup g)
    {
        int[] turns = g.Now.Turns;
        if (turns.Length == 0) return;
        int at = Array.IndexOf(turns, g.Turn);
        for (int k = 1; k <= turns.Length; k++)
        {
            int next = turns[(at + k) % turns.Length];
            if (FindEnemy(g.Members[next]) is not EnemyState { Dead: false }) continue;
            g.Turn = next;
            break;
        }
        g.TurnLeft = Math.Max(1, (int)(ForPlayers(g.Now.TurnSeconds) * SimConstants.TickRate));
    }

    private BossLinkState TickStage(BossGroup g, int alive)
    {
        BossStageDef s = g.Now;
        bool breather = false;
        foreach (int id in g.Members) if (FindEnemy(id) is EnemyState { Dead: false, BreatherTicks: > 0 }) breather = true;
        if (!breather && s.Turns.Length > 0 && (FindEnemy(g.Members[g.Turn]) is not EnemyState { Dead: false } holder || !holder.Under && --g.TurnLeft <= 0)) NextTurn(g);
        if (g.Stage < g.Link.Stages.Length - 1)
        {
            bool done = true;
            foreach (int m in s.Needs)
            {
                if (FindEnemy(g.Members[m]) is not EnemyState { Dead: false } e) continue;
                if (e.Hp > StageFloor(e, g.Stage) + 1e-3f) { done = false; continue; }
                if ((g.Left & (1 << m)) != 0) continue;
                g.Left |= 1 << m; // it has done its share: it lets go
                if (_enemyIndexById.TryGetValue(e.Id, out int i)) InterruptBehaviours(ref CollectionsMarshal.AsSpan(_enemies)[i]);
                EndShotsOf(e.Id);
                RaiseCue(_content.CueIndex(EngineCues.PartOut), -1, e.Id, e.X, e.Y, g.Stage);
            }
            if (done) StartStage(g, g.Stage + 1);
        }
        (float hp, float max) = GroupHp(g);
        return new BossLinkState(alive, -1, false, g.Link.CalmBelow > 0f && hp < max * g.Link.CalmBelow);
    }

    /// <summary>The whole fight's HP. A dead part still counts in the maximum, so the bar never jumps back up.</summary>
    private (float Hp, float Max) GroupHp(BossGroup g)
    {
        float hp = 0f, max = 0f;
        for (int k = 0; k < g.Members.Count; k++)
        {
            if (FindEnemy(g.Members[k]) is EnemyState { Dead: false } e) hp += MathF.Max(0f, e.Hp);
            max += g.MaxHp[k];
        }
        return (hp, max);
    }

    private BossStageView StageView(BossGroup g)
    {
        (float hp, float max) = GroupHp(g);
        // Where each stage still to come ends: what its needed parts have left to lose, taken off the HP there is now.
        var marks = new float[g.Link.Stages.Length - 1 - g.Stage];
        float at = hp;
        var left = new float[g.Members.Count];
        for (int k = 0; k < left.Length; k++) left[k] = FindEnemy(g.Members[k]) is EnemyState { Dead: false } e ? e.Hp : 0f;
        for (int i = 0; i < marks.Length; i++)
        {
            foreach (int m in g.Link.Stages[g.Stage + i].Needs)
            {
                if (FindEnemy(g.Members[m]) is not EnemyState { Dead: false } e) continue;
                float floor = StageFloor(e, g.Stage + i);
                at -= MathF.Max(0f, left[m] - floor);
                left[m] = MathF.Min(left[m], floor);
            }
            marks[i] = at / MathF.Max(1f, max);
        }
        bool breather = false;
        int open = -1;
        var targets = new List<int>();
        foreach (int id in g.Members)
        {
            if (FindEnemy(id) is not EnemyState { Dead: false } e) continue;
            breather |= e.BreatherTicks > 0;
            if (!e.Under && e.BreatherTicks <= 0 && e.Hp > StageFloor(e, g.Stage) + 1e-3f) targets.Add(id);
            if (open < 0 && !e.Under && e.Pattern?.DamageTakenFrames > 0) open = id;
        }
        return new BossStageView(g.Stage, g.Link.Stages.Length, hp, max, marks, breather, open, [.. targets]);
    }

    /// <summary>Debug (<c>boss phase n</c>): the fight goes to that stage as if the team had broken what it takes.</summary>
    private bool ForceStage(int stage)
    {
        if (_bossGroup is not { Staged: true } g || stage <= g.Stage || stage >= g.Link.Stages.Length) return false;
        while (g.Stage < stage)
        {
            Span<EnemyState> enemies = CollectionsMarshal.AsSpan(_enemies);
            foreach (int m in g.Now.Needs)
                if (_enemyIndexById.TryGetValue(g.Members[m], out int i) && !enemies[i].Dead) enemies[i].Hp = MathF.Min(enemies[i].Hp, StageFloor(enemies[i], g.Stage));
            StartStage(g, g.Stage + 1);
        }
        return true;
    }
}
