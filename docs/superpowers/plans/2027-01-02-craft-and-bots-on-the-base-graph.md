# The Craft and the Bots on the Base Graph: Implementation Plan

Status: Built. Carried out inline by one session, at the owner's word ("Approve, build it").
Spec: `docs/superpowers/specs/2027-01-02-craft-and-bots-on-the-base-graph-design.md`

**Goal:** a built pad's icon is its craft, lit at home and faint away, and the hangar's card shows each bot that keeps a place in it as its small picture
over its name, faint while it is not there.

**Architecture:** the rules are in a projection and a shell model, with tests; the two cards draw what they are handed. Both pictures are mission glyphs,
rasterised flat and tinted through `IconSlot`, as every icon on the graph is. No shader, so a card's picture looks like its icons.

## Global constraints

No kernel rule, content, save or checkpoint changes. No card changes size and no route moves. No new colour: lit is `Projection`, faint is `TextFaint`.
Quick tests only; one Godot at a time.

## Review focus

- A launch being prepared: the craft is on its pad and lit, and its bots are already aboard and faint.
- A bot at a factory for a refit keeps its cell, and a bot that is lost gives it up.
- The hold's wide card (Resource Storage) is unchanged: it is the same class as the hangar's.
- A hangar no pad of which is built yet, and a bare or unbuilt pad: the pad's own icon, no craft.
- A glyph file that is missing costs that picture and not the card.

## Tasks

1. **Who keeps a place.** `src/Dimenship.Core/Presentation/HangarBots.cs`: `Kept(snapshot, storage)` is every bot that keeps a place in the hangar, in
   roster order, null for a storage that is no hangar; `Count` counts the same bots by the same private rule. Tests in `HangarBotsTests`:
   `WhoKeepsAPlace_IsEveryBotOfTheHangar_HomeAwayOrAtAFactory_InRosterOrder`.
2. **The craft is home.** `src/Dimenship.ShellModel/StandingWords.cs`: `CraftIsHome(MissionState? underWay)`, which `Standing` words by. Test:
   `ThePadSaysCraftAway_ExactlyWhileItsCraftIsNotHome`, over every phase.
3. **The hangar's cells.** `src/Dimenship.ShellModel/HangarCells.cs`: `HangarCells.Of(snapshot, catalog, storage)` is a `HangarCell(Name, Glyph, Home, Tip)` a
   bot, null for no hangar. `Glyph` is `BotArt.Glyph`'s file name; `Tip` is the name and the frame, and where the bot is when that is not the hangar
   (`BotPlace.Of`). Tests in `HangarCellsTests`, on the shipped vessel with a crew sent.
4. **The small craft.** `dimenship/assets/missions/glyphs/craft_small.svg` and its keep sidecar; `MissionGlyphs.Side`. It joins the glyph test of the
   miner's canvas.
5. **The cards.** `IconSlot.SetGlyph(name)` and `Resize(size)`; `NodeCard.Mark(glyph, tint)` swaps the header's icon; `ExecutorCard` marks a built pad;
   `StorageCard` draws `HangarCells`.
6. **Checks and notes.** Stills of the base graph, the quick suites, export, checkpoints, rehearsal; `dimenship/scripts/ui/focus/CLAUDE.md`, the root's
   glyph line, the spec's and this plan's status.
