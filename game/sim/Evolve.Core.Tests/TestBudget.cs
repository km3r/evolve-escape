namespace Evolve.Core.Tests;

/// <summary>
/// The per-tick time budget for bot runs in tests that check behaviour, not speed. The test suite runs many bot runs in
/// parallel (and other worktrees may be running theirs), so a tight budget (50 ms) failed at random on a busy machine.
/// Speed has its own checks (the bench, <c>RunnerTests.BudgetBreach_ExitsOne</c>).
/// </summary>
public static class TestBudget
{
    public const double Ms = 10_000;
}
