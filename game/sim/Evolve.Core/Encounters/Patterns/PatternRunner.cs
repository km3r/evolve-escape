using System;
using Evolve.Core.Effects;
using Evolve.Core.Effects.Verbs;
using Evolve.Core.Enemies;
using Evolve.Core.Simulation;

namespace Evolve.Core.Encounters.Patterns;

/// <summary>One <c>async</c> strike alive (a ring running alongside the recovery).</summary>
internal struct AsyncStrike
{
    public int Telegraph;
    /// <summary>The step that made it: list and index (its numbers live there).</summary>
    public int List, Index;
    public int Age;
}

/// <summary>
/// A patterned enemy's runtime state (ADR-0004 §2–§4), owned by the world and hashed with the enemy. Fixed sizes; no
/// references to content (step lists are IDs into the compiled pattern's table).
/// </summary>
internal sealed class PatternState
{
    /// <summary>The attack in flight (index into the pattern's attacks), -1 = none.</summary>
    public int Attack = -1;
    /// <summary>The phase entry that picked it (its gap override), -1 = none or <c>onEnter</c>.</summary>
    public int Entry = -1;
    /// <summary>Running a phase's <c>onEnter</c> steps.</summary>
    public bool OnEnter;
    public int Depth;
    public readonly int[] List = new int[PatternLimits.MaxDepth];
    public readonly int[] Index = new int[PatternLimits.MaxDepth];
    public readonly int[] Repeat = new int[PatternLimits.MaxDepth];
    /// <summary>The step at the top of the stack has started and is blocking (a wait, a piece, a telegraph).</summary>
    public bool Active;
    public int Wait;
    public int StepTelegraph = -1, StepAge;
    public PieceState Piece = PieceState.Fresh;
    public int Gap;
    public int Last = -1, Streak;
    public readonly int[] Clocks = new int[PatternLimits.MaxClocks];
    public int Pending;
    public readonly float[] Channel = new float[PatternLimits.MaxChannels];
    public readonly int[] ChannelFrames = new int[PatternLimits.MaxChannels];
    public int EnteredMask;
    public readonly AsyncStrike[] Async = new AsyncStrike[PatternLimits.MaxAsync];
    public int AsyncCount;
    public TargetMemory Targets;
    /// <summary>The engine roles' state: the shell is shut (an <c>immune</c> channel set), the damage-taken window and its frames left.</summary>
    public bool Shell;
    public float DamageTaken;
    public int DamageTakenFrames;
    /// <summary>The director track's state, or null without a director.</summary>
    public readonly DirectorState? Director;

    /// <summary>The next gap lasts at least this (a linked fight's death: the rest finish what they're doing, then pause).</summary>
    public int OwedGap;
    /// <summary>Damage it shrugged off at the end of a fight's stage (<see cref="IPatternContext.Hurt"/>).</summary>
    public float Shrugged;
    /// <summary>The phase's main move (<c>showFirst</c>) has been played; it is owed (HP waits at the threshold); frames it has waited.</summary>
    public bool Shown, MustShow;
    public int ShowWait;

    public bool InFlight => Attack >= 0 || OnEnter;

    public void OwePause(int frames)
    {
        if (InFlight) OwedGap = Math.Max(OwedGap, frames);
        else Gap = Math.Max(Gap, frames);
    }

    public PatternState(CompiledPattern p)
    {
        for (int i = 0; i < p.ChannelDefs.Length; i++) Channel[i] = p.ChannelDefs[i].Default;
        if (p.Director.Length > 0) Director = new DirectorState(p.Director.Length);
    }

