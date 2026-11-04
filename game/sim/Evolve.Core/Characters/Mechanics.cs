using System;
using Evolve.Core.Effects;
using Evolve.Core.Simulation;

namespace Evolve.Core.Characters;

/// <summary>
/// A character mechanic's per-player state: plain fields the world stores, hashes and passes by ref. What each field
/// means is up to the mechanic (the heat gauge: <see cref="Gauge"/> = heat).
/// </summary>
public struct MechanicState
{
    /// <summary>The starting state (no warning running).</summary>
    public static MechanicState Fresh => new() { WarnStart = -1 };

    public float Gauge;
    /// <summary>Ticks left in the mechanic's active phase (the heat gauge: the vent).</summary>
    public int Active;
    public int Lockout;
    public int SinceCycle;
    public int WarnStart;
    public bool Latched;
}

/// <summary>Signals a mechanic sends to the world; they become <see cref="SimEventType.Mechanic"/> events (HUD flash, sounds).</summary>
public enum MechanicSignal : byte
{
    /// <summary>A self-disable is coming (heat gauge: from 80%). Comes at least 30 frames before <see cref="ActiveStart"/>.</summary>
    Warning,
    /// <summary>The active phase started (heat gauge: vent).</summary>
    ActiveStart,
    ActiveEnd,
}

/// <summary>What the HUD shows for a mechanic: a 0–1 gauge, the cap it can't pass now, and the warning / active flags.</summary>
public readonly record struct MechanicView(string Label, float Gauge, float Cap, bool Warning, bool Active);

/// <summary>The world as a character mechanic sees it: one player.</summary>
public interface ICharacterMechanicContext
{
    int Tick { get; }
    int Slot { get; }
    bool IsDashing { get; }
    void Signal(MechanicSignal signal);
}

/// <summary>
/// A character's rule that stats and tags can't express (ADR-0003 §5 plug-in pattern), referenced from character data as
/// <c>"mechanic": { "use": "mechanic/heat-gauge", "params": { ... } }</c>. Same contract as other plug-ins: no mutable
/// state of its own (all of it is in <see cref="MechanicState"/>), deterministic, the world only through the context.
/// The world calls <see cref="OnCycle"/> for each weapon cycle (a shot, swing, lob, mine, drone shot; an aura pulse or a
/// saw revolution only when it hit something), <see cref="OnDash"/> when the player dashes, and <see cref="Tick"/> once per tick.
/// </summary>
public interface ICharacterMechanic
{
    /// <summary><c>mechanic/&lt;name&gt;</c>.</summary>
    string Id { get; }
    Type ParamsType { get; }
    void Validate(object parameters, ParamValidation validation);
    void Tick(object parameters, ref MechanicState state, ICharacterMechanicContext context);
    void OnCycle(object parameters, ref MechanicState state, float baseAttacksPerSecond, ICharacterMechanicContext context);
    void OnDash(object parameters, ref MechanicState state, ICharacterMechanicContext context);
    /// <summary>Added to the player's attack-speed pool (additive, before the stat clamp).</summary>
    float AttackSpeedBonus(object parameters, in MechanicState state);
    /// <summary>Multiplies walking speed (never the dash).</summary>
    float MoveSpeedScale(object parameters, in MechanicState state);
    /// <summary>True while every weapon cycle of this player stops (placed mines, clouds and DoTs keep working).</summary>
    bool WeaponsStopped(object parameters, in MechanicState state);
    MechanicView View(object parameters, in MechanicState state);
}

