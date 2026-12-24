using System;
using System.Collections.Generic;
using Evolve.Core.Simulation;
using Godot;

namespace Evolve.Client;

/// <summary>Biome 2 spawner looks: a Hive Node's mouth lights up while a brood is coming. Presentation only.</summary>
public sealed partial class WorldView
{
    private readonly List<MeshInstance3D> _maws = [];
    private readonly Mesh _mawMesh = new SphereMesh { Radius = 0.42f, Height = 0.42f, RadialSegments = 12, Rings = 4, IsHemisphere = true };
    private StandardMaterial3D? _mawMat;

    private void RenderBroods(World w)
    {
        int n = 0;
        foreach (EnemyState e in w.Enemies)
        {
            if (!w.Brooding(e)) continue;
            _mawMat ??= new StandardMaterial3D { AlbedoColor = HostileColor.Lerp(Colors.White, 0.45f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, DisableFog = true };
            MeshInstance3D m = FromPool(_maws, n++, _mawMesh, _mawMat);
            float swell = 1f + 0.18f * MathF.Sin((float)_time * 18f);
            m.Transform = new Transform3D(Basis.FromScale(new Vector3(swell, swell, swell)), new Vector3(e.X, 1.62f, -e.Y));
        }
        HideFrom(_maws, n);
    }
}
