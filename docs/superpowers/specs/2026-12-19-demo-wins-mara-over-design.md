# The demo wins Mara over: Design

Date: 2026-12-19

Status: Approved by the owner and built, 2026-12-19. The beat times in Decision 8 are estimates until a rehearsal.

## Goal

Change what the publisher demo (Campaign's first ten minutes) is about after the first mining trip. Today its high
point is a bot that is caught and a program the player fixes. Evidence missions are now pre-coded, so that moment goes.
The new one is **Mara**: she starts by doubting the player, asks "Why should I trust you?", and by the end takes the case.

The opening stays as it is, with one addition: it says why the ship is unfinished and why the player is building.

## Source material

The owner's words, 2026-12-19:

- Evidence missions are pre-coded. "Let's for now just display 'mission is uploaded'."
- Up to the first mining trip the demo is fine, with a little more on finishing "the very essential functionality of the
  base", and why it was not finished at home: very complex work under high gravity. It took **weeks, not years**, and it is
  finished with the **existing base machinery**.
- Then the lawyer, in a **small chat that plays by itself**: we insist it was not us, and she ends with "Why should I trust
  you?" Then the player's character thinks of the mission.
- Today's bot and corridor stay for now; #95 follows.
- At the end Mara says the cleaner, by name, will be a witness for the defense, that she is taking the case, and that the
  first hearing is in one day. That time should be used well, because strata further and further behind are harder to reach.
- Time runs at **1:30** on normal difficulty.
- The chat is on the story plate.
- What comes after (the bots' optimization, the ship's AI, Recon and Scavenging) is for the documents only.

Related: `docs/design/story.md` (the words start there), `2026-12-14-demo-watches-the-night-again-design.md` (the demo as it
stands, whose Decisions 2, 4 and 5 this replaces in part), #95 (the new bot and mission), #96 (programs for bots).

## Goals, non-goals, anti-goals

**Goals**

- A viewer can say why the player builds, why Mara doubts, and what changed her mind.
- The evidence mission succeeds on its first trip and asks for no program.
- No screen of the game offers to program an evidence bot.

**Non-goals**

- The sphere bot, the camera swap and the half hour of filming (#95).
- Programs for extraction bots (#96).
- Anything in *Later*, below. A difficulty setting.
- Any change to `Dimenship.Core`, the save format, the sites, the economy or the corridor's animation.

**Anti-goals**

- A chat that waits for the player or offers replies. It is watched.
- Words that call the recording proof. It is something Mara can check; the witness is the proof.
- A message on screen about an upload that looks like a step the player must do.

## Approaches

| | What it is | Trade-off |
|---|---|---|
| **A. A chat on the story plate (chosen)** | The full-screen plate, Mara's drawing on one side, the messages on the other | Mostly a new layout for a plate that already reveals its text line by line. Stops the game while it plays |
| B. A message window over the running ship | A panel in a corner while the base works | The ship's AI could use it later, but it is a new surface, and a story moment is easily missed while building |
| C. Plain sentences on today's plate | The same words, centred under the drawing | Almost no work, but reads as narration |

The owner picked A on 2026-12-19, because these are the demo's two most important story moments.

## Decisions

### 1. The beats

| On screen | Id | Kind | Change |
|---|---|---|---|
| | `intro` | plate | Sentences 1 and 3 (Decision 2) |
| DIRECTIVE 1 | `build_pad` | directive | New briefing (Decision 2) |
| DIRECTIVE 2, 3 | `extraction_bot`, `rift` | directive | None |
| | `lawyer` | **chat** | Replaces the one-sentence plate. Still records `lawyer_request` |
| DIRECTIVE 4 | `evidence_bot` | directive | New briefing: the idea |
| DIRECTIVE 5 | `watch` | directive | Renumbered. Its trip always succeeds and goes on to `lead` |
| | `lead` | plate | None. The button stays SUBMIT TO MARA |
| | **`answer`** | **chat** | New: Mara's first answer |
| DIRECTIVE 6 | `prepare` | directive | Renumbered |
| | `reply` | **chat** | Replaces the plate. The demo ends on it |

`program`, `debrief` and `fix` are removed. The debrief only says which program rules fired, and no rule is the player's now.

### 2. The words

They go into `docs/design/story.md` first and are copied from there.

**Intro.** Sentence 1 begins "I was still building the Dimenship when my AI cut in" in place of "I was tuning the Dimenship",
which sounds like a finished ship. *(Claude's call.)* Sentence 3 ends "where time runs slow, and every day at home lasts a
month."

**Directive 1, Build the first Launch Pad:**

> The Dimenship left unfinished. At home, gravity made every hull section a crane job, and each one took weeks. Out here
> they weigh nothing, and the machinery aboard can finish the work.
>
> First the essentials: a Launch Pad, because nothing leaves without one.

**The lawyer** (`lawyer`):

| | |
|---|---|
| ME | I didn't kill Varn. |
| MARA | Everyone says that. The records say you did, and they close the case at dawn. |
| ME | The records are forged. |
| MARA | There's a clip: you and a cleaner, in the corridor outside his lab, 02:14. |
| ME | I was never in that corridor. |
| MARA | Why should I trust you? |

Her clip tells the player where to look, so the mission follows from the chat.

**Directive 4, Assemble an evidence bot:**

> She won't take my word. But one stratum runs a day behind home, and there that night hasn't happened yet. A machine of
> mine could be in that corridor at 02:14 and film who really walks it.
>
> Have the factory make an evidence bot.

**Mara's first answer** (`answer`), after SUBMIT TO MARA:

| | |
|---|---|
| ME | That corridor, that night. She's alone in it. |
| MARA | That's no evidence. But I can ask her. |

**Mara's reply** (`reply`):

| | |
|---|---|
| MARA | Her name is Ruta Lind. She remembers that corridor, and she was alone in it. She'll be a witness for the defense. |
| MARA | I'm taking your case. The first hearing is in one day. |
| MARA | Use that day well. The longer you wait, the further behind that night falls, and strata that far back are harder to reach. |

The courier of today's reply is dropped, because nothing before it mentions one. **Ruta Lind** is Claude's placeholder.

### 3. Time: a day at home is thirty on the ship

1:30 is the normal rate. The hearing, one day off, is a month away on the ship, and a dawn eight hours off is ten days. No
code reads the rate: it lives in the words only, and the game has no difficulty setting. The story document records that a
difficulty may change it later (1:60 is easier, 1:15 harder).

It also makes Mara's warning literal. The murder night can be watched in a stratum a day behind only while it is less than
a day old at home. A day later it takes a stratum two days behind.

### 4. The chat

```
+----------------------------------------------------------+
|                     MARA QUELL · HOME                    |
|                                                          |
|   [ lawyer.svg ]     ME                      HOME 22:10  |
|   [            ]     I didn't kill Varn.                 |
|   [            ]                                         |
|   [            ]     MARA                    HOME 22:11  |
|   [            ]     Everyone says that. The records     |
|   [            ]     say you did, and they close the     |
|   [            ]     case at dawn.                       |
|                                                          |
|                       CONTINUE                           |
+----------------------------------------------------------+
```

- It is watched: the drawing is traced, then the messages appear one at a time and stay. CONTINUE comes after the last. Any
  key or click shows the whole chat at once and does not also continue, as on every plate.
- Each message has who speaks, the words and a time. The two speakers are told apart by name and by colour.
- **A message stays long enough to read before the next:** 45 ms for each character, and at least 1.2 s. These numbers sit
  beside the plate's own so they can be tuned in one line. *(Claude's call.)*
- **The times are home time**, a minute or so apart: 22:10 to 22:15 for the lawyer, 22:40 and 22:41 for her answer, 23:50 to
  23:52 for her reply. *(Claude's call, and a change from the conversation, which spoke of the ship's date.)* The status bar
  shows the ship's own clock, which has not moved days or hours between two messages, so a ship's date would contradict it on
  the same screen. Home time also shows the evening running toward dawn. It is the evening after the murder, which is what
  leaves 02:14 still to come in the stratum a day behind.
- It scales with the window as the plate does. All six messages of the longest chat fit at 1280 × 720 without scrolling.
- **One copy of each chat.** The Vessel menu's *Lawyer's request* shows the lawyer's chat again on its own glass, and the
  plate that opens outside the demo draws the same one.

### 5. MISSION IS UPLOADED

- **Programs.** The Evidence Bot stays under BOTS, tagged `UPLOADED` in place of `PREVIEW`. Picking it shows its name and
  `MISSION IS UPLOADED` where an editor would be, with no palette, canvas or button.
- **The launch screen.** With an evidence bot in a bay, the screen's note reads `MISSION IS UPLOADED`. It is information and
  never holds CONFIRM LAUNCH. A missing bot is still what the note says first.
- Both apply in Campaign and Free play alike, from one constant.

### 6. The trip

The uploaded mission is Corridor Watch with the hold rule in it: what the fixed program is today. Its walk and animation
exist: the bot waits in the pillar's shadow while the drone passes, records the cleaner and comes home. Every evidence trip, in
every game, flies it.

`CorridorWatch` and `MissionProgram` stay, because the animation is laid out from that walk. #95 replaces them.

### 7. What is deleted

- The Evidence Bot's editor: `MissionEditor`, `RuleCanvas`, `BlockPalette`, `ProgramModel`, `ProgramVocabulary`,
  `ProgramLibrary`, `MissionDraftBridge`, and what only they use. What the facilities' editor shares with them stays.
- The director's debrief, its captured programs, a beat's `Next` and `OpensProgram`, and the ports and shell state behind
  them, where nothing else uses them.
- The program in a demo checkpoint. `DemoCheckpointFile` becomes version 4, and older files are refused as they are now.

Deleted and not hidden, because stage 2 (#96) is decided to build on the facilities' programs and not on this.

### 8. The wait, the checkpoints and the rehearsal

- `ReplyLagTicks` is timed from SUBMIT TO MARA, and the clock runs while the new `answer` chat plays. The lag is measured again
  on the playthrough, with the chat's reading time added to the presenter's allowance, so a crew that takes every suggestion
  is still home before Mara's reply.
- The checkpoints are recorded again, one for each beat.
- The autopilot drops its moves for the three removed beats and watches the chats as it reads a plate.
- The rehearsal's targets lose the programming rows. First numbers, to be corrected by the next rehearsal: intro 0:45, pad
  1:00, extraction bot 0:45, Rift 1:00, the lawyer 0:45, evidence bot 0:45, the corridor with the lead and her answer 1:45, the wait
  1:00, her reply 0:45; in all **8:30**. *(Claude's call.)*
- The presenter's sheet is rewritten to match, with its talking points on the program replaced.

### 9. The story document

- Section 1 gains the owner's new facts: the gravity, the weeks and the machinery; 1:30; Mara starts in doubt and is won
  over; the witness; the hearing in a day.
- Section 2 takes the words above.
- Section 3 is brought into line: Mara is no longer "the one person at home who believes him" at the start; the case is not
  adjourned but goes to a first hearing; and at 1:30 he comes home **months** older, not years.

## Later: for the documents only

**Nothing here is built, planned or given a ticket until everything above and #95 are done.** It is recorded in the story
document and here.

The month before the hearing is the next stretch of the demo:

1. **Better mining bots.** The player makes the extraction bots work better. #96 gives them programs.
2. **The ship's AI is upgraded.** She is introduced as a small hologram on the screen. The story document drafts her as
   Lyra.
3. **The upgrade opens Recon and Scavenging.**
   - **Recon** enters a *faster* stratum, where more time has passed, and searches its news and internet for ships that were
     lost.
   - **Scavenging** then sends scavenger and battle bots to what Recon found.

Questions for that design: where the hologram stands and whether she speaks; what upgrading her costs; what Recon brings back
and how sure it is; how far a fight is simulated; whether Recon is a new kind of mission in the GDD, which has Mining,
Scavenging and Investigation.

## Left to the builder

The types that carry a chat, the plate's exact spacing and colours within the palette, where on the launch screen's foot the
note stands, and how the removed code is split into commits.

## Testing

Functional tests, as the owner asked; no long runs.

- The demo plays through to Mara's reply on a real engine, with one corridor trip, which is recorded.
- The beats are the ones in Decision 1, in order, and the directives count 1 to 6.
- Every chat has its speakers, words and times, and the words match the story document.
- A chat's messages appear in order, each stays its time, and finishing it shows all of them.
- The suggested crew is home before Mara's reply.
- Every beat's checkpoint loads.
- In the running game, looked at and photographed at 1280 × 720 and 1920 × 1080: the three chats, the Programs screen on the
  Evidence Bot, and the launch screen with the note.

The Windows export and the rehearsal run only when the owner says so.

## Done when

- Campaign plays as Decision 1 says, and nothing in it asks for a program.
- Picking the Evidence Bot in Programs, in any game, says `MISSION IS UPLOADED`, and so does its launch.
- The story document, the presenter's sheet and the code notes agree with the game.
- #95 and #96 are updated: the programming steps and the preview editor are already gone, the demo's beats are these, and
  time runs at 1:30.
