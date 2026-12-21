# Dimenship — Story v0.1

The one place the story is written down. It records what the owner has settled, holds the words
the demo shows, and carries a full draft of the story for the owner to change.

**Status:** started 2026-12-12. Settled by the owner: the premise, the opening, the Dimenship, its craft and
the shift; and since 2026-12-19 why the ship is unfinished, how fast time runs, and how Mara is won over.
Drafted by Claude for the owner to change: the demo's words (section 2) and the whole story (section 3).

**Where the story was before this document** (each one still says what it says; this document
does not replace them):

- `docs/Game Design v0.9.md`, §1 High Concept and the *Campaign Frame* row: the premise.
- `docs/superpowers/specs/2026-12-11-publisher-demo-design.md`, Decision 1 *The arc*: the demo's
  story beats.
- `src/Dimenship.ShellModel/Demo/PublisherDemo.cs`: the sentences the demo shows, which were
  `[PLACEHOLDER]` until 2026-12-12 and now copy the sentences in section 2.

---

## 1. What is settled

### The premise (GDD §1)

- The player is a researcher **framed for murder**. The frame is fabricated physical evidence,
  manipulated records, and judgement processed by an administrative AI.
- He works from a **dimensional vessel**, the Dimenship, on a remote **refuge stratum**.
- **Direct action is impossible.** He sends autonomous robot teams into parallel strata instead.
- The campaign arc is to **reconstruct the fabricated case** and then **return to the Native
  Strata**. It runs through strata operations, witness discovery, contradiction analysis and
  cross-stratum comparison.

### The opening (the owner, 2026-12-12)

- **The race.** The Dimenship is a dimensional vessel able to travel to the strata. **Several
  dozen competing companies** are working on the concept, and the player is one of them.
- **Where he is when it starts.** He is fine-tuning his own Dimenship. (Since 2026-12-19 the demo says he is *still
  building* it, because the vessel left unfinished.)
- **The killing.** An acquaintance of his, who works for a competitor, is killed.
- **How he learns of it.** His **local AI** tells him that he is being framed for the killing.
- **The clock.** The AI tells him urgently that he has **a few minutes** before he is captured.
- **The decision.** It is instant: he flees in the Dimenship to a **slower-time stratum**,
  where he has time to think, assess and plan.

### The Dimenship, and the shift (the owner, 2026-12-12)

- **What it looks like.** A ring vessel: a plated outer ring with light slots round its inner
  band, spokes to a hub, a core unit to one side and a prow to the other, and the core burning
  at its centre. The owner's reference is `WIP_Icon_full.png` (half blueprint, half hull), kept
  outside the repository.
- **How it travels.** It does not fly and it does not land. It **shifts**: the world folds round
  it and it is in the void of a distant stratum. It stays in that void. Whatever reaches a
  stratum's surface is a machine it sends.

### The unfinished vessel, and the craft (the owner, 2026-12-15)

- **It left unfinished.** The departure was an emergency, and the Dimenship was not yet fully
  built. One launch pad was nearly done, with its materials aboard. Nothing else had been started,
  and even the space for it has to be prepared. Completing the vessel takes most of the campaign.
- **The craft belongs to its pad.** A craft is the part of a launch pad that is shifted into
  another stratum. It keeps a pull back to the pad, which returns it to the exact stratum and
  coordinates it left.
- **What can be lost.** The craft always comes back. The machines it carried may not, and when a
  trip fails the cargo already aboard is lost with them.

### Why it is unfinished, and how fast time runs (the owner, 2026-12-19)

- **Gravity.** The vessel was not finished at home because building it there was very complex work under high gravity.
  Each part of the hull took **weeks** (not years). In the void the parts weigh nothing, and the **machinery already
  aboard** can finish the work; he does not build it by hand.
- **What comes first** is the very essential functionality of the base.
- **The time rate is 1:30.** A day at home is a month in the refuge stratum. That is the normal rate, and a difficulty may
  change it later (1:60 is easier, 1:15 harder). No code reads it: it lives in the words only.

### How Mara is won over (the owner, 2026-12-19)

- **She starts in doubt.** When they first talk, he insists that it was not him. She has the records against him, and a clip
  of him with a cleaner in the corridor, and she asks: *"Why should I trust you?"*
