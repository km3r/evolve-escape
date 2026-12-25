using System;
using System.Collections.Generic;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client;

/// <summary>
/// What flies to a telegraph's spot before it lands (<see cref="TelegraphState.AirTicks"/>): a Spitter's lob as a glob on
/// an arc with a shadow under it, and an enemy's own leap (Slammer) as height on its body. Presentation only.
/// </summary>
public sealed partial class WorldView
{
    private readonly List<MeshInstance3D> _flightNodes = [], _flightShadows = [];
    private readonly Mesh _flightMesh = new SphereMesh { Radius = 0.3f, Height = 0.6f, RadialSegments = 10, Rings = 5 };
    private readonly Mesh _flightShadowMesh = new CylinderMesh { TopRadius = 0.32f, BottomRadius = 0.32f, Height = 0.01f, RadialSegments = 12 };
    private StandardMaterial3D? _flightMat, _flightShadowMat;

    /// <summary>How far through its flight (0-1), or -1 while it's still on the ground.</summary>
    private static float FlightProgress(in TelegraphState t, float tick) =>
        t.AirTicks <= 0 || t.ImpactTick - tick > t.AirTicks ? -1f : Math.Clamp(1f - (t.ImpactTick - tick) / t.AirTicks, 0f, 1f);

    private void RenderFlights(World w, float a)
    {
        _flightMat ??= new StandardMaterial3D { AlbedoColor = HostileColor.Lerp(Colors.White, 0.25f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, DisableFog = true };
        _flightShadowMat ??= new StandardMaterial3D { AlbedoColor = new Color(0f, 0f, 0f, 0.45f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
        int n = 0;
        foreach (TelegraphState t in w.Telegraphs)
        {
            float k = t.EnemyId < 0 ? FlightProgress(t, w.Tick + a) : -1f;
            if (k < 0f || k >= 1f) continue;
            if (n == _flightNodes.Count)
            {
                _flightNodes.Add(new MeshInstance3D { Mesh = _flightMesh, MaterialOverride = _flightMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
                _flightShadows.Add(new MeshInstance3D { Mesh = _flightShadowMesh, MaterialOverride = _flightShadowMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
                _root.AddChild(_flightNodes[n]);
                _root.AddChild(_flightShadows[n]);
            }
            float x = Lerp(t.FromX, t.X, k), y = Lerp(t.FromY, t.Y, k);
            _flightNodes[n].Visible = _flightShadows[n].Visible = true;
            _flightNodes[n].Position = new Vector3(x, 1.2f * (1f - k) + 12f * k * (1f - k), -y);
            _flightShadows[n].Position = new Vector3(x, 0.06f, -y);
            n++;
        }
        for (int i = n; i < _flightNodes.Count; i++) _flightNodes[i].Visible = _flightShadows[i].Visible = false;
    }

    /// <summary>How high this enemy is off the ground in its own leap (0 = not leaping).</summary>
    private static float LeapHeight(World w, int enemyId)
    {
        foreach (TelegraphState t in w.Telegraphs)
            if (t.EnemyId == enemyId && t.AirTicks > 0)
            {
                float k = FlightProgress(t, w.Tick);
                return k is > 0f and < 1f ? 9f * k * (1f - k) : 0f;
            }
        return 0f;
    }
}