    public void MixInto(ref ulong h)
    {
        StateHash.Mix(ref h, Attack);
        StateHash.Mix(ref h, Entry);
        StateHash.Mix(ref h, OnEnter ? 1 : 0);
        StateHash.Mix(ref h, Depth);
        for (int i = 0; i < Depth; i++)
        {
            StateHash.Mix(ref h, List[i]);
            StateHash.Mix(ref h, Index[i]);
            StateHash.Mix(ref h, Repeat[i]);
        }
        StateHash.Mix(ref h, Active ? 1 : 0);
        StateHash.Mix(ref h, Wait);
        StateHash.Mix(ref h, StepTelegraph);
        StateHash.Mix(ref h, StepAge);
        Piece.MixInto(ref h);
        StateHash.Mix(ref h, Gap);
        StateHash.Mix(ref h, Last);
        StateHash.Mix(ref h, Streak);
        foreach (int c in Clocks) StateHash.Mix(ref h, c);
        StateHash.Mix(ref h, Pending);
        for (int i = 0; i < Channel.Length; i++)
        {
            StateHash.Mix(ref h, Channel[i]);
            StateHash.Mix(ref h, ChannelFrames[i]);
        }
        StateHash.Mix(ref h, EnteredMask);
        StateHash.Mix(ref h, AsyncCount);
        for (int i = 0; i < AsyncCount; i++)
        {
            StateHash.Mix(ref h, Async[i].Telegraph);
            StateHash.Mix(ref h, Async[i].List);
            StateHash.Mix(ref h, Async[i].Index);
            StateHash.Mix(ref h, Async[i].Age);
        }
        StateHash.Mix(ref h, Targets.Last);
        StateHash.Mix(ref h, Targets.Chain);
        StateHash.Mix(ref h, Shell ? 1 : 0);
        StateHash.Mix(ref h, DamageTaken);
        StateHash.Mix(ref h, DamageTakenFrames);
        if (OwedGap != 0) StateHash.Mix(ref h, OwedGap); // linked fights only
        if (Shrugged != 0f) StateHash.Mix(ref h, Shrugged);
        if (Shown || MustShow) StateHash.Mix(ref h, (Shown ? 1 : 0) + (MustShow ? 2 : 0) + ShowWait * 4);
        Director?.MixInto(ref h);
    }
}

/// <summary>The pattern runner's view of the world: the pattern context plus the encounter-verb context for <c>do</c> steps.</summary>
internal interface IPatternRuntime : IPatternContext
{
    IEncounterContext Verbs { get; }
    /// <summary>Pauses between attacks × this (a linked fight; 1 otherwise).</summary>
    float PauseScale => 1f;
    /// <summary>The bosses it fights beside already use every big attack the fight allows.</summary>
    bool BigAttacksTaken => false;
}

/// <summary>
/// The generic boss pattern runner (ADR-0004 §2): one attack in flight at a time; between attacks the phase's idle
/// movement and gap; a pick by <c>priority</c> or <c>weighted</c> with <c>if</c>, <c>maxStreak</c> and <c>everySeconds</c>
/// clocks (due clocks in list order); <c>onEnter</c> once per phase, before any pick and without an attack token. Steps run
/// until one blocks; instant steps (<c>do</c>, an <c>async</c> telegraph, the start of a <c>wait</c>) run on the same tick.
/// An attack ends when its steps are done and every <c>async</c> strike it started has finished.
/// </summary>
internal static class PatternRunner
{
    /// <summary>The gap an interrupted attack leaves at least (a threshold or a freeze; the Warden's coded 30 f).</summary>
    public const int InterruptGap = 30;

