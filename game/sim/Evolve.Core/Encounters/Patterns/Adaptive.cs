using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Evolve.Core.Encounters.Patterns;

/// <summary>How an <see cref="Adaptive"/> number is picked (ADR-0004 §2 "Adaptive values").</summary>
public enum AdaptiveKind : byte { Plain, ByUp, ByRun, ByPhase }

/// <summary>
/// A number in a boss pattern, piece or encounter verb (ADR-0004 §2): a plain value, or one value per players up now
/// (<c>{"byUp": [1P..4P]}</c>, read when the step starts), per the run's locked player count (<c>byRun</c>) or per boss phase
/// (<c>byPhase</c>, one per phase). The validator checks the lengths (<see cref="PatternCompiler"/>).
/// <c>"from": {"difficulty/…": value}</c> beside it replaces it from that step of the ladder on (Q-239); the last one reached wins,
/// and <c>value</c> holds the plain number then: <c>{"value": 1, "from": {"difficulty/normal": 2}}</c>.
/// </summary>
[JsonConverter(typeof(AdaptiveConverter))]
public sealed record Adaptive
{
    public AdaptiveKind Kind { get; init; }
    public float Value { get; init; }
    public float[] Values { get; init; } = [];
    /// <summary>Other values from steps of the ladder on, easiest first.</summary>
    public (string Step, Adaptive Value)[] From { get; init; } = [];

    /// <summary>The value on this step of the ladder: the last <see cref="From"/> that is reached, else itself.</summary>
    public Adaptive On(Func<string, bool> reached)
    {
        for (int i = From.Length - 1; i >= 0; i--) if (reached(From[i].Step)) return From[i].Value;
        return this;
    }

    public static Adaptive Of(float value) => new() { Value = value };

    public static implicit operator Adaptive(float value) => Of(value);

    /// <summary>The value for the players up now (A), the run's player count (N) and the boss phase (0-based).</summary>
    public float Resolve(int playersUp, int runPlayers, int phase) => Kind switch
    {
        AdaptiveKind.ByUp => Values[Math.Clamp(playersUp, 1, Values.Length) - 1],
        AdaptiveKind.ByRun => Values[Math.Clamp(runPlayers, 1, Values.Length) - 1],
        AdaptiveKind.ByPhase => Values[Math.Clamp(phase, 0, Values.Length - 1)],
        _ => Value,
    };

    /// <summary>Every value it can take (validation: ranges, the telegraph floor).</summary>
    public float[] All => [.. Kind == AdaptiveKind.Plain ? [Value] : Values, .. From.SelectMany(f => f.Value.All)];

    public string Field => Kind switch { AdaptiveKind.ByUp => "byUp", AdaptiveKind.ByRun => "byRun", AdaptiveKind.ByPhase => "byPhase", _ => "" };
}

internal sealed class AdaptiveConverter : JsonConverter<Adaptive>
{
    public override Adaptive Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number) return Adaptive.Of(reader.GetSingle());
        if (reader.TokenType != JsonTokenType.StartObject) throw new JsonException("a number, or { \"byUp\" | \"byRun\" | \"byPhase\": [ ... ] }");
        Adaptive? result = null;
        var from = new List<(string, Adaptive)>();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        {
            string key = reader.GetString() ?? "";
            reader.Read();
            if (key == "from")
            {
                if (reader.TokenType != JsonTokenType.StartObject) throw new JsonException("'from' is { \"difficulty/…\": value }");
                while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
                {
                    string step = reader.GetString() ?? "";
                    reader.Read();
                    from.Add((step, Read(ref reader, typeToConvert, options)));
                }
                continue;
            }
            if (key == "value")
            {
                if (result != null) throw new JsonException("an adaptive value has exactly one of value, byUp, byRun, byPhase");
                result = Adaptive.Of(reader.GetSingle());
                continue;
            }
            AdaptiveKind kind = key switch
            {
                "byUp" => AdaptiveKind.ByUp,
                "byRun" => AdaptiveKind.ByRun,
                "byPhase" => AdaptiveKind.ByPhase,
                _ => throw new JsonException($"unknown adaptive field '{key}' (byUp, byRun, byPhase, value or from)"),
            };
            if (result != null) throw new JsonException("an adaptive value has exactly one of byUp, byRun, byPhase");
            float[] values = JsonSerializer.Deserialize<float[]>(ref reader, options) ?? [];
            if (values.Length == 0) throw new JsonException($"'{key}' needs values");
            result = new Adaptive { Kind = kind, Values = values };
        }
        if (result == null) throw new JsonException("an adaptive value needs value, byUp, byRun or byPhase");
        return from.Count > 0 ? result with { From = [.. from] } : result;
    }

    public override void Write(Utf8JsonWriter writer, Adaptive value, JsonSerializerOptions options)
    {
        if (value.Kind == AdaptiveKind.Plain && value.From.Length == 0) { writer.WriteNumberValue(value.Value); return; }
        writer.WriteStartObject();
        if (value.Kind == AdaptiveKind.Plain) writer.WriteNumber("value", value.Value);
        else
        {
            writer.WritePropertyName(value.Field);
            JsonSerializer.Serialize(writer, value.Values, options);
        }
        if (value.From.Length > 0)
        {
            writer.WriteStartObject("from");
            foreach ((string step, Adaptive v) in value.From) { writer.WritePropertyName(step); Write(writer, v, options); }
            writer.WriteEndObject();
        }
        writer.WriteEndObject();
    }
}