public abstract class CharacterMechanic<TParams> : ICharacterMechanic where TParams : class
{
    public abstract string Id { get; }
    public Type ParamsType => typeof(TParams);
    void ICharacterMechanic.Validate(object p, ParamValidation v) => Validate((TParams)p, v);
    void ICharacterMechanic.Tick(object p, ref MechanicState s, ICharacterMechanicContext c) => Tick((TParams)p, ref s, c);
    void ICharacterMechanic.OnCycle(object p, ref MechanicState s, float aps, ICharacterMechanicContext c) => OnCycle((TParams)p, ref s, aps, c);
    void ICharacterMechanic.OnDash(object p, ref MechanicState s, ICharacterMechanicContext c) => OnDash((TParams)p, ref s, c);
    float ICharacterMechanic.AttackSpeedBonus(object p, in MechanicState s) => AttackSpeedBonus((TParams)p, s);
    float ICharacterMechanic.MoveSpeedScale(object p, in MechanicState s) => MoveSpeedScale((TParams)p, s);
    bool ICharacterMechanic.WeaponsStopped(object p, in MechanicState s) => WeaponsStopped((TParams)p, s);
    MechanicView ICharacterMechanic.View(object p, in MechanicState s) => View((TParams)p, s);
    protected virtual void Validate(TParams p, ParamValidation v) { }
    protected abstract void Tick(TParams p, ref MechanicState s, ICharacterMechanicContext c);
    protected virtual void OnCycle(TParams p, ref MechanicState s, float baseAttacksPerSecond, ICharacterMechanicContext c) { }
    protected virtual void OnDash(TParams p, ref MechanicState s, ICharacterMechanicContext c) { }
    protected virtual float AttackSpeedBonus(TParams p, in MechanicState s) => 0f;
    protected virtual float MoveSpeedScale(TParams p, in MechanicState s) => 1f;
    protected virtual bool WeaponsStopped(TParams p, in MechanicState s) => false;
    protected abstract MechanicView View(TParams p, in MechanicState s);
}

public sealed record CompiledMechanic(ICharacterMechanic Mechanic, object Params);

// ---------------------------------------------------------------- Overclocked's heat gauge

/// <summary>Parameters of <c>mechanic/heat-gauge</c> (overclocked.md "Unique rules"). Fractions: 1 = 100% heat.</summary>
public sealed record HeatGaugeParams
{
    /// <summary>Heat each weapon adds per second at its base rate (heat per cycle = this ÷ base attacks per second).</summary>
    public float HeatPerWeaponSecond { get; init; } = 0.03f;
    /// <summary>Attack-speed bonus at <see cref="BonusFullAt"/> heat (linear from 0, flat above).</summary>
    public float MaxAttackSpeedBonus { get; init; } = 0.5f;
    public float BonusFullAt { get; init; } = 0.9f;
    /// <summary>Ticks without a heat cycle before heat decays.</summary>
    public int CoolDelayTicks { get; init; } = 60;
    public float DecayPerSecond { get; init; } = 0.2f;
    public float DashShed { get; init; } = 0.06f;
    public float WarnAt { get; init; } = 0.8f;
    /// <summary>The vent can't start until the warning has run this long (self-disable rule: ≥ 30 frames).</summary>
    public int WarnMinTicks { get; init; } = 30;
    /// <summary>Vent length (self-disable rule: ≤ 45 frames).</summary>
    public int VentTicks { get; init; } = 42;
    public float VentMoveScale { get; init; } = 0.5f;
    public float HeatAfterVent { get; init; } = 0.3f;
    /// <summary>After a vent, heat can't pass <see cref="LockoutCap"/> for this long (global self-disable lockout: 300 frames).</summary>
    public int LockoutTicks { get; init; } = 300;
    public float LockoutCap { get; init; } = 0.9f;
}

/// <summary>
/// <c>mechanic/heat-gauge</c> (Overclocked): firing builds heat, heat gives attack speed, and at 100% the player vents
/// (weapons stop, half move speed). The vent latches the first tick heat reaches 100% (interactions.md §5.11 G05): it
/// waits for the ≥ 30-frame warning and for any dash to end, and nothing cancels it. After it, heat is capped for 300 frames.
/// </summary>
public sealed class HeatGauge : CharacterMechanic<HeatGaugeParams>
{
    public override string Id => "mechanic/heat-gauge";