    public static void Tick(CompiledPattern p, PatternState s, IPatternRuntime ctx)
    {
        int phase = Math.Clamp(ctx.BossPhase, 0, p.Phases.Length - 1);
        PatternPhase ph = p.Phases[phase];
        for (int c = 0; c < p.ClockCount; c++) s.Clocks[c]++;
        TickAsync(p, s, ctx);
        if (s.InFlight)
        {
            Continue(p, s, ctx, ph);
            return;
        }
        if (p.Leave >= 0 && (ctx.SittingOut || ctx.Away))
        {
            (s.Attack, s.Entry, s.Last, s.Streak, s.Gap) = (p.Leave, -1, p.Leave, 1, 0);
            Push(s, p.AttackLists[p.Leave], 0);
            Continue(p, s, ctx, ph);
            return;
        }
        if (ph.OnEnter >= 0 && (s.EnteredMask & (1 << phase)) == 0)
        {
            s.EnteredMask |= 1 << phase;
            s.OnEnter = true;
            Push(s, ph.OnEnter, 0);
            Continue(p, s, ctx, ph);
            return;
        }
        if (s.Gap > 0 && !s.MustShow)
        {
            s.Gap--;
            Idle(ph, ctx);
            return;
        }
        int pick = s.MustShow && ph.ShowFirst >= 0 && ctx.TargetPlayer(out _, out _, out _) ? ph.ShowFirst : Pick(p, s, ctx, ph, phase);
        if (pick < 0)
        {
            Idle(ph, ctx);
            return;
        }
        PatternEntry e = ph.Attacks[pick];
        s.Streak = e.Attack == s.Last ? Math.Min(s.Streak + 1, 15) : 1;
        s.Last = e.Attack;
        s.Attack = e.Attack;
        s.Entry = pick;
        if (e.If?.Pending is int pend and >= 0) s.Pending &= ~(1 << pend);
        if (e.Clock >= 0 && !e.ResetAtEnd) s.Clocks[e.Clock] = 0;
        Push(s, p.AttackLists[e.Attack], 0);
        Continue(p, s, ctx, ph);
    }

    /// <summary>A threshold (or freeze) cut the attack short: the piece cleans up; the gap is at least <see cref="InterruptGap"/>.</summary>
    public static void Interrupt(CompiledPattern p, PatternState s, IPatternRuntime ctx)
    {
        if (!s.InFlight) return;
        int hold = p.InterruptGapFrames;
        if (s.Active && s.Depth > 0 && p.Lists[s.List[s.Depth - 1]][s.Index[s.Depth - 1]] is UseStep u)
        {
            hold = Math.Max(hold, u.Piece.InterruptGap(u.Params, s.Piece));
            u.Piece.Interrupt(u.Params, ref s.Piece, ctx);
        }
        // As coded (Q-176 (b)): the legacy Warden's gap counter also counted the shock ring's age, so a threshold during the
        // ring left at least that many frames of gap.
        for (int i = 0; i < s.AsyncCount; i++) hold = Math.Max(hold, s.Async[i].Age);
        // As coded for the Lockdown AI's purge ring: a threshold during a ring strike leaves at least the ring's age.
        if (s.Active && s.StepTelegraph >= 0) hold = Math.Max(hold, s.StepAge);
        for (int i = 0; i < s.AsyncCount; i++) ctx.EndTelegraph(s.Async[i].Telegraph);
        if (s.StepTelegraph >= 0) ctx.EndTelegraph(s.StepTelegraph);
        s.AsyncCount = 0;
        s.StepTelegraph = -1;
        s.Depth = 0;
        s.Active = false;
        s.Piece = PieceState.Fresh;
        s.Attack = s.Entry = -1;
        s.OnEnter = false;
        s.Gap = Math.Max(s.Gap, Math.Max(hold, s.OwedGap));
        s.OwedGap = 0;
    }

    private static void Idle(PatternPhase ph, IPatternRuntime ctx)
    {
        if (ph.Idle is not CompiledBehaviour b) { ctx.Hold(); return; }
        var scratch = new BehaviourState { Telegraph = -1 }; // idle behaviours are movement only (validated), so stateless
        b.Behaviour.Tick(b.Params, ref scratch, ctx);
    }