- **The recording is his answer.** It is not evidence. It shows the cleaner alone in that corridor, and that is something
  Mara can ask the cleaner about.
- **The cleaner is the proof.** She will be a witness for the defense, and Mara takes the case.
- **The first hearing is in one day**, which is a month on the ship. That time is worth using well: the longer he waits, the
  further behind that night falls, and strata that far back are harder to reach.

The demo shows the opening, the shift and how Mara is won over, and nothing later.

---

## 2. The demo's words

These are the sentences and the messages the demo shows. The intro shows drawing *i* with sentence *i*. A beat's number here
is the presenter's sheet's and the rehearsal report's.

The words are copied into `PublisherDemo.cs` (`Beats`) and `StoryChats.cs`, and a change starts here and is copied there.
`EveryStorySentence_IsInTheStoryDocument` fails until the two agree, and `EveryStoryPlate_SaysSomething_AndNoPlaceholderShips`
fails the build if a placeholder comes back. The checkpoints do not hold the text, so a change to it needs no re-recording.

The words are Claude's, written at the owner's request from section 1; "Why should I trust you?" is the owner's. The owner
may rewrite any of them. **Claude's inventions** in them, each the owner's to change: the victim's name (Elias Varn) and that
he was once a friend; the lawyer's name (Mara Quell); the cleaner's name (Ruta Lind); the four minutes; the case closing at
dawn; and the home times on the messages.

### Beat 0 — the intro (four sentences, four drawings, about 0:45)

| # | Drawing (`dimenship/assets/demo/`) | Sentence |
|---|---|---|
| 1 | `intro_1.svg`: the researcher at the console in the Dimenship's control room, leaning to the keys under the alarm lamp, the AI's countdown 3:59 hanging over the screen where its warning shows | *I was still building the Dimenship when my AI cut in: Elias Varn was dead — a rival's engineer, once a friend — and every record said I killed him.* |
| 2 | `intro_2.svg`: the sensor array and the enforcement threat: the hangar dome and the dish sweeping the sky, fighters and pods coming in on dashed tracks, a reticle on the last | *Enforcement was already on its way. It gave me four minutes.* |
| 3 | `intro_3.svg`: the Dimenship as a blueprint, face-on on its centre lines, its blades, prow and core unit, with construction circles and callouts; once the sentence is read, the vessel folds edge-on and fades under a contracting ripple, and the blueprint stays round the place it stood | *I had one way out. I shifted — out of the world, into the void of a distant stratum where time runs slow, and every day at home lasts a month.* |
| 4 | `intro_4.svg`: the shift into the void: the ring riding a plane of the world as a sheet of it folds away below, and a craft dropping in a cone of light onto a rock of the stratum | *Here I can think. I can plan. I can't go back — but my machines can.* |

### Beat 1 — Build the first Launch Pad (the briefing)

*The Dimenship left unfinished. At home, gravity made every hull section a crane job, and each one took weeks. Out here they
weigh nothing, and the machinery aboard can finish the work.*

*First the essentials: a Launch Pad, because nothing leaves without one.*

### Beat 4 — Teach the pad to unload itself (the briefing)

*Do I have to do this every time? Maybe I should automate it. The pad can run a program.*

It comes straight after the player has first unloaded the craft by hand (the owner, 2026-12-20).

### Beat 5 — the lawyer (a chat that plays by itself)

Drawing: `lawyer.svg`, Mara standing full length in a high-collared long coat, belted, and riding boots, her hair up in a
bun, reading the message on a tablet in her hand. Traced from the owner's reference, and still a figure and not a likeness:
the reference leaves the face blank. It stands beside all three chats.

| Who | Home time | Words |
|---|---|---|
| ME | 22:10 | *I didn't kill Varn.* |
| MARA | 22:11 | *Everyone says that. The records say you did, and they close the case at dawn.* |
| ME | 22:12 | *The records are forged.* |
| MARA | 22:13 | *There's a clip: you and a cleaner, in the corridor outside his lab, 02:14.* |
| ME | 22:14 | *I was never in that corridor.* |
| MARA | 22:15 | *Why should I trust you?* |

She does not believe him yet, and the last line is the owner's. The clip she names is where to look: the evidence mission is
the answer he thinks of. The times are home time, on the evening after the murder, so that 02:14 of the night before is still
to come in a stratum a day behind. At 1:30, a dawn eight hours off at home is ten days in the refuge stratum.

