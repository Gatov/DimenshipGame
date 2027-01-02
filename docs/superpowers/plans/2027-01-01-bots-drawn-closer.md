# Bots Drawn Closer: Implementation Plan

Status: Built. Carried out inline by one session, at the owner's word ("Approve, build it").
Spec: `docs/superpowers/specs/2027-01-01-bots-drawn-closer-design.md`

**Goal:** the fighter and the miner get a second, closer drawing from 32 pixels up, each gun its own, and a fighter's engine a flame as long as its push.

**Architecture:** the stage model says what is true (push and weapon, read off the run and the saved builds), the Godot layer draws it. Each closer drawing is
two files on today's 24-unit square: `*_body`, the solid silhouette painted dark, and `*_lines`, the line work painted as today.

## Global constraints

No kernel, content, save or checkpoint change. No change to today's glyph files or to `projection.gdshader`. Glyphs are filled in white only and are well formed.
Quick tests only; one Godot at a time.

## Review focus

- A bot that is down, aboard or loading burns nothing, and a bot falling mid-tick does not go on burning.
- A paused or scrubbed replay shows the same flame at the same moment.
- A weapon added to the content with no drawing costs its look and not the scene.
- A crew sent from bay 2 alone, or two bots with different guns: each has its own weapon.
- A zoom that passes 32 pixels does not flicker between the two drawings.

## Tasks

1. **`FightStage` says push and weapon.** Files: `src/Dimenship.ShellModel/Missions/FightStage.cs`, `SiteTimelines.cs`; tests `FightStageTests.cs`.
   `FlierPose` gains `int PushPermille`; `FightStage.WeaponOf(int bot)` is a `FittingId?`; `SiteTimelines.For(mission, catalog)` hands over the builds' tools.
   Tests: `AFlame_IsTheShareOfItsFullThrust_AndNoneUnderATenth`, `NobodyBurns_WhoIsDownOrAboardOrAtWork`, `TheSameMoment_BurnsTheSame_AfterAScrub`,
   `EachBot_HasTheWeaponOfItsOwnBuild`.
2. **The drawings.** `hauler_body`, `hauler_lines`, `miner_body`, `miner_lines`, and one per weapon by its fitting's id; `MissionGlyphs.Side`. Tests: the glyph rule
   already holds every shipped file; `EveryWeaponThatShips_HasADrawing`.
3. **The stage draws them.** `MissionScene.cs` (`Actor` gets a body under its lines, `Dress` chooses by the laid out size, the flame shared), `MissionScene.Fight.cs`,
   `ShellPalette.BotBody`. Checked by stills (`--trip-stills`) of the Rift, the ship wreck and a card.
4. **Prove it.** Solution build, quick tests, export, `--verify-checkpoints`, recorded rehearsal, stills beside the recording of 2027-01-01; the notes in the two nested
   `CLAUDE.md` files and the Mission Monitor document.
