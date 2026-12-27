using System;
using System.Collections.Generic;
using Evolve.Core.Simulation;
using Evolve.Ui;
using Godot;

namespace Evolve.Client;

/// <summary>
/// Weapon streams (playtest 2026-12-26, "flamethrower … weird attack animations"): a cone weapon whose look says
/// <c>"cone": "flame"</c> or <c>"spray"</c> pours a steady stream from its muzzle for as long as it keeps firing, instead of
/// flashing a flat wedge per pulse. Each puff flies out to the attack's own reach inside its own angle (both from the sim's
/// event), so the stream still shows what it hits. The same puffs are a swing's dust. Client only: its own random numbers.
/// </summary>
public sealed partial class WorldView
{
    private enum PuffKind { Flame, Droplet, Dust, Mist }

    /// <summary>One puff: it flies <c>Dist</c> along <c>Dir</c>, fast then slowing, and grows from <c>From</c> to <c>To</c> metres.</summary>
    private struct Puff
    {
        public Vector3 Start, Dir, Body;
        /// <summary>The player whose movement carries it, + 1 (0 = nobody): a stream keeps its true reach while its owner walks.</summary>
        public int Rider;
        public float Dist, Rise, Fall, Life, From, To, Seed, Alpha;
        public double Born;
        public PuffKind Kind;
        public Color Tint;
    }

    private struct ConeStream
    {
        public double Last;
        public Vector3 Dir;
        public float Reach, Half, Owed;
        public int Weapon;
        public bool ByHand;
    }

    private const int PuffCap = 640;
    /// <summary>A stream goes on this long after its last pulse, so pulses join into one stream.</summary>
    private const double StreamHold = 0.16;
    private readonly List<Puff> _puffs = [];
    private readonly ConeStream[,] _coneStreams = new ConeStream[SimConstants.MaxPlayers, MuzzleSlots];
    private readonly float[] _puffBuf = new float[PuffCap * 20];
    private readonly Random _puffRng = new(29);
    private MultiMesh? _puffMM;

    /// <summary>Puffs alive now (bench and self-test readouts).</summary>
    public int PuffsAlive => _puffs.Count;

    private float PuffRand(float lo, float hi) => lo + (hi - lo) * (float)_puffRng.NextDouble();

    /// <summary>One pulse of a stream weapon: keep its stream going along this direction.</summary>
    private void FeedStream(int p, int slot, in SimEvent e, bool byHand)
    {
        var d = new Vector3(e.DX - e.X, 0f, -(e.DY - e.Y));
        float reach = d.Length();
        if (reach < 0.05f) return;
        ref ConeStream s = ref _coneStreams[p, slot];
        if (_time - s.Last > StreamHold) s.Owed = 3f; // it lights at once
        (s.Last, s.Dir, s.Reach, s.Half, s.Weapon, s.ByHand) = (_time, d / reach, reach, e.Amount, e.Weapon, byHand);
    }

