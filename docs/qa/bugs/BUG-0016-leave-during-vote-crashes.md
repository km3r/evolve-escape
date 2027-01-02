# BUG-0016: The game crashes when a player leaves after someone voted for the Exchange

Severity: S1 (crash, the run is lost)
Status: Fixed 2027-01-01; `VoteLeaveTests`
Found: 2027-01-01 (0.2 QA pass, code read) · Build/version: 0.1.1, main @ 6e5f24b0 · Frequency: always

## Setup
Players: 2 (or more, until one is left) · Run: Biome 1, the break before choice 2, where the Exchange needs two players

## Repro steps
1. P1 votes for the Exchange branch.
2. P2 leaves the run (pause menu, or unplugged and "Continue without P2").
3. P1 readies.

## Expected
The Exchange disappears, P1's vote is open again, and with no new vote the default branch plays.

## Actual
`ArgumentOutOfRangeException` in `World.ResolveVote`: the only vote was for a branch that no longer counts.

## Fix
- `World.LeaveRun` clears votes for branches that stop being valid.
- Same path in the client (`BreakScreen.Vote.cs`; self-test "a player leaves during the vote"): the bracket stayed on the vanished card, so A read past the list; and the board waited out its timer for the player who left.
