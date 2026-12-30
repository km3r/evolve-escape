using System;
using System.Collections.Generic;
using Evolve.Core.Content;
using Evolve.Core.Simulation;
using Evolve.Ui;

namespace Evolve.Client;

/// <summary>
/// Arena feature renderers (ADR-0004 §6, N1 Issue 6): one renderer per look, picked by the feature kind's presentation
/// entry (<c>presentation/features/*.json</c> › <c>renderer</c>), never by kind. A new kind that reuses a renderer is data
/// only; a new renderer is a client plug-in added to <see cref="FeatureRenderers"/>.
/// <list type="bullet">
/// <item><c>renderer/wall-segment</c>: a laser fence between steel posts on every blocking rect (WorldView.FeatureWalls.cs).</item>
/// <item><c>renderer/stripes</c>: an electrified striped floor on a feature's ground zone (WorldView.FeatureStripes.cs).</item>
/// <item><c>renderer/spores</c>, <c>renderer/pit</c>: Biome 2's timed floor hazards (WorldView.FeatureHazards.cs).</item>
/// <item><c>renderer/girder</c>: the Long Lift's passing beam (WorldView.Edges.cs).</item>
/// <item><c>renderer/volume</c>: a tinted area with a hard edge, warned areas outlined (drawn by the HUD, <see cref="Ui.WaveHud"/>).</item>
/// </list>
/// </summary>
public static class FeatureRenderers
{
    public const string WallSegment = "renderer/wall-segment", Stripes = "renderer/stripes", Volume = "renderer/volume";
    /// <summary>A kind with no renderer that hurts through a ground zone keeps the plain zone decal.</summary>
    public const string Zone = "renderer/zone";

    /// <summary>Biome 2 (WorldView.FeatureHazards.cs): a vent whose cloud swells and comes up; a floor that cracks, then a hole.</summary>
    public const string Spores = "renderer/spores", Pit = "renderer/pit";

    /// <summary>A lift engine (WorldView.Engine.cs): drawn from <see cref="World.Guarded"/>, the feature is only its body.</summary>
    public const string Engine = "renderer/engine";

    /// <summary>A beam that slams along a strip (WorldView.Edges.cs); the warning's stripes are the attack telegraph.</summary>
    public const string Girder = "renderer/girder";

    public static readonly string[] All = [WallSegment, Stripes, Volume, Zone, Spores, Pit, Engine, Girder];

    /// <summary>The default look for a kind with no presentation entry, by what it does.</summary>
    public static string Default(FeatureKindDef kind) =>
        kind.NoFloor ? Pit : kind.BlocksBodies ? WallSegment : kind.Hurts?.MaxHpSharePerSecond != null ? Volume : Zone;
}

public sealed partial class WorldView
{
    private string[]? _featureRenderer;
    private FeatureLookDef[]? _featureLook;
    private static readonly FeatureLookDef DefaultLook = new();

    /// <summary>The renderer that draws a feature kind (by index into <see cref="ContentSet.FeatureKinds"/>).</summary>
    public string FeatureRenderer(int kind)
    {
        ResolveFeatureLooks();
        return kind >= 0 && kind < _featureRenderer!.Length ? _featureRenderer[kind] : FeatureRenderers.Zone;
    }

    /// <summary>A feature kind's look parameters (defaults for anything its entry leaves out).</summary>
    public FeatureLookDef FeatureLook(int kind)
    {
        ResolveFeatureLooks();
        return kind >= 0 && kind < _featureLook!.Length ? _featureLook[kind] : DefaultLook;
    }

    private void ResolveFeatureLooks()
    {
        if (_featureRenderer != null) return;
        IReadOnlyList<FeatureKindDef> kinds = _content.FeatureKinds;
        _featureRenderer = new string[kinds.Count];
        _featureLook = new FeatureLookDef[kinds.Count];
        for (int k = 0; k < kinds.Count; k++)
        {
            PresentationEntry? e = Presentation.Entry(kinds[k].Presentation ?? kinds[k].Id);
            string r = e?.Renderer ?? FeatureRenderers.Default(kinds[k]);
            if (Array.IndexOf(FeatureRenderers.All, r) < 0)
            {
                Godot.GD.Print($"WARNING: {kinds[k].Id}: unknown feature renderer '{r}'; using {FeatureRenderers.Default(kinds[k])}");
                r = FeatureRenderers.Default(kinds[k]);
            }
            _featureRenderer[k] = r;
            _featureLook[k] = e?.Feature ?? DefaultLook;
        }
    }

    private readonly Dictionary<int, int> _stripeZones = []; // zone id → feature kind, for the zones a stripes renderer draws

    /// <summary>Which ground zones belong to a feature drawn by <c>renderer/stripes</c> this frame.</summary>
    private void CollectFeatureZones(World w)
    {
        _stripeZones.Clear();
        foreach (ArenaFeature f in w.Features)
            if (f.Zone >= 0 && FeatureRenderer(f.Kind) == FeatureRenderers.Stripes) _stripeZones[f.Zone] = f.Kind;
    }
}