    private void RenderStreams(World w, float delta)
    {
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
            for (int i = 0; i < MuzzleSlots; i++)
            {
                ref ConeStream s = ref _coneStreams[p, i];
                if (s.Last <= 0 || _time - s.Last > StreamHold || !w.IsActive(p) || w.IsOut(p) || !_mzValid[p, i] || _mzWeapon[p, i] != s.Weapon) continue;
                bool flame = _look[s.Weapon].Cone == "flame";
                s.Owed += Math.Min(delta, 0.1f) * (flame ? 125f : 230f) * (s.ByHand ? 1f : 0.6f);
                Vector3 mouth = _mzWorld[p, i];
                Vector3 body = _players[p].Position;
                float left = MathF.Max(0.4f, s.Reach - new Vector3(mouth.X - body.X, 0f, mouth.Z - body.Z).Length()); // the attack reaches out from the body, the stream from the muzzle
                Color core = Core(p, s.Weapon);
                for (; s.Owed >= 1f; s.Owed -= 1f)
                {
                    // The whole cone, denser down the middle: the sum of two throws.
                    float turn = (PuffRand(-0.6f, 0.6f) + PuffRand(-0.32f, 0.32f)) * s.Half, to = PuffRand(0.7f, 1.2f);
                    Vector3 dir = new Basis(Vector3.Up, turn) * s.Dir;
                    double born = _time - PuffRand(0f, Math.Min(delta, 0.05f));
                    if (flame)
                        AddPuff(new Puff { Kind = PuffKind.Flame, Rider = p + 1, Body = body, Start = mouth, Dir = dir, Dist = (left - to * 0.4f) * PuffRand(0.78f, 1f), Rise = PuffRand(0.05f, 0.35f), Born = born, Life = PuffRand(0.28f, 0.42f), From = 0.2f, To = to, Tint = core, Alpha = s.ByHand ? 0.95f : 0.7f });
                    else if (_puffRng.Next(4) == 0)
                        AddPuff(new Puff { Kind = PuffKind.Mist, Rider = p + 1, Body = body, Start = mouth, Dir = dir, Dist = left * PuffRand(0.6f, 0.9f), Rise = 0.1f, Born = born, Life = PuffRand(0.35f, 0.5f), From = 0.18f, To = PuffRand(0.7f, 1.1f), Tint = core, Alpha = 0.55f });
                    else
                        AddPuff(new Puff { Kind = PuffKind.Droplet, Rider = p + 1, Body = body, Start = mouth, Dir = dir, Dist = left * PuffRand(0.55f, 1f), Rise = PuffRand(0.1f, 0.4f), Fall = mouth.Y - 0.05f, Born = born, Life = PuffRand(0.26f, 0.4f), From = PuffRand(0.1f, 0.18f), To = PuffRand(0.12f, 0.28f), Tint = core, Alpha = s.ByHand ? 0.95f : 0.7f });
                }
            }
        DrawPuffs();
    }

    private void AddPuff(Puff x)
    {
        if (_puffs.Count >= PuffCap) _puffs.RemoveAt(0);
        x.Seed = (float)_puffRng.NextDouble();
        _puffs.Add(x);
    }

    private void DrawPuffs()
    {
        _puffs.RemoveAll(x => _time - x.Born >= x.Life);
        if (_puffMM == null)
        {
            if (_puffs.Count == 0) return;
            _puffMM = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true,
                Mesh = new QuadMesh { Size = Vector2.One }, InstanceCount = PuffCap, CustomAabb = _lookBounds,
            };
            _lookRoot.AddChild(new MultiMeshInstance3D
            {
                Multimesh = _puffMM, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/puff.gdshader"), RenderPriority = 3 },
            });
        }
        int o = 0;
        foreach (Puff x in _puffs)
        {
            float a = Math.Clamp((float)((_time - x.Born) / x.Life), 0f, 1f), run = 1f - MathF.Pow(1f - a, 1.7f);
            Vector3 at = x.Start + x.Dir * (x.Dist * run) + Vector3.Up * (x.Rise * (x.Fall > 0f ? 4f * a * (1f - a) : a * a) - x.Fall * a * a);
            if (x.Rider > 0) at += (_players[x.Rider - 1].Position - x.Body) with { Y = 0f } * 0.8f;
            float s = Mathf.Lerp(x.From, x.To, MathF.Sqrt(a));
            float[] b = _puffBuf;
            b[o] = s; b[o + 1] = 0f; b[o + 2] = 0f; b[o + 3] = at.X;
            b[o + 4] = 0f; b[o + 5] = s; b[o + 6] = 0f; b[o + 7] = at.Y;
            b[o + 8] = 0f; b[o + 9] = 0f; b[o + 10] = s; b[o + 11] = at.Z;
            b[o + 12] = x.Tint.R; b[o + 13] = x.Tint.G; b[o + 14] = x.Tint.B; b[o + 15] = x.Alpha * (A11y.FlashReduction ? 0.8f : 1f);
            b[o + 16] = a; b[o + 17] = x.Seed; b[o + 18] = (float)x.Kind; b[o + 19] = 0f;
            o += 20;
        }
        if (o > 0) RenderingServer.MultimeshSetBuffer(_puffMM.GetRid(), _puffBuf);
        _puffMM.VisibleInstanceCount = _puffs.Count;
    }
}