### Beat 6 — Assemble the evidence bot (the briefing: his idea)

*She won't take my word. But one stratum runs a day behind home, and there that night hasn't happened yet. A machine of mine
could be in that corridor at 02:14 and film who really walks it.*

*Have the factory make an evidence bot.*

### Beat 7 — the lead (one sentence; the button reads SUBMIT TO MARA)

*In a stratum a day behind home, my bot watched that night again: the cleaner in the clip walked
the corridor at 02:14, alone. Mara can ask her what she saw.* Drawing: `corridor.svg`, the
recording itself: the corridor outside Varn's lab in perspective, as the bot saw it from the
pillar's shadow, with the cleaner walking it alone, framed by the viewfinder's brackets.

The plate's button reads *SUBMIT TO MARA* rather than CONTINUE. There is no choice to make: the
player never sends a guess, and the press confirms what the mission made certain (the owner,
2026-12-14).

### Beat 7 — Mara's first answer (a chat, straight after SUBMIT TO MARA)

| Who | Home time | Words |
|---|---|---|
| ME | 22:40 | *That corridor, that night. She's alone in it.* |
| MARA | 22:41 | *That's no evidence. But I can ask her.* |

A directive then asks the player to build up while she checks (more bots, a crew at the Rift), and ends *The pad unloads itself now.* Her reply comes on her own
clock, whatever the player has done.

### Beat 9 — Mara's reply (a chat; the demo ends on it)

| Who | Home time | Words |
|---|---|---|
| MARA | 23:50 | *Her name is Ruta Lind. She remembers that corridor, and she was alone in it. She'll be a witness for the defense.* |
| MARA | 23:51 | *I'm taking your case. The first hearing is in one day.* |
| MARA | 23:52 | *Use that day well. The longer you wait, the further behind that night falls, and strata that far back are harder to reach.* |

---

## 3. The whole story (Claude's draft, 2026-12-12)

Written at the owner's request to carry the story past the demo. Nothing in this section is
settled until the owner says so; it is one coherent version to react to, built on section 1, the
demo's words in section 2 and the GDD's campaign frame (witness discovery, contradiction
analysis, cross-stratum comparison, the final return to the Native Strata). Names are
placeholders in spirit even where they read as final.

### 3.1 The world

- **The Native Strata** is home: one world, governed by the **Concordance**. Its courts no longer
  hear cases. Records go in and a verdict comes out of the **Arbiter**, an administrative AI. The
  Arbiter is not corrupt. It judges exactly what it is given, and **whoever controls the records
  controls the verdict**. That is the game's theme. Every record can be forged by someone with
  the access, so a better record never wins the case. **What a person saw cannot be rewritten**,
  and that is how the player wins: by finding the people who were there, and asking them the
  right question.
- **The strata** are other layers of reality, reached only by shifting. Most are void, with
  fragments of matter hanging in it, and time runs at different rates in different strata. The
  **refuge stratum** runs a month to each day at home.
- **The race.** The Concordance has promised a charter, sole rights to the strata, to the first
  company whose vessel shifts and returns reliably. Dozens are trying. Contract disputes in the
  race are settled by the Arbiter, like everything else.
- **Lagging strata.** Near home lie strata that are almost copies of it, displaced in time: one
  runs a day behind, another a week, another a month. In them the night of the murder is still
  happening, or has only just happened, and a machine can watch it. What it sees is not evidence,
  because it is not home and has drifted from it, but it is a **lead**: who was really where. The
  shorter the lag, the more it can be trusted, and agreement between several strata is what turns a
  sighting into a lead Mara can act on. Short lags pull hardest on the Dimenship's stabilisation,
  so the reliable ones cost the most energy.

### 3.2 The cast

- **The protagonist**: Ilan Reyne, founder and lead engineer of Reyne Dimensional, one of the
  smaller firms in the race, and a near-certain winner of it. He narrates in the first person.
- **Lyra**, the vessel's local AI, and she has a personality: a voice the player hears more than
  anyone else's, dry and warm, the one companion in the refuge stratum. She flies the Dimenship,
  runs its schematic and talks him through it, which is also how the player is taught the game.
  She knew first because she watches the Arbiter's public docket, and the case against him was
  filed complete, evidence and all, nineteen minutes before Varn's body was reported. Lyra is
  trustworthy, but one of the records used against him came from Lyra's own telemetry, and
  neither of them knows how. That doubt runs to Act 3, and it is hers as much as his.
