using System.Collections.Generic;
using Evolve.Core.Effects;
using Evolve.Core.Simulation;

namespace Evolve.Core.Enemies;

public sealed record SnareParams
{
    public float Reach { get; init; } = 5f;
    public float Width { get; init; } = 0.9f;
    public required int WindupTicks { get; init; }
    public required float Damage { get; init; }
    public required DamageKind Kind { get; init; }
    /// <summary>A caught player can't get further from it than this. Inside, they walk, aim and shoot as normal.</summary>
    public float LeashRadius { get; init; } = 3f;
    public int LeashTicks { get; init; } = 90;
    /// <summary>After a leash ends, that player can't be caught again for this long.</summary>
    public int ImmuneTicks { get; init; } = 180;
    public int RecoveryTicks { get; init; } = 40;
    public int CooldownTicks { get; init; } = 210;
}

/// <summary>
/// <c>behaviour/snare</c> (Snare Vine): lashes along a fixed line and leashes whoever it hits. A dash, its death, a freeze
/// or a stun ends the leash (World.Leash.cs). Phases: 0 idle, 1 wind-up, 2 recovery.
/// </summary>
public sealed class SnareBehaviour : EnemyBehaviour<SnareParams>
{
    public override string Id => "behaviour/snare";

    protected override void Validate(SnareParams p, ParamValidation v)
    {
        if (!(p.Reach > 0f) || !(p.Width > 0f)) v.Error("reach", "reach and width must be > 0");
        if (!(p.LeashRadius >= 1.5f)) v.Error("leashRadius", "must be at least 1.5: a leash, never a root");
        if (p.LeashTicks is < 1 or > 180) v.Error("leashTicks", "must be 1 to 180");
        if (p.Damage < 0f) v.Error("damage", "must be >= 0");
    }

    protected override IEnumerable<int> WindupTicks(SnareParams p) => [p.WindupTicks];
    protected override IEnumerable<int> RecoveryTicks(SnareParams p) => [p.RecoveryTicks];

    protected override void Tick(SnareParams p, ref BehaviourState s, IEnemyContext ctx)
    {
        ctx.Hold();
        switch (s.Phase)
        {
            case 0:
                if (s.Cooldown > 0) { s.Cooldown--; return; }
                if (!ctx.TargetPlayer(out float px, out float py, out float d) || d > p.Reach || !ctx.ClearShot(px, py) || !ctx.CanStartAttack) return;
                s.DirX = d > 1e-4f ? (px - ctx.X) / d : 1f;
                s.DirY = d > 1e-4f ? (py - ctx.Y) / d : 0f;
                s.Telegraph = ctx.BeginTelegraph(TelegraphShape.Line, s.DirX, s.DirY, p.Reach, p.Width, p.WindupTicks);
                s.Phase = 1;
                return;
            case 1:
                if (!ctx.TelegraphReady(s.Telegraph)) return;
                ctx.LeashPlayersInTelegraph(s.Telegraph, p.LeashRadius, p.LeashTicks, p.ImmuneTicks); // before the hit: a dash through it isn't caught
                ctx.HitPlayersInTelegraph(s.Telegraph, p.Damage, p.Kind);
                ctx.EndTelegraph(s.Telegraph);
                s.Telegraph = -1;
                s.Phase = 2;
                s.Timer = p.RecoveryTicks;
                return;
            case 2:
                if (--s.Timer > 0) return;
                s.Phase = 0;
                s.Cooldown = p.CooldownTicks;
                return;
        }
    }
}
