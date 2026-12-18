using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Evolve.Core.Encounters.Patterns;

/// <summary>How an <see cref="Adaptive"/> number is picked (ADR-0004 §2 "Adaptive values").</summary>
public enum AdaptiveKind : byte { Plain, ByUp, ByRun, ByPhase }

/// <summary>
/// A number in a boss pattern, piece or encounter verb (ADR-0004 §2): a plain value, or one value per players up now
/// (<c>{"byUp": [1P..4P]}</c>, read when the step starts), per the run's locked player count (<c>byRun</c>) or per boss phase
/// (<c>byPhase</c>, one per phase). The validator checks the lengths (<see cref="PatternCompiler"/>).
/// </summary>
[JsonConverter(typeof(AdaptiveConverter))]
public sealed record Adaptive
{
    public AdaptiveKind Kind { get; init; }
    public float Value { get; init; }
    public float[] Values { get; init; } = [];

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
    public float[] All => Kind == AdaptiveKind.Plain ? [Value] : Values;

    public string Field => Kind switch { AdaptiveKind.ByUp => "byUp", AdaptiveKind.ByRun => "byRun", AdaptiveKind.ByPhase => "byPhase", _ => "" };
}

internal sealed class AdaptiveConverter : JsonConverter<Adaptive>
{
    public override Adaptive Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number) return Adaptive.Of(reader.GetSingle());
        if (reader.TokenType != JsonTokenType.StartObject) throw new JsonException("a number, or { \"byUp\" | \"byRun\" | \"byPhase\": [ ... ] }");
        Adaptive? result = null;
        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        {
            string key = reader.GetString() ?? "";
            reader.Read();
            AdaptiveKind kind = key switch
            {
                "byUp" => AdaptiveKind.ByUp,
                "byRun" => AdaptiveKind.ByRun,
                "byPhase" => AdaptiveKind.ByPhase,
                _ => throw new JsonException($"unknown adaptive field '{key}' (byUp, byRun or byPhase)"),
            };
            if (result != null) throw new JsonException("an adaptive value has exactly one of byUp, byRun, byPhase");
            float[] values = JsonSerializer.Deserialize<float[]>(ref reader, options) ?? [];
            if (values.Length == 0) throw new JsonException($"'{key}' needs values");
            result = new Adaptive { Kind = kind, Values = values };
        }
        return result ?? throw new JsonException("an adaptive value needs byUp, byRun or byPhase");
    }

    public override void Write(Utf8JsonWriter writer, Adaptive value, JsonSerializerOptions options)
    {
        if (value.Kind == AdaptiveKind.Plain) { writer.WriteNumberValue(value.Value); return; }
        writer.WriteStartObject();
        writer.WritePropertyName(value.Field);
        JsonSerializer.Serialize(writer, value.Values, options);
        writer.WriteEndObject();
    }
}