- **Elias Varn**, the victim: an engineer at **Halcyon Shift**, the largest company in the race,
  and once Ilan's colleague and friend. Two days before he died he sent Ilan a message Ilan never
  answered: *"Someone is writing the race's verdicts. Call me."*
- **Mara Quell**, the lawyer Ilan turns to. She does not believe him at first: the records say he did it, and everyone says
  he did not. The cleaner's own memory of that corridor wins her over, and she takes the case. Her messages reach him
  stretched thin across the strata. She can file anything with the Arbiter; she cannot make it look.
- **Ruta Lind**, the night cleaner in the CCTV clip, and the first witness for the defense.
- **Oren Hask**, Halcyon Shift's director. He wants the charter.
- **Ines Marlow**, a records custodian at the Concordance's registry, with write access to the
  working records the Arbiter reads. She is Hask's instrument, and later his liability.

### 3.3 What really happened

For two years Hask has been winning the race by removing competitors through the Arbiter. Marlow
altered the working records of contract disputes (a falsified safety log, a forged transfer of
patents, a backdated breach), and three rival companies were ruled out of the race one by one.
Their crews, facing ruin or arrest, scattered: one shifted out and never came back.

Varn found the pattern in Halcyon's own accounts and went to Ilan, the strongest rival left. Hask
learned of it. Varn was killed, and the murder was laid on Ilan with records Marlow wrote: a door
log putting Ilan's key in Varn's lab, a transit record, a CCTV clip of Ilan in the corridor
outside the lab, and a clip of Ilan's vessel telemetry,
copied through a firmware backdoor in a navigation module both firms bought from a Halcyon
supplier. One killing silenced the witness and removed the last competitor.

What Marlow could not reach were the people. The CCTV clip is real footage with Ilan edited in,
so everyone else in it was really there: a night cleaner, a courier, a guard on his rounds. Each of
them remembers a corridor without Ilan in it. The same is true of every earlier forgery: somebody
was on the loading dock the night the safety log says it failed, and somebody signed for the
patents the day the forged transfer says they changed hands.

### 3.4 The campaign, in four acts

1. **Refuge.** Ilan survives in the slow stratum and builds the Dimenship up from an emergency
   footing into a working vessel. The first evidence runs watch the murder night in strata a day
   or two behind home, and find the cleaner in the CCTV clip walking the corridor alone. Mara asks
   her, and she will say so in court. Mara takes the case, and it does not close at dawn: it goes to a first
   hearing in one day, which is a month on the ship. At that hearing the clip falls, and the next one is set. *The player learns: production,
   launches, programs, failure as telemetry, and that a lead needs more than one stratum.*
2. **The pattern.** Varn's message leads to the three companies ruled out before Ilan. Their
   rulings are on the docket, and the nights their records were forged can be watched in lagging
   strata. Each person found there is a **witness**, and their crews are somewhere in the strata
   too: a stranded crew, a wreck, a beacon still repeating a distress call in a stratum where it
   has only been minutes. Every mission is a choice between two tracks: discredit another exhibit
   to win the next adjournment, or follow the pattern toward who built it. The Case Board fills
   with questions for witnesses, and Marlow's access is behind every forged record they
   contradict. *Witness discovery, sampling strata, the hearings as the clock.*
3. **Varn's last days.** Varn kept a copy of what he found where Hask could not reach it: on a
   Halcyon test vessel he shifted out and left in a deep stratum. Recovering it means robots in a
   hostile stratum Halcyon now patrols, because Hask knows the player is hunting. Its contents
   tie Marlow to Hask, and they answer Lyra's doubt: the telemetry clip was taken through the
   backdoored navigation module, which the player must find and pull out of his own vessel.
   *Hazardous missions, refit, the vessel as evidence.*
4. **Return.** The Final Reconstruction Packet (GDD §9): the witness chain, the questions, and the
   backdoor. It has to be ready before the last hearing, which in the refuge stratum is months
   away. Ilan shifts home and gives himself up, because the questions are his to ask. At the
   hearing each witness is asked one prepared question, each answer contradicts one exhibit, and
   the frame comes apart in order. The Arbiter, its confidence gone, reverses itself without
   hesitation and convicts Hask and Marlow as readily as it once convicted Ilan, which is its own
   unease.

