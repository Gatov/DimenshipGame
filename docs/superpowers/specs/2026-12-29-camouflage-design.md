# Camouflage Is Equipment: Design

Date: 2026-12-29
Status: **Built, 2026-12-29**, but for the rehearsal of the exported build. Decisions 1, 3, 6 and 7 rest on what was agreed in conversation on 2026-12-29. The rest are
its author's proposals, listed under *Calls to check*.
Ticket: #124.

## Goal

The evidence bot is an ordinary Surveyor with ordinary fittings. What lets it pass for a ceiling light is a fitting the
player puts in, so a later mission can ask for another disguise.

## Source material

- Issue #124, its seven questions and its *Done when*.
- In conversation, 2026-12-29: the player fits the camouflage by hand in the demo; the choice of a pattern at the launch
  waits; and the evidence bot may cost more, since it films and does not mine.
- `2026-12-25-bot-equipment-and-robotics-design.md`, Decisions 3, 6, 7 and 12.
- `2026-12-27-bots-fight-a-drone-swarm-design.md`, Decision 8: camouflage takes the defense socket, so a bot carries armour
  or a disguise.
- `2026-12-17-evidence-drone-design.md`, Decisions 3 and 4: how the disguise looks and when it is on.

## What is there today

- The disguise belongs to the authored trip (`DemoTimelines.DayBehind`), so any bot with the camera gets it.
- The defense socket has one fitting, `armour_plate_mk1`. The code takes whatever is in that socket for armour:
  `BotReading.Armour`, the plates of `BotDamage`, `FieldTrip.NoteBroken` and the words of `RunNoteText`.
- The Surveyor supplies 200 of power and the camera draws 150.

## Non-goals

- A choice of pattern at the launch, a second pattern, and any way to find one.
- Hiding from drones. Camouflage does nothing in a fight.
- A new drawing of the corridor's trip.

## Decisions

### 1. One Camouflage fitting, for the defense socket

A fitting may say `"camouflage": true`, which the loader takes only on the kind `defense`. One ships:

| | |
|---|---|
| Id and label | `camouflage`, *Camouflage* |
| Power | draws 50, so the Surveyor runs it and the camera with no core and nothing to spare |
| Cost | 20 kg Basic Metals, 600 of energy |
| Volume, mass, strength | 100 kg, 80 kg, 100: placeholders |

It has no `unlock`. Its picture is the old `active_camouflage.svg`, restored from history (`afc6c9a6^`).

### 2. Camouflage is not armour

`FittingDefinition.Part` says what a fitting is to its bot, a `PartKind`: the socket's kind, but for a defense fitting, which is
armour or camouflage. It replaces each test of the socket's kind where armour is meant, and a report's parts are of it. A bot with camouflage alone reads `armour is 0 %`, as one with an empty socket does. In a fight
camouflage breaks after any armour and before the tool, and the report calls it `CAMOUFLAGE`.

*Why:* otherwise a disguised bot would show an armour figure, and a fighter's program would send it out as a plated one.

### 3. A site names the pattern it needs, and the bot wears it

`catalog/patterns.json` lists the patterns, an id and a label each. One ships: `ceiling_light`, *Ceiling light*. A timed
site may name one in `disguise`, and `native_day_behind` does. The loader refuses a pattern that is not listed, and a
`disguise` on a rock field.

The bot wears the pattern of the site it is sent to. Nothing is chosen, so nothing is saved and a wrong pattern cannot
happen. A picker with one entry decides nothing.

*Later:* with a second pattern come the choice, a field on the launch and the mission, and a save version. A pattern the
player has to find then waits for a story flag, as a site does, so no list of known patterns is saved.

### 4. A launch without it is refused, by name

`BotLack` gains `NoCamouflage` and `BrokenCamouflage`, appended and told last. At a site with a `disguise`:

| | On a screen | Refusal |
|---|---|---|
| None fitted | `NO CAMOUFLAGE` | `SE-K8 has no camouflage.` |
| Broken | `BROKEN CAMOUFLAGE` | `SE-K8 has broken camouflage.` |

