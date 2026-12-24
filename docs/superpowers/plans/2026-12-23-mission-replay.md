# Any Mission Can Be Replayed From the Log: Implementation Plan

Status: Built, 2026-12-23

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A trip's line in the event log plays the trip again, for every trip of the campaign.

**Architecture:** Two new engine-free types in `ShellModel`: `MissionReplay` (the clock, and the mission as it stood at a moment) and `TripLog` (the rows and links). `MissionMonitorModel` holds the open replay. The shell adds a link to `EventLogPanel`, a `MissionReplayView` that hosts its own `MissionFeedView`, and one `ShellActions` command between them.

**Tech Stack:** C# / .NET 8, Godot 4.7.1 (C#), NUnit 4.5.1, a throwaway GDScript smoke.

**Spec:** `docs/superpowers/specs/2026-12-23-mission-replay-design.md`

## Why

The owner calls it essential: a trip is where the player's programs are judged, and today it can be seen only while it flies.

## Global Constraints

- The kernel, the save format and content do not change.
- No float or double in `MissionReplay`: milli-ticks, permille.
- Colours from `ShellPalette`, looks from `ShellTheme`, words from `EventNews` and `Labels`.
- Tests: `--filter "TestCategory!=Slow"` at most.
- Commit on `master`.

## Review Focus

1. **A replay scrubbed backwards or restarted from its end** draws the moment asked for, not the end. Task 1.
2. **A launch or landing while a replay is open** leaves the replay on screen and is still news after it closes. Task 2.
3. **Thousands of events after a trip**: its line is still under `missions`. Task 1.
4. **A click on a link while the log refills**: the text is not set again when it did not change. Task 3 smoke.
5. **A replay open when the world is replaced** is gone. Covered by the model being cleared (`ClearParkedSession`).

### Task 1: The replay's clock and the trip log

**Files:** Create `src/Dimenship.ShellModel/Missions/MissionReplay.cs`, `src/Dimenship.ShellModel/Missions/TripLog.cs`; modify `EventNews.cs` (share the site's words); test `tests/Dimenship.ShellModel.Tests/MissionReplayTests.cs`, `TripLogTests.cs`.

**Produces:**
- `MissionReplay(MissionState mission, StratumDefinition site)`: `Mission` (as it stood, a new record only when the phase changes), `Tick`, `SubTickPermille`, `Permille`, `Playing`, `AtEnd`, `Speed`, `MsPerTick`, `Step(long ms)`, `TogglePlay()`, `NextSpeed()`, `Seek(int permille)`.
- `TripLink { None, Watch, Replay }`; `TripRow(MissionId Id, long LaunchedAt, string Sentence, TripLink Link)`; `TripLog.Of(snapshot, catalog)`, `TripLog.LinkOf(MissionState, catalog)`, `TripLog.LinkOf(SimEvent, snapshot, catalog)` returning `(MissionId, TripLink)?`.

- [x] Tests: the replay at every tick of a Rift trip and of a corridor trip reads the same `TripClock.Of` moment the live snapshot gave; stepping 1,000 ms at ×5 moves five ticks; it stops at its end as Delivered; PLAY at the end restarts; seeking back leaves the end; rows survive the journal's window; links by standing.
- [x] Run, see them fail to compile, implement, run to green, commit.

### Task 2: The monitor holds a replay

**Files:** Modify `src/Dimenship.ShellModel/Missions/MissionMonitorModel.cs`; test `MissionMonitorModelTests.cs`.

**Produces:** `MissionReplay? Replay`, `void OpenReplay(MissionReplay replay)`, `void CloseReplay()`. `FeaturedUnderWay` is false while one is open. `Choose` and `Select` close it when they feature a feed.

- [x] Tests: a launch during a replay is a News card and takes nothing; a landing during one is News after it; events during one are unseen; choosing a feed closes it; closing goes back to what was featured.
- [x] Implement, run to green, commit.

### Task 3: The log's links and the replay on screen

**Files:** Modify `EventLogPanel.cs`, `MissionMonitorPanel.cs`, `ShellActions.cs`, `ShellRoot.cs`; create `dimenship/scripts/ui/missions/MissionReplayView.cs` (and its `.uid`).

**Produces:** `ShellActions.MissionRequested: Action<MissionId>`; `MissionMonitorPanel.Open(MissionId)`; `MissionReplayView(ContentCatalog)` with `Show(string padWord, MissionReplay)` and `event Action Closed`.

- [x] Build `dimenship/Dimenship.csproj`; smoke on the real shell: the filter lists the trip, the link opens the replay, it plays while the vessel is paused, scrubs, ends with the report, and CLOSE returns to the log.
- [x] Update `missions/CLAUDE.md`, `ShellModel/CLAUDE.md` and `docs/design/mission-monitor.md` §9, set both statuses to Built, commit.