### 3.5 The ending

He left at night with four minutes. He comes home days later by the home calendar, in time for the
last hearing, and months older than anyone who saw him go. The Dimenship works, the charter is his if
he wants it, and the Arbiter still judges whatever records it is given. Whether he takes the
charter, or spends it on making the Arbiter hear people and not only records, is the last choice
and the owner's to write.

### 3.6 Later: the month before the first hearing (the owner, 2026-12-19; not to be built yet)

**Nothing here is built, planned or given a ticket until the demo as section 2 tells it, and the new evidence bot and its
mission (#95), are done.** It extends the demo past Mara's reply.

1. **Better mining bots.** The player makes the extraction bots work better; #96 gives them programs. This first step is
   built (`docs/superpowers/specs/2026-12-20-mining-bot-programs-design.md`, Decision 10): DIRECTIVE 8, straight after
   Mara's reply, where the publisher's demo stops. Its briefing:

   **Teach the miners to share the field**

   *The second miner sat at the first rock while the first one cut it. They both go for the nearest rock. One should look
   for a rock nobody has taken.*

   | Step | Hint under it |
   |---|---|
   | The Extraction Bot launches with a program of yours | On Programs, pick Extraction Bot under BOTS and change a block: that makes your copy. |
   | It prefers a rock nobody has taken | Drag SORT BY into the target above distance, set it to locks, low first, then press APPLY. |
   | Two miners fly it | LAUNCH with two bots. The bays start on your program. |

   The step teaches the target picker (`docs/superpowers/specs/2026-12-21-target-picker-design.md`): a target is a kind
   and the stages that pick one, and a sort by locks before distance sends the second miner to a free rock. A where that
   skips a taken rock does as well on the Rift and also ticks the step.

   The payoff is the trip's report: the first two-bot trip says BOT 2 WAITED 16 S AT ROCK 1: BOT 1 WAS CUTTING IT, and the
   next one has no wait and lands sooner.
2. **The ship's AI is upgraded.** She is introduced as a small hologram somewhere on the screen. Section 3.2 drafts her as
   Lyra.
3. **The upgrade opens Recon and Scavenging.** **Recon** enters a *faster* stratum, where more time has passed, and searches
   its news and internet for ships that were lost. **Scavenging** then sends scavenger and battle bots to what Recon found.

Questions for that design: where the hologram stands and whether she speaks; what upgrading her costs; what Recon brings
back and how sure it is; how far a fight is simulated; and whether Recon is a new kind of mission in the GDD, which has
Mining, Scavenging and Investigation.

---

## 4. What the owner still decides

Section 3 answers every question this document once listed. Each answer is Claude's draft, and
these are the ones that would change the most if the owner answers differently:

1. **The protagonist's name and history** (Ilan Reyne, founder of Reyne Dimensional).
2. **Lyra**: her voice and look (she is meant to carry a little fan service, so whether she has a
   face on screen or only a voice is a real choice), and whether the doubt about her telemetry is
   worth keeping.
3. **The villains**: whether Hask and Marlow, a rival director and an insider, are the frame, or
   whether the Arbiter itself, or Ilan's own company, should be.
4. **The Arbiter's place**: an honest machine fed false records (this draft), or something worse.
5. **The time rate**: settled 2026-12-19 at 1:30, a day at home to a month in the refuge stratum (section 1). Open: whether
   a difficulty setting changes it.
6. **The ending's last choice.**
7. **The evidence model** (2026-12-14): lagging strata, and leads the lawyer verifies with
   witnesses at home, are the owner's direction, written up in
   `docs/superpowers/specs/2026-12-14-evidence-witnesses-and-hearings-design.md`. No hearing is
   lost, the lawyer's lag between a submitted lead and her reply is the clock, and sampling several
   strata is for much later. Still open there: the lag and the trust slip, how many exhibits the
   frame has, and whether Hask has an AI advisor behind him (as the owner's older vision document
   has it). Acts 1 and 2 below still speak of sampling and of hearings as the clock, and follow the
   spec when it is settled.

8. **Why Ilan cannot ride a craft home** (2026-12-15). A craft is always pulled back to its pad, so
   "I can't go back — but my machines can" needs a reason he cannot go for an hour. Claude's
   proposal: in an emergency the pull holds only the craft, because only the craft is part of the
   pad, and whatever is aboard is left in the strata. He can risk a machine that way and not
   himself. The answer also bears on Act 2, where the stranded crews would have to ride a craft
   to be rescued.
9. **Whether the craft's return is Ilan's lead in the race** (2026-12-15). The charter goes to the
   first vessel that shifts and *returns reliably* (§3.1), and his craft do. Claude's proposal:
   that is his invention, proved for machines before it is proved for people.

## 5. Revision notes

- v0.1 (2026-12-12): the document is started. It collects the premise from the GDD and the demo's
  beats from the demo spec, and records the owner's opening. It drafts the four intro sentences
  from that opening and flags `intro_1.svg` (the courtroom) as not fitting it. The same day
  `intro_1.svg` is redrawn as the Dimenship's control room. Then, at the owner's request, the six
  sentences are written and ship in place of the placeholders; the owner settles that the
  Dimenship is a ring vessel that shifts and never lands, and `intro_2` to `intro_4` are redrawn
  to the story (the owner chose from two sketches each).
- v0.1, later the same day: section 3 drafts the whole story (the world, the cast, what really
  happened, four acts and the ending), and the open questions it answers become section 4, the
  six decisions that would change it most.
- v0.1, later still: the vessel's AI is Lyra, a female character with a voice of her own, at the
  owner's request (she is meant to carry a little fan service); she was Wren.
- 2026-12-13: `lawyer.svg` is redrawn as Mara. It predated the story and showed a man in a tie, and
  a black-box playtest read the plate as a different character from the Mara Quell the sentence
  names.
- 2026-12-15: `lawyer.svg` is redrawn from the owner's reference drawing of Mara, full length in a
  long coat, traced to strokes so it stays line art the laser draws. A tinted raster of the
  reference was considered and rejected: the reference is itself line art, so a raster would only
  lose the trace and the drawings' common halo.
- 2026-12-14: §3 is redrafted to the owner's direction. The write-once archives are dropped as
  implausible: every record can be forged, and only what people saw cannot. Lagging strata, where
  the murder night can still be watched, replace them; the CCTV clip joins the forged records; the
  acts follow hearings, each adjourned by an exhibit a witness contradicts; and the return is a
  hearing at which Ilan asks the questions. A replacement for beat 8's sentence is proposed in §2,
  not shipped, because the demo is built around the archive.
- 2026-12-14, later: the four intro drawings are redrawn toward an artist's proposal, beat by beat
  with the owner. The countdown moves into the first panel; the second shows the sensor array and
  the enforcement threat; the third is the ring as a blueprint portrait, so the cradle and the
  ripples go; and the shift moves to the fourth, the ring riding a folding plane of the world while
  a craft drops onto a rock of the stratum. A HUD frame round the strip is shared out among the
  four drawings. The sentences do not change. The artist's captions under each panel were left
  out, because a drawing holds no words and the plate has no place for them yet.
- 2026-12-15: section 1 gains the owner's unfinished vessel and the craft that belongs to its pad:
  the craft always returns, and its crew and loaded cargo can be lost. Section 4 gains the two
  questions this opens, why Ilan cannot ride a craft home and whether its return is his lead in the
  race. No sentence the demo shows changes.
- 2026-12-19: the demo is told again, to the owner's direction. Section 1 gains why the ship is unfinished (gravity, weeks, the
  machinery aboard), the time rate of 1:30, and how Mara is won over: she starts in doubt, the recording gives her someone to
  ask, the cleaner becomes a witness, and the first hearing is in a day. Section 2's lawyer and reply become chats, with a new
  one between them, and the opening and two briefings say more. The courier is gone, because nothing before the reply named
  one. Section 3 follows: Mara no longer believes him from the start, act 1 ends at a first hearing and not an adjournment,
  he comes home months older and not years, and section 3.6 holds what comes after the demo.
- 2026-12-20: the demo gains a beat after the first mining trip, in which the player writes their first program: the pad that
  unloads itself. The beats of section 2 after it are numbered one higher, and older entries here keep the numbers of their day.
- 2026-12-21: section 3.6's first step is written and built: DIRECTIVE 8, *Teach the miners to share the field*, after
  Mara's reply. The publisher's demo still ends on the reply; the campaign goes on to it.