    private static int Pick(CompiledPattern p, PatternState s, IPatternRuntime ctx, PatternPhase ph, int phase)
    {
        if (ph.Attacks.Length == 0) return -1;
        bool hasTarget = ctx.TargetPlayer(out float tx, out float ty, out float td);
        if (!hasTarget || (ph.UsesAttackToken && !ctx.CanStartAttack)) return -1; // attacks aim at a player; the shared gate
        Span<bool> allowed = stackalloc bool[ph.Attacks.Length];
        Span<bool> eligible = stackalloc bool[ph.Attacks.Length];
        for (int i = 0; i < ph.Attacks.Length; i++)
        {
            PatternEntry e = ph.Attacks[i];
            bool streak = e.MaxStreak > 0 && s.Last == e.Attack && s.Streak >= e.MaxStreak;
            bool clockOk = e.Clock < 0 || ClockDue(e, s, ctx);
            allowed[i] = !streak && clockOk && !(p.Big[e.Attack] && ctx.BigAttacksTaken);
            eligible[i] = allowed[i] && Holds(e.If, s, ctx, phase, tx, ty, td);
        }
        if (ph.Weighted)
        {
            for (int i = 0; i < ph.Attacks.Length; i++) if (ph.Attacks[i].Clock >= 0 && eligible[i]) return i; // due clocks first, list order
            float total = 0f;
            for (int i = 0; i < ph.Attacks.Length; i++) if (ph.Attacks[i].Clock < 0 && eligible[i]) total += ph.Attacks[i].Weight;
            if (total > 0f)
            {
                float r = ctx.Random.NextFloat() * total;
                for (int i = 0; i < ph.Attacks.Length; i++)
                {
                    if (ph.Attacks[i].Clock >= 0 || !eligible[i]) continue;
                    r -= ph.Attacks[i].Weight;
                    if (r < 0f) return i;
                }
                for (int i = ph.Attacks.Length - 1; i >= 0; i--) if (ph.Attacks[i].Clock < 0 && eligible[i]) return i;
            }
        }
        else
            for (int i = 0; i < ph.Attacks.Length; i++) if (eligible[i]) return i;
        // maxStreak left nothing valid: ignore `if` among the attacks still allowed (the Warden's "never three in a row" flip).
        for (int i = 0; i < ph.Attacks.Length; i++)
            if (allowed[i] && ph.Attacks[i].Clock < 0 && (ph.Attacks[i].If?.Pending ?? -1) < 0 && AnyStreakBlocked(ph, s)) return i;
        return -1;
    }

    private static bool AnyStreakBlocked(PatternPhase ph, PatternState s)
    {
        foreach (PatternEntry e in ph.Attacks)
            if (e.MaxStreak > 0 && s.Last == e.Attack && s.Streak >= e.MaxStreak) return true;
        return false;
    }

    private static bool ClockDue(PatternEntry e, PatternState s, IPatternRuntime ctx)
    {
        float seconds = ctx.Resolve(e.EverySeconds!);
        return seconds > 0f && s.Clocks[e.Clock] >= (int)MathF.Round(seconds * SimConstants.TickRate);
    }

    private static bool Holds(PatternCondition? c, PatternState s, IPatternRuntime ctx, int phase, float tx, float ty, float td)
    {
        if (c == null) return true;
        Content.PatternConditionDef d = c.Def;
        if (d.PhaseAtLeast is int pa && phase < pa) return false;
        if (d.PlayersUpAtLeast is int up && ctx.PlayersUp < up) return false;
        if (d.PlayersUpAtMost is int most && ctx.PlayersUp > most) return false;
        if (d.FromDifficulty is string from && !ctx.StepReached(from)) return false;
        if (d.BeforeDifficulty is string before && ctx.StepReached(before)) return false;
        if (d.Leashed is bool leashed && ctx.SomeoneLeashed != leashed) return false;
        if (d.Alone is bool alone && ctx.AloneInFight != alone) return false;
        if (c.Pending >= 0 && (s.Pending & (1 << c.Pending)) == 0) return false;
        if (d.ClearShot is bool cs && ctx.ClearShot(tx, ty) != cs) return false;
        if (d.InRange is float r && !(td <= r)) return false;
        if (d.OutOfRange is float o && !(td > o)) return false;
        return true;
    }

    private static bool StepHolds(PatternCondition? c, PatternState s, IPatternRuntime ctx)
    {
        if (c == null) return true;
        bool has = ctx.TargetPlayer(out float x, out float y, out float d);
        if (!has && (c.Def.ClearShot != null || c.Def.InRange != null || c.Def.OutOfRange != null)) return false;
        return Holds(c, s, ctx, Math.Max(0, ctx.BossPhase), x, y, d);
    }

