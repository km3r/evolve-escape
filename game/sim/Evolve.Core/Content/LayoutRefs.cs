using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Evolve.Core.Content;

/// <summary>
/// A list of points [x, y] in wave or pattern params (ADR-0004 §5, N1 Issue 6): inline (<c>[[12, 7], [12, -7]]</c>, as
/// every wave file wrote them before) or a reference to the wave's arena's layout (<c>{ "layout": "terminals" }</c>).
/// Resolve it against the arena the wave plays in.
/// </summary>
[JsonConverter(typeof(PointsRefConverter))]
public sealed record PointsRef
{
    public static readonly PointsRef Empty = new() { Inline = [] };

    /// <summary>The inline points, or null for a layout reference.</summary>
    public float[][]? Inline { get; init; }
    /// <summary>The layout set's name, or null for inline points.</summary>
    public string? Layout { get; init; }

    /// <summary>No points and no layout named.</summary>
    [JsonIgnore]
    public bool IsEmpty => Layout == null && Inline is not { Length: > 0 };

    public static implicit operator PointsRef(float[][] points) => new() { Inline = points };

    /// <summary>The points: inline ones as they are, a layout set's from <paramref name="layouts"/> (none if it isn't there).</summary>
    public float[][] Resolve(IReadOnlyDictionary<string, ArenaLayoutDef>? layouts) =>
        Inline ?? (Layout != null && layouts != null && layouts.TryGetValue(Layout, out ArenaLayoutDef? l) ? l.Points : []);
}

/// <summary>One point [x, y]: inline, or <c>{ "layout": name }</c> (that set's first point).</summary>
[JsonConverter(typeof(PointRefConverter))]
public sealed record PointRef
{
    public float[]? Inline { get; init; }
    public string? Layout { get; init; }

    public static implicit operator PointRef(float[] point) => new() { Inline = point };

    /// <summary>The point, or (0, 0) when a layout set is missing or empty (validation reports that).</summary>
    public float[] Resolve(IReadOnlyDictionary<string, ArenaLayoutDef>? layouts)
    {
        if (Inline != null) return Inline;
        float[][] pts = new PointsRef { Layout = Layout }.Resolve(layouts);
        return pts.Length > 0 ? pts[0] : [0f, 0f];
    }
}

/// <summary>A list of rectangles [minX, minY, maxX, maxY]: inline, or <c>{ "layout": name }</c> (that set's segments, then zones; rects only).</summary>
[JsonConverter(typeof(AreasRefConverter))]
public sealed record AreasRef
{
    public float[][]? Inline { get; init; }
    public string? Layout { get; init; }

    public float[][] Resolve(IReadOnlyDictionary<string, ArenaLayoutDef>? layouts)
    {
        if (Inline != null) return Inline;
        if (Layout == null || layouts == null || !layouts.TryGetValue(Layout, out ArenaLayoutDef? l)) return [];
        var rects = new List<float[]>();
        foreach (ArenaAreaDef a in l.Segments) if (a.Rect != null) rects.Add(a.Rect);
        foreach (ArenaAreaDef a in l.Zones) if (a.Rect != null) rects.Add(a.Rect);
        return [.. rects];
    }
}

/// <summary>A layout reference found in a params object, for validation against the wave's arena.</summary>
public readonly record struct LayoutRefUse(string Field, string Layout, string Needs);

/// <summary>Finds every <see cref="PointsRef"/>, <see cref="PointRef"/> and <see cref="AreasRef"/> layout reference in a params record (nested records and arrays too).</summary>
public static class LayoutRefs
{
    public static List<LayoutRefUse> Collect(object? parameters, string prefix)
    {
        var found = new List<LayoutRefUse>();
        Walk(parameters, prefix, found, 0);
        return found;
    }

