using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Evolve.Core.Content;

public enum Severity { Error, Warning }

/// <summary>One problem in one content file: <c>file › field › message</c> (ADR-0003 §6).</summary>
public sealed record ValidationIssue(Severity Severity, string File, string Field, string Message)
{
    public override string ToString() => $"{(Severity == Severity.Error ? "ERROR" : "warn ")} {File} › {Field} › {Message}";
}

/// <summary>Every problem found while loading content, collected in one pass.</summary>
public sealed class ValidationReport
{
    private readonly List<ValidationIssue> _issues = [];

    public IReadOnlyList<ValidationIssue> Issues => _issues;
    public IEnumerable<ValidationIssue> Errors => _issues.Where(i => i.Severity == Severity.Error);
    public IEnumerable<ValidationIssue> Warnings => _issues.Where(i => i.Severity == Severity.Warning);
    public bool HasErrors => _issues.Any(i => i.Severity == Severity.Error);
    public int ErrorCount => _issues.Count(i => i.Severity == Severity.Error);

    internal void Error(string file, string field, string message) => _issues.Add(new(Severity.Error, file, field, message));
    internal void Warn(string file, string field, string message) => _issues.Add(new(Severity.Warning, file, field, message));

    public override string ToString()
    {
        var sb = new StringBuilder();
        foreach (ValidationIssue issue in _issues) sb.AppendLine(issue.ToString());
        sb.Append($"{Errors.Count()} error(s), {Warnings.Count()} warning(s)");
        return sb.ToString();
    }
}
