# The Craft Is Never Wholly There: Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

Status: Built. Rehearsed and recorded 2026-12-31 with the three-drone lesson on top, so the kept build is `build/kept/2026-12-31-three-drones/`. The Medium and Slow tests and `replay-diff.sh` are owed.

**Goal:** Every site but the corridor draws the craft as one dimmed, steady hull with a faint echo drifting beside it, and the world rules say why.

**Architecture:** What a copy of the craft does over time (its strength, drift and flicker) becomes a small pure type in `Dimenship.Shell`, with its tests.
`GhostCraft` draws whichever copies it is given: the corridor's two, as now, or the one echo. The hull and the drive stay the scene's own actors, dimmed.

**Tech Stack:** C# / .NET 8, NUnit 4.5.1, Godot 4.7.1.

**Spec:** `docs/superpowers/specs/2026-12-31-craft-half-there-design.md`

## Why

The corridor's craft is half out of its dimension and every other site's stands there whole. The owner wants the first to be the rule: it is why the craft is never
lost and why drones do not shoot at it.

## Global Constraints

- Hull and drive **62%**, standing still. Echo **24%**, drifting up to **5 scene units**, its drive turning the other way.
- The ring, its arc and ripple, the six corner lights, the bots, rocks, drones and marks are drawn as they are now.
- The corridor's pictures do not change by a pixel. The launch screen is not touched.
- Nothing in `src/Dimenship.Core`, in `dimenship/content` or in `dimenship/demo/checkpoints` changes.
- Quick tests only: `dotnet test DimenshipGame.sln --filter "TestCategory!=Slow&TestCategory!=Medium"`. `Medium`, `Slow` and `replay-diff.sh` are parked.
- One Godot at a time. Build before running: `dotnet build dimenship/Dimenship.csproj`.
- Every commit ends with `Co-Authored-By: Claude Opus 5.6 <noreply@anthropic.com>`.

## Review Focus

1. The corner lights take their strength from the hull today: dimming the hull must not dim them. (Task 2)
2. A feed goes from a field's trip to the corridor's and back: no echo is left hanging in the corridor. (Task 2)
3. The game is paused, or reduce motion is on: a paused feed goes on drifting as its drive goes on turning, and reduce motion holds both still. (Task 2)
4. A card or a feed opened in the middle of a shift: hull and echo stand at that moment's strength at once. (Task 2)
5. The artwork is missing or broken: `SCENE UNAVAILABLE`, and no craft over it. (Task 2)

## Files

| File | Responsibility |
|---|---|
| `src/Dimenship.Shell/CraftCopy.cs` (new) | One copy of the craft: how strong it is and where it has drifted at a moment |
| `tests/Dimenship.Shell.Tests/CraftCopyTests.cs` (new) | Its tests |
| `dimenship/scripts/ui/missions/GhostCraft.cs` | Draws the copies it is given |
| `dimenship/scripts/ui/missions/MissionScene.cs` | The dimmed hull, the echo behind it, the lights at full strength |

---

### Task 1: One copy of the craft, as a function of time

**Files:** create `src/Dimenship.Shell/CraftCopy.cs`, `tests/Dimenship.Shell.Tests/CraftCopyTests.cs`; modify `GhostCraft.cs`

**Interfaces — produces:**

```csharp
public readonly record struct CraftCopy(float Strength, float Stray, int Side, float Flicker)
{
    public static CraftCopy CorridorNear { get; } // 0.30, 5, +1, 0.18
    public static CraftCopy CorridorFar { get; }  // 0.17, 5, -1, 0.18
    public static CraftCopy Hull { get; }         // 0.62, 0, +1, 0.04
    public static CraftCopy Echo { get; }         // 0.24, 5, -1, 0.18
    public (float X, float Y) StrayAt(long ms);   // scene units from the station
    public float StrengthAt(long ms);             // 0 to 1
}
```

The arithmetic is `GhostCraft.Copy.Idle`'s, moved, with `Wave(period, phase) = sin(2π · ms / period + phase)`:
X = `Stray · Side · (0.7 + 0.3 · Wave(5300, 0))`, Y = `0.4 · Stray · Wave(3700, Side)`, strength = `Strength · (1 − Flicker + Flicker · Wave(910, Side) · Wave(2300, 1))`.

- [ ] **Step 1:** Write the tests:
  - `TheCorridorsCopies_StandWhereTheyDid`: at 0 ms, near is at (3.5, 1.683) with strength 0.2842, and far at (−3.5, −1.683) with 0.1177, each within 0.001.
  - `TheHull_NeverMoves_AndHardlyFlickers`: over 60,000 ms by 50, `StrayAt` is (0, 0) and `StrengthAt` is from 0.56 to 0.62.
  - `TheEcho_IsAlwaysFainterThanTheHull_AndStaysNearIt`: over the same span its strength is under half the hull's, |X| ≤ 5 and |Y| ≤ 2.