    private static void Walk(object? o, string path, List<LayoutRefUse> found, int depth)
    {
        if (o == null || depth > 6) return;
        switch (o)
        {
            case PointsRef p: if (p.Layout != null) found.Add(new(path, p.Layout, "points")); return;
            case PointRef p: if (p.Layout != null) found.Add(new(path, p.Layout, "points")); return;
            case AreasRef a: if (a.Layout != null) found.Add(new(path, a.Layout, "areas")); return;
            case string or JsonElement: return;
            case Array arr:
                if (arr.GetType().GetElementType() is Type et && (et.IsPrimitive || et == typeof(string))) return;
                for (int i = 0; i < arr.Length; i++) Walk(arr.GetValue(i), $"{path}[{i}]", found, depth + 1);
                return;
        }
        Type t = o.GetType();
        if (t.IsPrimitive || t.IsEnum || t.Namespace?.StartsWith("System", StringComparison.Ordinal) == true) return;
        foreach (PropertyInfo prop in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (prop.GetIndexParameters().Length > 0 || prop.Name == "EqualityContract") continue;
            Walk(prop.GetValue(o), $"{path}.{JsonNamingPolicy.CamelCase.ConvertName(prop.Name)}", found, depth + 1);
        }
    }

    /// <summary>True if <paramref name="layout"/> exists in the arena and holds what the reference needs.</summary>
    public static bool Satisfies(ArenaDef arena, LayoutRefUse use) =>
        arena.Layouts.TryGetValue(use.Layout, out ArenaLayoutDef? l) &&
        (use.Needs == "points" ? l.Points.Length > 0 : Array.Exists(l.Segments, a => a.Rect != null) || Array.Exists(l.Zones, a => a.Rect != null));

    internal static string ReadLayoutObject(ref Utf8JsonReader reader)
    {
        string? layout = null;
        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        {
            if (reader.TokenType != JsonTokenType.PropertyName) throw new JsonException("expected a property");
            string name = reader.GetString()!;
            reader.Read();
            if (name != "layout" || reader.TokenType != JsonTokenType.String) throw new JsonException($"a layout reference is {{ \"layout\": \"<name>\" }} (unexpected '{name}')");
            layout = reader.GetString();
        }
        return layout ?? throw new JsonException("a layout reference needs \"layout\"");
    }
}

internal sealed class PointsRefConverter : JsonConverter<PointsRef>
{
    public override PointsRef Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.StartObject
            ? new PointsRef { Layout = LayoutRefs.ReadLayoutObject(ref reader) }
            : new PointsRef { Inline = JsonSerializer.Deserialize<float[][]>(ref reader, options) ?? [] };

    public override void Write(Utf8JsonWriter writer, PointsRef value, JsonSerializerOptions options)
    {
        if (value.Layout != null) { writer.WriteStartObject(); writer.WriteString("layout", value.Layout); writer.WriteEndObject(); }
        else JsonSerializer.Serialize(writer, value.Inline ?? [], options);
    }
}

internal sealed class PointRefConverter : JsonConverter<PointRef>
{
    public override PointRef Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.StartObject
            ? new PointRef { Layout = LayoutRefs.ReadLayoutObject(ref reader) }
            : new PointRef { Inline = JsonSerializer.Deserialize<float[]>(ref reader, options) ?? [] };

    public override void Write(Utf8JsonWriter writer, PointRef value, JsonSerializerOptions options)
    {
        if (value.Layout != null) { writer.WriteStartObject(); writer.WriteString("layout", value.Layout); writer.WriteEndObject(); }
        else JsonSerializer.Serialize(writer, value.Inline ?? [], options);
    }
}

internal sealed class AreasRefConverter : JsonConverter<AreasRef>
{
    public override AreasRef Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.StartObject
            ? new AreasRef { Layout = LayoutRefs.ReadLayoutObject(ref reader) }
            : new AreasRef { Inline = JsonSerializer.Deserialize<float[][]>(ref reader, options) ?? [] };

    public override void Write(Utf8JsonWriter writer, AreasRef value, JsonSerializerOptions options)
    {
        if (value.Layout != null) { writer.WriteStartObject(); writer.WriteString("layout", value.Layout); writer.WriteEndObject(); }
        else JsonSerializer.Serialize(writer, value.Inline ?? [], options);
    }
}
