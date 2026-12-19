using System;

namespace Evolve.Ui.Kit;

/// <summary>A rectangle in design pixels (1280×800 space; ADR-0006 §1: layout maths stays out of Godot so it can be unit-tested).</summary>
public readonly record struct RectF(float X, float Y, float W, float H)
{
    public float Right => X + W;
    public float Bottom => Y + H;
    public float CenterX => X + W * 0.5f;
    public float CenterY => Y + H * 0.5f;
    public bool IsEmpty => W <= 0f || H <= 0f;

    public bool Contains(float x, float y) => x >= X && x < Right && y >= Y && y < Bottom;

    /// <summary>Whether <paramref name="o"/> lies wholly inside this rectangle (with <paramref name="slop"/> pixels of tolerance).</summary>
    public bool Encloses(RectF o, float slop = 0f) => o.X >= X - slop && o.Y >= Y - slop && o.Right <= Right + slop && o.Bottom <= Bottom + slop;

    public bool Intersects(RectF o) => o.X < Right && X < o.Right && o.Y < Bottom && Y < o.Bottom;

    public RectF Inset(float dx, float dy) => new(X + dx, Y + dy, MathF.Max(0f, W - 2 * dx), MathF.Max(0f, H - 2 * dy));

    public RectF Inset(float d) => Inset(d, d);

    public override string ToString() => $"({X:0},{Y:0} {W:0}×{H:0})";
}

/// <summary>A size in design pixels.</summary>
public readonly record struct SizeF(float W, float H);

/// <summary>
/// Text widths for pure layout code (ADR-0006 §1: "text width comes through <c>ITextMeasure</c>"): a fixed-advance fake
/// in tests, the Godot font in the client. The in-engine fit probe stays the authority on real widths.
/// </summary>
public interface ITextMeasure
{
    float Width(string text, int px);
}

/// <summary>A fixed-advance measure for tests: every character is <c>px × Advance</c> wide.</summary>
public sealed class FixedMeasure(float advance = 0.5f) : ITextMeasure
{
    public float Width(string text, int px) => text.Length * px * advance;
}
