using System;
using System.Runtime.CompilerServices;
using Evolve.Core.Content;

namespace Evolve.Core.Simulation;

/// <summary>
/// What the camera should show. <see cref="Size"/> is the orthographic size (the visible vertical extent, style guide §1);
/// <see cref="Width"/> × <see cref="Depth"/> is the ground area it covers at the reference aspect.
/// Sim X maps to screen right, sim Y to screen up (world −Z in Godot).
/// </summary>
public readonly record struct CameraFrame(float CenterX, float CenterY, float Size, float Width, float Depth, bool AtMaxZoom);

[InlineArray(SimConstants.MaxPlayers)]
public struct PlayerFloats
{
    private float _element;
}

/// <summary>Positions of the active player slots, without allocating.</summary>
public struct CameraPlayers
{
    public PlayerFloats X;
    public PlayerFloats Y;
    public int Mask;

    public void Set(int slot, float x, float y)
    {
        X[slot] = x;
        Y[slot] = y;
        Mask |= 1 << slot;
    }

    public readonly bool Has(int slot) => (Mask & (1 << slot)) != 0;
}

/// <summary>
/// Camera framing and the hard wall (style guide §1, Q-059, Q-066), in the sim because the wall changes where players
/// can go. The camera zooms to fit every player plus a margin, between <c>minSize</c> and <c>maxSize</c>. At max zoom a
/// player can't move so that the group spans more than the max frame minus the inset, so nobody ever leaves the frame.
/// The wall moves with the group: walking together is never blocked.
/// </summary>
public sealed class CameraRules
{
    public CameraRules(CameraRulesDef def)
    {
        Def = def;
        float pitch = def.PitchDegrees * MathF.PI / 180f;
        SinPitch = MathF.Sin(pitch);
        CosPitch = MathF.Cos(pitch);
        WallWidth = GroundWidth(def.MaxSize) * (1f - 2f * def.WallInset);
        WallDepth = GroundDepth(def.MaxSize) * (1f - 2f * def.WallInset);
    }

    public CameraRulesDef Def { get; }
    public float SinPitch { get; }
    public float CosPitch { get; }

    /// <summary>The widest the group may spread at max zoom (sim X).</summary>
    public float WallWidth { get; }

    /// <summary>The deepest the group may spread at max zoom (sim Y).</summary>
    public float WallDepth { get; }

    /// <summary>Ground width covered by an orthographic size at the reference aspect.</summary>
    public float GroundWidth(float size) => size * Def.ReferenceAspect;

    /// <summary>Ground depth covered by an orthographic size: the ground is foreshortened by the pitch.</summary>
    public float GroundDepth(float size) => size / SinPitch;

    /// <summary>On-screen height in pixels of the standard character (style guide §1: 1.7 u tall, 1.0 u wide).</summary>
    public float PlayerHeightPixels(float size, float screenHeight) =>
        (Def.PlayerHeight * CosPitch + Def.PlayerWidth * SinPitch) * screenHeight / size;

    public CameraFrame Frame(in CameraPlayers players)
    {
        if (players.Mask == 0) return Make(0f, 0f, Def.MinSize, false);
        (float minX, float maxX, float minY, float maxY) = Bounds(players, -1);
        float need = MathF.Max((maxX - minX + 2f * Def.Margin) / Def.ReferenceAspect,
                               (maxY - minY + 2f * Def.Margin) * SinPitch);
        bool atMax = need >= Def.MaxSize;
        float size = Math.Clamp(need, Def.MinSize, Def.MaxSize);
        return Make((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, size, atMax);
    }

    /// <summary>
    /// Clamp a player's next position so the group never spans more than the wall. If the others already span more
    /// (a teleport), the player may still move, just not further out than they are.
    /// </summary>
    public (float X, float Y) ClampToWall(in CameraPlayers players, int slot, float x, float y)
    {
        (float minX, float maxX, float minY, float maxY) = Bounds(players, slot);
        if (minX > maxX) return (x, y); // nobody else
        float curX = players.X[slot], curY = players.Y[slot];
        x = Math.Clamp(x, MathF.Min(maxX - WallWidth, curX), MathF.Max(minX + WallWidth, curX));
        y = Math.Clamp(y, MathF.Min(maxY - WallDepth, curY), MathF.Max(minY + WallDepth, curY));
        return (x, y);
    }

    private CameraFrame Make(float cx, float cy, float size, bool atMax) =>
        new(cx, cy, size, GroundWidth(size), GroundDepth(size), atMax);

    private static (float MinX, float MaxX, float MinY, float MaxY) Bounds(in CameraPlayers players, int skip)
    {
        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
        for (int p = 0; p < SimConstants.MaxPlayers; p++)
        {
            if (p == skip || !players.Has(p)) continue;
            minX = MathF.Min(minX, players.X[p]);
            maxX = MathF.Max(maxX, players.X[p]);
            minY = MathF.Min(minY, players.Y[p]);
            maxY = MathF.Max(maxY, players.Y[p]);
        }
        return (minX, maxX, minY, maxY);
    }
}