    private static void Push(PatternState s, int list, int repeat)
    {
        if (s.Depth >= PatternLimits.MaxDepth) throw new InvalidOperationException("pattern step lists nest too deep");
        s.List[s.Depth] = list;
        s.Index[s.Depth] = 0;
        s.Repeat[s.Depth] = repeat;
        s.Depth++;
    }

    /// <summary>Run steps until one blocks, or end the attack.</summary>
    private static void Continue(CompiledPattern p, PatternState s, IPatternRuntime ctx, PatternPhase ph)
    {
        while (true)
        {
            if (s.Depth == 0)
            {
                ctx.Hold();
                if (s.AsyncCount > 0) return; // the recovery lasts until its async strikes are done
                End(p, s, ctx, ph);
                return;
            }
            int top = s.Depth - 1;
            PatternStep[] list = p.Lists[s.List[top]];
            if (s.Index[top] >= list.Length)
            {
                if (s.Repeat[top] > 0) { s.Repeat[top]--; s.Index[top] = 0; continue; }
                s.Depth--;
                continue;
            }
            PatternStep step = list[s.Index[top]];
            if (!s.Active)
            {
                if (!StepHolds(step.If, s, ctx)) { s.Index[top]++; continue; }
                if (StartStep(p, s, ctx, step, s.List[top], s.Index[top])) return; // it blocks
                continue;
            }
            if (!ResumeStep(p, s, ctx, step, ph)) return; // still blocking
        }
    }

    /// <summary>Start a step. True = it blocks (the top stays on it, active); false = done (the index moved on).</summary>
    private static bool StartStep(CompiledPattern p, PatternState s, IPatternRuntime ctx, PatternStep step, int listId, int index)
    {
        int top = s.Depth - 1;
        switch (step)
        {
            case WaitStep w:
                s.Wait = (int)ctx.Resolve(w.Frames);
                if (s.Wait <= 0) { s.Index[top]++; return false; }
                s.Active = true;
                return true;
            case DoStep d:
                s.Index[top]++;
                foreach (CompiledVerbCall call in d.Calls) call.Verb.Execute(call.Params, ctx.Verbs);
                return false;
            case RepeatStep r:
                s.Index[top]++;
                int times = (int)ctx.Resolve(r.Times);
                if (times > 0) Push(s, r.Body, times - 1);
                return false;
            case UseStep u:
                s.Piece = PieceState.Fresh;
                u.Piece.Start(u.Params, ref s.Piece, ctx);
                s.Active = true;
                return true;
            case TelegraphStep t:
                int id = BeginTelegraph(t, ctx);
                if (t.Async)
                {
                    s.Index[top]++;
                    if (s.AsyncCount < PatternLimits.MaxAsync) s.Async[s.AsyncCount++] = new AsyncStrike { Telegraph = id, List = listId, Index = index, Age = -t.StrikeDelay };
                    else ctx.EndTelegraph(id); // over the cap: dropped (validation keeps patterns under it)
                    return false;
                }
                s.StepTelegraph = id;
                s.StepAge = -t.StrikeDelay;
                s.Active = true;
                return true;
        }
        s.Index[top]++;
        return false;
    }

    /// <summary>Tick an active step. True = it finished (the index moved on, maybe into a branch).</summary>
    private static bool ResumeStep(CompiledPattern p, PatternState s, IPatternRuntime ctx, PatternStep step, PatternPhase ph)
    {
        int top = s.Depth - 1;
        switch (step)
        {
            case WaitStep w:
                if (w.Hold) ctx.Hold();
                else Idle(ph, ctx);
                if (--s.Wait > 0) return false;
                break;
            case UseStep u:
                PieceResult r = u.Piece.Tick(u.Params, ref s.Piece, ctx);
                if (!r.Done) return false;
                s.Active = false;
                s.Index[top]++;
                if (u.On.TryGetValue(r.Outcome, out int branch)) Push(s, branch, 0);
                return true;
            case TelegraphStep t:
                ctx.Hold();
                if (!StrikeTick(t, ref s.StepTelegraph, ref s.StepAge, ctx)) return false;
                break;
        }
        s.Active = false;
        s.Index[top]++;
        return true;
    }