`SiteWork` decides it, so the launch and its picker agree. `BotReading.LackAtItsWork` asks every site of the purpose, timed
ones too, so Robotics gives the reason before the bot is built. As with any lack, ASSEMBLE still works on a second press.

*Why not flown and failed:* a timed site has no report to say it in, and the story's next plate rises when the trip is home
(bot equipment spec, Decision 6).

### 5. The corridor draws what was fitted

`DemoTimelines.For` also takes the builds the mission saved. Without whole camouflage the corridor's trip has no disguise:
the bot flies, clamps on and films as a machine, and the header reads `RECORDING` without `DISGUISED`. No launch leads
there. It is held by a test, so the picture cannot go back to being true of any bot.

`TripStills` makes its own mission with no builds, and has to be given one.

### 6. The screens say it

- **Robotics:** the choice in the DEFENSE box says that the fitting is a disguise and lists the patterns, `DISGUISE · PATTERNS: CEILING LIGHT`.
- **Launch:** the note reads `MISSION IS UPLOADED · CAMOUFLAGE: CEILING LIGHT` when the bot aboard wears one.
- **AUTO FIT, Story missions** fits it on both frames, or it would build a bot the corridor refuses.

### 7. The demo's sixth beat gains a fitting

The player fits the camera, then the camouflage, by hand. The beat has three objectives: *The camera is fitted*, *The
camouflage is fitted*, *An evidence bot is assembled*. The second is a new member of `ShellFacts`, true of the draft, of a
bot ordered and of a bot on the roster, as the camera's is.

The briefing's second paragraph becomes, in `story.md` first:

> *The frame comes with nothing to film with and nothing to hide it. Fit the camera, and the camouflage that makes it pass
> for a ceiling light, then have the factory make it.*

**What it costs.** The frame keeps its price, so the bot takes 85 kg of metal in place of 65, with the same 35 kg of
Technical Materials. A reactor makes metal 50 kg a run, so both are two runs, and the bot still takes 7,500 kg of rock of
the 8,000 a trip brings. A trial with the cost and energy added to the camera had the next beat open at tick 973 in place
of 971. `TheDemo_PlaysThrough_WithNoCheckpointsTickMoved` gets the new ticks, and the checkpoints are recorded again.

The beat's target stays 0:30 until a rehearsal says otherwise.

### 8. Saves

The save's format does not change and stays at version 20. The content's version goes up, so saves made before are refused,
as after any change of content.

## What is built, in order

1. Content, loader, and armour told from camouflage (Decisions 1, 2, 3).
2. The refusal (Decision 4) and the basic sets.
3. The corridor's timeline and `TripStills` (Decision 5).
4. Robotics and launch (Decision 6).
5. The demo: story text, objectives, hint, `DemoPlaythrough`, `Autopilot`, rehearsal sheet, checkpoints (Decision 7).
6. Documents: GDD §5.13 and its MVP table, `balance.md` (*The opening*, *Frames and fittings*), and the nested `CLAUDE.md` files.

## How we know it works

1. A Surveyor with the camera alone is refused by the corridor by name. With camouflage it flies, with no power core.
2. Broken camouflage is refused, and flies again after a repair.
3. A bot with camouflage and no plate has no armour on Robotics, in a program and in a fight's report.
4. The corridor's timeline has no disguise at any moment for a build without camouflage, and is today's trip for one with it.
5. AUTO FIT, Story missions builds a bot the corridor takes, on both frames.
6. Each loader rule has a test that breaks one thing.
7. `tools/replay-diff.sh --base-content` reports the mining and fight scripts identical.
8. The demo plays from start to end, its checkpoints verify, and the exported build rehearses clean.

## Calls to check

1. The fitting's numbers in Decision 1.
2. A pattern has no `unlock` until one has to be found (Decision 3).
3. Both frames' story sets carry camouflage (Decision 6).
4. The briefing's new sentence (Decision 7), which is the story's and so the owner's.
