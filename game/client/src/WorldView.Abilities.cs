using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client;

/// <summary>
/// The character abilities of Q-236 on the floor: Bulwark's shield (five plates in front that light up while the charge gets ready,
/// a ring round everyone it covers), the ring of a broken link (both hit harder while it closes), and Triage's mist reaching
/// whoever is hurt most. Swarm Host's target wears the lock brackets, and its aim arrow shows.
/// </summary>
public sealed partial class WorldView
{
    private const int ShieldPlates = 5;
    private const float PlateDegrees = 24f, PlateGapDegrees = 4f;
    private static readonly Color MendColor = new("#5FD6C0"), BreakColor = new("#FFB454");

    private readonly List<MeshInstance3D> _shieldPlates = [], _coverRings = [], _breakRings = [];
    private ArrayMesh? _shieldPlate, _coverRing, _breakRing;
    private readonly StandardMaterial3D?[] _plateLit = new StandardMaterial3D?[SimConstants.MaxPlayers];
    private StandardMaterial3D? _plateDim, _breakMat;

    private static StandardMaterial3D FloorMat(Color c, float alpha) => new()
    {
        AlbedoColor = c with { A = alpha }, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };

    private void RenderAbilities(World w)
    {
        int plates = 0, covers = 0, breaks = 0;
        for (int p = 0; p < SimConstants.MaxPlayers && !Cinematic; p++)
        {
            if (!w.IsActive(p) || w.IsOut(p)) continue;
            Vector3 at = PlayerPosition(p) with { Y = 0.05f };
            if (w.Character(p) is CharacterDef c && Presentation.Entry(c.Id)?.Charge is Evolve.Ui.ChargeLookDef look)
            {
                Shield(w, p, at, c, ref plates);
                for (int q = 0; q < SimConstants.MaxPlayers; q++) // whoever its last charge covers
                {
                    if (!w.IsActive(q) || w.IsOut(q) || w.BuffTicksLeft(q, look.Buff) <= 0) continue;
                    MeshInstance3D ring = FromPool(_coverRings, covers++, _coverRing ??= NotchedRing(0.86f, 1.02f, 4, 0.22f), LitPlate(p));
                    ring.MaterialOverride = LitPlate(p);
                    ring.Position = PlayerPosition(q) with { Y = 0.045f };
                    ring.Rotation = new Vector3(0f, A11y.ReducedMotion ? 0f : (float)_time * 1.5f, 0f);
                }
            }
            if (w.LinkBreakTicksLeft(p) is > 0 and int left)
            {
                MeshInstance3D ring = FromPool(_breakRings, breaks++, _breakRing ??= NotchedRing(0.88f, 1f, 12, 0.4f), _breakMat ??= FloorMat(BreakColor, 0.85f));
                float size = 0.8f + 0.5f * Math.Clamp(left / (float)LinkBreakFrames(w), 0f, 1f); // it closes in as the bonus runs out
                ring.Position = at;
                ring.Scale = new Vector3(size, 1f, size);
                ring.Rotation = new Vector3(0f, A11y.ReducedMotion ? 0f : (float)_time * -2f, 0f);
            }
        }
        HideFrom(_shieldPlates, plates);
        HideFrom(_coverRings, covers);
        HideFrom(_breakRings, breaks);
    }

    /// <summary>How long the bonus of a broken link lasts in this team.</summary>
    private static int LinkBreakFrames(World w)
    {
        int frames = 1;
        for (int p = 0; p < SimConstants.MaxPlayers; p++) frames = Math.Max(frames, w.Character(p)?.Link?.BreakFrames ?? 0);
        return frames;
    }

    private StandardMaterial3D LitPlate(int p) => _plateLit[p] ??= FloorMat(PlayerColors[p].Lerp(Colors.White, 0.35f), 0.9f);

    /// <summary>Five plates in an arc the way the next dash goes: lit from the middle out as the charge gets ready, all of them when it is.</summary>
    private void Shield(World w, int p, Vector3 at, CharacterDef c, ref int plates)
    {
        int wait = w.CharacterEffectReadyIn(p), whole = 1;
        if (wait < 0) return;
        foreach (EffectDef fx in c.Effects) whole = Math.Max(whole, fx.CooldownFrames);
        int lit = wait == 0 ? ShieldPlates : (int)(ShieldPlates * (1f - wait / (float)whole));
        (float fx0, float fy) = w.Facing(p);
        float facing = MathF.Atan2(fy, fx0);
        _shieldPlate ??= ArcPlate(1.02f, 1.2f, PlateDegrees - PlateGapDegrees);
        for (int i = 0; i < ShieldPlates; i++)
        {
            int fromMiddle = Math.Abs(i - ShieldPlates / 2) * 2 - (i > ShieldPlates / 2 ? 1 : 0); // 0 1 2 3 4: the middle, then side by side
            MeshInstance3D plate = FromPool(_shieldPlates, plates++, _shieldPlate, _plateDim ??= FloorMat(new Color("#8A93A0"), 0.35f));
            plate.MaterialOverride = fromMiddle < lit ? LitPlate(p) : _plateDim;
            plate.Position = at;
            plate.Rotation = new Vector3(0f, facing + Mathf.DegToRad((i - ShieldPlates / 2) * PlateDegrees), 0f);
        }
    }

    /// <summary>A flat piece of a ring round +X.</summary>
    private static ArrayMesh ArcPlate(float inner, float outer, float degrees)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int steps = 6;
        float half = Mathf.DegToRad(degrees) / 2f;
        for (int j = 0; j < steps; j++)
        {
            float t0 = Mathf.Lerp(-half, half, j / (float)steps), t1 = Mathf.Lerp(-half, half, (j + 1) / (float)steps);
            Vector3 i0 = new(inner * Mathf.Cos(t0), 0f, inner * Mathf.Sin(t0)), o0 = new(outer * Mathf.Cos(t0), 0f, outer * Mathf.Sin(t0));
            Vector3 i1 = new(inner * Mathf.Cos(t1), 0f, inner * Mathf.Sin(t1)), o1 = new(outer * Mathf.Cos(t1), 0f, outer * Mathf.Sin(t1));
            st.SetNormal(Vector3.Up);
            st.AddVertex(i0); st.AddVertex(o0); st.AddVertex(o1);
            st.AddVertex(i0); st.AddVertex(o1); st.AddVertex(i1);
        }
        return st.Commit();
    }

    /// <summary>Triage's heal: a strand of mist to whoever got it, and a soft wave round them ("+7" comes from the heal itself).</summary>
    private void MendedLook(World w, in SimEvent e)
    {
        (float x, float y) = w.Position(e.Owner);
        if (e.EntityId != e.Owner) AddStreak(x, y, e.X, e.Y, MendColor, 0.16f, 0.4);
        AddFlash(e.X, e.Y, 1.3f, MendColor, 0.5);
    }

    /// <summary>Where a player's first small drone is, or null.</summary>
    private (float X, float Y)? SmallDrone(World w, int owner)
    {
        for (int k = 0; k < w.Deployables.KindCount; k++)
        {
            if (w.Content.DeployableKinds[k].Def.Drone is not { Orbit: > 0f }) continue;
            foreach (DeployableState d in w.Deployables.Of(k)) if (d.Owner == owner) return (d.X, d.Y);
        }
        return null;
    }
}