- [ ] **Step 2:** `dotnet test tests/Dimenship.Shell.Tests --filter "FullyQualifiedName~CraftCopyTests"`. Expected: it does not compile, for want of `CraftCopy`.
- [ ] **Step 3:** Write `CraftCopy`, and have `GhostCraft` take the copies it draws, back to front: `GhostCraft(params CraftCopy[] copies)`, `Show(float shown, (int X, int Y) station, SceneFit fit)`,
  `Idle(long ms, double drive)`. The corridor passes `CorridorFar, CorridorNear` and the linear `shown` that `Show` works out today, which moves to `PlaceCovert`.
- [ ] **Step 4:** Run the tests again. Expected: 3 passed. Build the game. Expected: no errors.
- [ ] **Step 5:** Stills of `native_day_behind` before and after (`--trip-stills DIR native_day_behind 100 0 1000 380`), compared by pixel. Expected: no difference.
- [ ] **Step 6:** Commit with the spec's status and this plan: `refactor: a copy of the craft is a function of time, and the corridor draws two`.

### Task 2: The craft is half there

**Files:** modify `dimenship/scripts/ui/missions/MissionScene.cs`

**Interfaces — consumes:** Task 1's `CraftCopy.Hull`, `CraftCopy.Echo` and `GhostCraft`.

- [ ] **Step 1:** Stills of `shallow_rift`, `ship_wreck` and `lost_freighter` as they are, at heights 380 and 185, into `build/stills/before/`.
- [ ] **Step 2:** Add `_echo = Layer(new GhostCraft(CraftCopy.Echo))` just before `_craft.Node`, so it is under the hull and over the scene's art.
- [ ] **Step 3:** `Shift` keeps how far the hull and the drive have come in (today's two clamps) in fields of their own. `Alive` sets each actor's `Strength` to its share times
  `CraftCopy.Hull.StrengthAt(_spinMs)`, and idles the echo. `Shift` shows the echo at the hull's share. `EmitterAlpha` reads the hull's share and not its strength.
- [ ] **Step 4:** Build, and take the stills again. Expected: only the craft differs; the corner lights are as bright as before; the corridor is unchanged; the card's craft can still be found.
- [ ] **Step 5:** Try each line of the Review Focus in the game or by stills, and write down what was seen.
- [ ] **Step 6:** A film at the demo's ×5 (a tick is 200 ms) of a Shallow Rift trip: the arrival, a bot unloading, the leaving. **Show it to the owner, and set the flicker and the drift by what they say.**
- [ ] **Step 7:** Commit: `feat: the craft is never wholly there`.

### Task 3: The rule, written down

**Files:** `docs/design/world-rules.md`, `docs/design/game-design.md`, `docs/design/mission-monitor.md`, `dimenship/scripts/ui/missions/CLAUDE.md`, the spec and this plan

- [ ] **Step 1:** World Rules §4.2: the spec's Decision 1, the rule Settled and its bullets Draft. §10: a row held by `MissionScene`, `GhostCraft` and a scene's `craft`. §11: a note.
- [ ] **Step 2:** GDD §5.12: one sentence pointing there, and a revision note. `mission-monitor.md`: what is drawn, beside the trip camera's entry. The missions notes: the hull, the echo and the lights.
- [ ] **Step 3:** Comments that say a craft *stands* at a site where it is now half there (`SceneArtSerializer`'s `Ghost`, `GhostCraft`, `MissionScene.Shift`).
- [ ] **Step 4:** Commit: `docs: the world rules say the craft is never wholly there`.

### Task 4: Checked, and shown in the demo

- [ ] **Step 1:** The quick tests. Expected: 0 failed.
- [ ] **Step 2:** A fresh reviewer reads the whole branch from `claude/trip-camera`. What matters is fixed.
- [ ] **Step 3:** Export the demo. Expected: 13 checkpoints `ok`, exit 0.
- [ ] **Step 4:** **Ask the owner before the rehearsal**, because it moves the pointer. Then rehearse. Expected: clean. Then record the video, and look through it.
- [ ] **Step 5:** Keep the build and the video under `build/kept/2026-12-31-craft-half-there/`, beside the earlier ones and never over them.
- [ ] **Step 6:** Ask the owner about pushing. The pull request says that `Medium`, `Slow` and `replay-diff.sh` have not been run.