    private static void TickAsync(CompiledPattern p, PatternState s, IPatternRuntime ctx)
    {
        for (int i = 0; i < s.AsyncCount; i++)
        {
            ref AsyncStrike a = ref s.Async[i];
            var t = (TelegraphStep)p.Lists[a.List][a.Index];
            if (!StrikeTick(t, ref a.Telegraph, ref a.Age, ctx)) continue;
            s.Async[i] = s.Async[--s.AsyncCount];
            i--;
        }
    }

    /// <summary>One tick of a telegraph's strike after its wind-up. True = finished (the telegraph is gone).</summary>
    private static bool StrikeTick(TelegraphStep t, ref int telegraph, ref int age, IPatternRuntime ctx)
    {
        if (!ctx.TelegraphAlive(telegraph)) { telegraph = -1; return true; }
        if (!ctx.TelegraphReady(telegraph)) return false;
        if (age < 0) { age++; return false; } // a strike delay after impact
        switch (t.Strike)
        {
            case StrikeMode.Ring:
            {
                // The ring expands from its start radius at its speed; a player in the band is hit once.
                float r = t.RingStart + t.RingSpeed * ++age / SimConstants.TickRate;
                ctx.HitPlayersInRing(telegraph, r - t.RingBand * 0.5f, r + t.RingBand * 0.5f, t.Damage, DamageKind.Hit);
                if (r < t.RingMax) return false;
                break;
            }
            case StrikeMode.Once:
                ctx.HitPlayersInTelegraph(telegraph, t.Damage, DamageKind.Hit);
                break;
        }
        ctx.EndTelegraph(telegraph);
        telegraph = -1;
        return true;
    }

    private static int BeginTelegraph(TelegraphStep t, IPatternRuntime ctx)
    {
        (float dx, float dy) = (1f, 0f);
        if (t.Aim == TelegraphAim.Facing) (dx, dy) = ctx.Facing;
        else if (t.Aim == TelegraphAim.Target && ctx.TargetPlayer(out float px, out float py, out float d) && d > 1e-4f)
            (dx, dy) = ((px - ctx.X) / d, (py - ctx.Y) / d);
        float length = t.ToWall ? MathF.Max(1f, ctx.RayLength(dx, dy, t.Length)) : t.Length;
        int id = ctx.BeginTelegraph(t.Shape, dx, dy, length, t.Width, (int)ctx.Resolve(t.WindupFrames), t.Count);
        if (t.Strike == StrikeMode.Ring) ctx.SetTelegraphRing(id, t.RingStart); // presentation: the ring's start radius
        return id;
    }

    private static void End(CompiledPattern p, PatternState s, IPatternRuntime ctx, PatternPhase ph)
    {
        int? gap = s.Entry >= 0 && s.Entry < ph.Attacks.Length ? ph.Attacks[s.Entry].GapFrames : null;
        if (s.Entry >= 0 && s.Entry < ph.Attacks.Length && ph.Attacks[s.Entry] is { Clock: >= 0, ResetAtEnd: true } e) s.Clocks[e.Clock] = 0;
        s.Gap = gap ?? ph.GapFrames;
        if (ph.ShowFirst >= 0 && s.Attack == ph.Attacks[ph.ShowFirst].Attack) (s.Shown, s.MustShow) = (true, false);
        float scale = ctx.PauseScale;
        if (scale != 1f) s.Gap = (int)MathF.Round(s.Gap * scale);
        s.Gap = Math.Max(s.Gap, s.OwedGap);
        s.OwedGap = 0;
        s.Attack = s.Entry = -1;
        s.OnEnter = false;
    }
}