    protected override void Validate(HeatGaugeParams p, ParamValidation v)
    {
        if (!(p.HeatPerWeaponSecond > 0f)) v.Error("heatPerWeaponSecond", "must be > 0");
        if (p.WarnMinTicks < 30) v.Error("warnMinTicks", "the self-disable warning must run at least 30 frames");
        if (p.VentTicks is < 1 or > 45) v.Error("ventTicks", "a self-disable lasts 1-45 frames");
        if (p.LockoutTicks < 300) v.Error("lockoutTicks", "the self-disable lockout is at least 300 frames");
        if (!(p.WarnAt > 0f && p.WarnAt < 1f)) v.Error("warnAt", "must be between 0 and 1");
        if (!(p.LockoutCap > 0f && p.LockoutCap < 1f)) v.Error("lockoutCap", "must be between 0 and 1 (below the vent)");
        if (!(p.BonusFullAt > 0f && p.BonusFullAt <= 1f)) v.Error("bonusFullAt", "must be in (0, 1]");
        if (p.HeatAfterVent < 0f || p.HeatAfterVent >= p.WarnAt) v.Error("heatAfterVent", "must be >= 0 and below warnAt");
        if (p.DashShed < 0f || p.DecayPerSecond < 0f || p.CoolDelayTicks < 0) v.Error("dashShed", "dashShed, decayPerSecond and coolDelayTicks must be >= 0");
        if (!(p.VentMoveScale >= 0f && p.VentMoveScale <= 1f)) v.Error("ventMoveScale", "must be 0-1");
    }

    protected override void Tick(HeatGaugeParams p, ref MechanicState s, ICharacterMechanicContext c)
    {
        if (s.Active > 0)
        {
            if (--s.Active > 0) return;
            s.Gauge = p.HeatAfterVent;
            s.Lockout = p.LockoutTicks;
            s.Latched = false;
            s.WarnStart = -1;
            c.Signal(MechanicSignal.ActiveEnd);
            return;
        }
        if (s.Lockout > 0) s.Lockout--;
        if (s.SinceCycle < int.MaxValue / 2) s.SinceCycle++;
        if (!s.Latched && s.SinceCycle > p.CoolDelayTicks) s.Gauge = MathF.Max(0f, s.Gauge - p.DecayPerSecond * SimConstants.TickSeconds);
        Check(p, ref s, c);
        if (s.Latched && s.WarnStart >= 0 && c.Tick - s.WarnStart >= p.WarnMinTicks && !c.IsDashing)
        {
            s.Active = p.VentTicks;
            s.Gauge = 1f;
            c.Signal(MechanicSignal.ActiveStart);
        }
    }

    protected override void OnCycle(HeatGaugeParams p, ref MechanicState s, float baseAttacksPerSecond, ICharacterMechanicContext c)
    {
        if (s.Active > 0) return;
        s.SinceCycle = 0;
        s.Gauge += p.HeatPerWeaponSecond / MathF.Max(0.01f, baseAttacksPerSecond);
        Check(p, ref s, c);
    }

    protected override void OnDash(HeatGaugeParams p, ref MechanicState s, ICharacterMechanicContext c)
    {
        if (s.Active > 0) return;
        s.Gauge = MathF.Max(0f, s.Gauge - p.DashShed); // never unlatches a vent (G05)
    }

    /// <summary>Clamp to the current cap, latch at 100%, and start the warning clock at 80% (or on the latch).</summary>
    private static void Check(HeatGaugeParams p, ref MechanicState s, ICharacterMechanicContext c)
    {
        s.Gauge = MathF.Min(s.Gauge, s.Lockout > 0 ? p.LockoutCap : 1f);
        if (!s.Latched && s.Gauge >= 1f) s.Latched = true;
        bool warn = s.Latched || s.Gauge >= p.WarnAt;
        if (warn && s.WarnStart < 0)
        {
            s.WarnStart = c.Tick;
            c.Signal(MechanicSignal.Warning);
        }
        else if (!warn) s.WarnStart = -1;
    }

    protected override float AttackSpeedBonus(HeatGaugeParams p, in MechanicState s) =>
        s.Active > 0 ? 0f : p.MaxAttackSpeedBonus * MathF.Min(1f, s.Gauge / p.BonusFullAt);

    protected override float MoveSpeedScale(HeatGaugeParams p, in MechanicState s) => s.Active > 0 ? p.VentMoveScale : 1f;

    protected override bool WeaponsStopped(HeatGaugeParams p, in MechanicState s) => s.Active > 0;

    protected override MechanicView View(HeatGaugeParams p, in MechanicState s) =>
        new("HEAT", s.Gauge, s.Lockout > 0 ? p.LockoutCap : 1f, s.Active == 0 && (s.Latched || s.Gauge >= p.WarnAt), s.Active > 0);
}
