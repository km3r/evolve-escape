using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Evolve.Core.Content;

namespace Evolve.Core.Simulation;

/// <summary>One live tuning knob: a numeric field of <see cref="DifficultyDef"/> (playtest tools; docs/tech/playtest-tools.md).</summary>
/// <param name="Name">The short name the console takes: the JSON field without "Multiplier" / "Bonus" (<c>enemyHp</c>, <c>budget</c>).</param>
/// <param name="Field">The difficulty file's JSON field (<c>enemyHpMultiplier</c>).</param>
/// <param name="Additive">An integer bonus: the tune value is added (<c>reviveCharges 1</c>); multipliers are multiplied.</param>
public sealed record TuneKnob(string Name, string Field, bool Additive, string Summary);

/// <summary>
/// Live tuning (playtest tools): <c>tune &lt;knob&gt; &lt;value&gt;</c> scales one of the run's difficulty knobs from now on.
/// The knobs are read from <see cref="DifficultyDef"/> itself, so a new difficulty knob is tunable with no code here. A
/// tune is a console line: recorded in the replay, so it plays back the same; it marks the run as a debug run.
/// </summary>
public sealed partial class World
{
    /// <summary>Knob → value (multiplier, or the added amount for additive knobs), on top of the run's difficulty. Hashed.</summary>
    private readonly SortedDictionary<string, float> _tuning = new(StringComparer.Ordinal);

    private static TuneKnob[]? _knobs;

    /// <summary>Every live knob, from <see cref="DifficultyDef"/>'s numeric fields (sorted by name).</summary>
    public static IReadOnlyList<TuneKnob> TuneKnobs => _knobs ??= BuildKnobs();

    private static TuneKnob[] BuildKnobs()
    {
        var list = new List<TuneKnob>();
        foreach (PropertyInfo p in typeof(DifficultyDef).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            bool isFloat = p.PropertyType == typeof(float), isInt = p.PropertyType == typeof(int);
            if (!isFloat && !isInt || !p.CanWrite || p.Name == nameof(DifficultyDef.Order)) continue;
            string field = JsonNamingPolicy.CamelCase.ConvertName(p.Name);
            string name = field.EndsWith("Multiplier", StringComparison.Ordinal) ? field[..^"Multiplier".Length]
                        : field.EndsWith("Bonus", StringComparison.Ordinal) ? field[..^"Bonus".Length] : field;
            list.Add(new TuneKnob(name, field, isInt, isInt ? $"{name} +n (adds to {field})" : $"{name} ×v (scales {field})"));
        }
        return [.. list.OrderBy(k => k.Name, StringComparer.Ordinal)];
    }

    /// <summary>Find a knob by its short name or JSON field (case-insensitive).</summary>
    public static TuneKnob? FindKnob(string name) =>
        TuneKnobs.FirstOrDefault(k => string.Equals(k.Name, name, StringComparison.OrdinalIgnoreCase) || string.Equals(k.Field, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>The live tuning on top of the difficulty (empty = none): knob name → value.</summary>
    public IReadOnlyDictionary<string, float> Tuning => _tuning;

    /// <summary>
    /// Set a knob (multiplier knobs: 1 = untuned; additive knobs: 0 = untuned) and re-derive the run's scaling. Values
    /// apply from now on: HP and damage on the next spawn or hit, budgets as the spawner next reads them.
    /// </summary>
    public bool Tune(string knobName, float value, out string message)
    {
        if (FindKnob(knobName) is not TuneKnob knob)
        {
            message = $"unknown knob '{knobName}' (known: {string.Join(", ", TuneKnobs.Select(k => k.Name))})";
            return false;
        }
        if (float.IsNaN(value) || float.IsInfinity(value) || !knob.Additive && (value < 0f || value > 20f) || knob.Additive && MathF.Abs(value) > 20f)
        {
            message = knob.Additive ? "value must be between -20 and 20" : "value must be between 0 and 20";
            return false;
        }
        if (knob.Additive) value = MathF.Round(value);
        bool neutral = knob.Additive ? value == 0f : value == 1f;
        if (neutral) _tuning.Remove(knob.Name);
        else _tuning[knob.Name] = value;
        _scaling = _scaling.With(Tuned(_baseDifficulty));
        message = neutral ? $"{knob.Name}: back to the difficulty's value" : $"{knob.Name} {(knob.Additive ? value.ToString("+0;-0", CultureInfo.InvariantCulture) : "×" + value.ToString("0.###", CultureInfo.InvariantCulture))} (now {CurrentValue(knob).ToString("0.###", CultureInfo.InvariantCulture)})";
        return true;
    }

    /// <summary>Balance tools only: set multiplier knobs to any value at once, past the ×20 a person may type (whole builds handle more).</summary>
    internal void TuneFreely(params (string Knob, float Value)[] knobs)
    {
        foreach ((string knob, float value) in knobs) _tuning[FindKnob(knob)!.Name] = value;
        _scaling = _scaling.With(Tuned(_baseDifficulty));
    }

    /// <summary>Clear every live knob.</summary>
    public void ResetTuning()
    {
        _tuning.Clear();
        _scaling = _scaling.With(_baseDifficulty);
    }

    /// <summary>The knob's effective value now (difficulty × tune, or difficulty + tune).</summary>
    public float CurrentValue(TuneKnob knob)
    {
        object? v = typeof(DifficultyDef).GetProperty(PropertyName(knob))!.GetValue(_scaling.Difficulty);
        return v is int i ? i : (float)v!;
    }

    private static string PropertyName(TuneKnob k) => char.ToUpperInvariant(k.Field[0]) + k.Field[1..];

    private DifficultyDef Tuned(DifficultyDef d)
    {
        if (_tuning.Count == 0) return d;
        DifficultyDef copy = d with { }; // records copy; init-only setters are writable through reflection
        foreach (var (name, value) in _tuning)
        {
            TuneKnob k = FindKnob(name)!;
            PropertyInfo p = typeof(DifficultyDef).GetProperty(PropertyName(k))!;
            if (k.Additive) p.SetValue(copy, (int)p.GetValue(copy)! + (int)value);
            else p.SetValue(copy, (float)p.GetValue(copy)! * value);
        }
        return copy;
    }

    private void MixTuningHash(ref ulong h)
    {
        if (_tuning.Count == 0) return; // untuned runs hash as before (golden)
        foreach (var (name, value) in _tuning) { StateHash.Mix(ref h, name); StateHash.Mix(ref h, value); }
    }
}
