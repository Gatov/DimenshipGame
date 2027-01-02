# Dimenship — Story

The one place the story is written down. It records what the owner has settled, holds the words
the demo shows, and carries a full draft of the story for the owner to change.

**How the world works** (the strata, their clocks, the shift, the craft's pull, gravity and matter, and what a sighting
in another world is worth) is in `docs/design/world-rules.md`, which wins on those rules. Read it beside this document; its
quick reference and clock table are meant to sit open beside a scene. Moved there on 2026-12-22, and each place below
that used to say it now points there.

**Version:** 0.1. The file name carries no version; section 5 records each change.

**Status:** started 2026-12-12. Settled by the owner: the premise, the opening, the Dimenship, its craft and
the shift; since 2026-12-19 why the ship is unfinished, how fast time runs, and how Mara is won over; and since 2026-12-31
what his machines can watch and why he cannot go himself.
Drafted by Claude for the owner to change: the demo's words (section 2) and the whole story (section 3).

**Where the story was before this document** (each one still says what it says; this document
does not replace them):

- `docs/design/game-design.md`, §1 High Concept and the *Campaign Frame* row: the premise.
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
- **The decision.** It is instant: he flees in the Dimenship to a **stratum where time stretches**,
  where he has time to think, assess and plan. (Until 2026-12-22 this read *slower-time stratum*. Seen from home it
  is the refuge's clock that runs fast, a month to a day, so the words were turned round and the meaning kept.)

### The Dimenship, and the shift (the owner, 2026-12-12)

- **What it looks like.** A ring vessel: a plated outer ring with light slots round its inner
  band, spokes to a hub, a core unit to one side and a prow to the other, and the core burning
  at its centre. The owner's reference is `WIP_Icon_full.png` (half blueprint, half hull), kept
  outside the repository.
- **How it travels.** It shifts, never flies or lands, and stays in the void; whatever reaches a stratum's surface is a
  machine it sends (World Rules §4.1).

### The unfinished vessel, and the craft (the owner, 2026-12-15)

- **It left unfinished.** The departure was an emergency, and the Dimenship was not yet fully
  built. One launch pad was nearly done, with its materials aboard. Nothing else had been started,
  and even the space for it has to be prepared. Completing the vessel takes most of the campaign.
- **The craft belongs to its pad**, is always pulled back to it, and is never lost; the machines it carried and the cargo
  already aboard can be (World Rules §4.2).

### Why it is unfinished, and how fast time runs (the owner, 2026-12-19)

- **Gravity.** The vessel was not finished at home, where every hull section was a crane job of weeks; in the void the
  parts weigh nothing and the machinery aboard finishes the work (World Rules §5).
- **What comes first** is the very essential functionality of the base.
- **The time rate is 1:30.** A day at home is a month in the refuge stratum (World Rules §2.3, and its clock table, §3.2).

### How Mara is won over (the owner, 2026-12-19)

- **She starts in doubt.** When they first talk, he insists that it was not him. She has the records against him, and a clip
  of him with a cleaner in the corridor, and she asks: *"Why should I trust you?"*
- **The recording is his answer.** It is not evidence. It shows the cleaner alone in that corridor, and that is something
  Mara can ask the cleaner about.
- **The cleaner is the proof.** She will be a witness for the defense, and Mara takes the case.
- **The first hearing is in one day**, which is a month on the ship. That time is worth using well: the longer he waits, the
  further behind that night falls, and strata that far back are harder to reach.

### What his machines can watch, and why he sends them (the owner, 2026-12-31)

- **More than the murder night.** A lagging stratum can show what led to it: a motive, a preparation. Those lie further
  behind than the night itself (World Rules §2.4).
- **Nothing closes.** A moment of home is never lost. It moves further behind, where the trip is longer, costs more and
  needs a better pad and craft, and the stratum is less like home (World Rules §2.4 and §6).
- **He cannot go home, and he cannot go there.** Home is closed by arrest. A lagging stratum is closed by the pull:
  another version of him is close. The two are different things with different reasons (World Rules §4.3).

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
he was once a friend; the lawyer's name (Mara Quell); the cleaner's name (Ruta Lind), and the stairwell door she wedged with
her mop; the four minutes; the case closing at dawn; and the home times the scenes are meant at.

**The messages carry no times** (2026-12-22). They showed home stamps until then, and at 1:30 those could not agree with the
ship: the seventy home minutes between her answer and her reply are a day and a half aboard, which the demo plays in eight
ship minutes. The words carry the clock instead. The times below are when each scene is meant to happen, for the writer,
and are not shown.

### Beat 0 — the intro (four sentences, four drawings, about 0:30)

| # | Drawing (`dimenship/assets/demo/`) | Sentence |
|---|---|---|
| 1 | `intro_1.svg`: the researcher in his lab coat, seen from behind, at the glass consoles of the Dimenship's control room, a hand on a deck's controls under the alarm lamp, the AI's countdown 3:59 hanging over the pane where its warning shows; every screen is a pane of light over an emitter, as the game's own are, and the tall one is the base graph, its two launch pads still only dashed in | *I was still building the Dimenship when my AI cut in: Elias Varn was dead — a rival's engineer, once a friend — and every record said I killed him.* |
| 2 | `intro_2.svg`: the sensor array and the enforcement threat: the hangar dome and the dish sweeping the sky, fighters and pods coming in on dashed tracks, a reticle on the last | *Enforcement was already on its way. It gave me four minutes.* |
| 3 | `intro_3.svg`: the Dimenship as a blueprint, face-on on its centre lines, its blades, prow and core unit, with construction circles and callouts; once the sentence is read, the vessel folds edge-on and fades under a contracting ripple, and the blueprint stays round the place it stood | *I had one way out. I shifted — out of the world, into the void of a distant stratum, where I get a month for every day at home.* |
| 4 | `intro_4.svg`: the shift into the void: the ring riding a plane of the world as a sheet of it folds away below, and a craft dropping in a cone of light onto a rock of the stratum | *Here I can think. I can plan. I can't go back — but my machines can.* |

### Beat 1 — Build the first Launch Pad (the briefing)

*The Dimenship left unfinished. At home, gravity made every hull section a crane job, and each one took weeks. Out here they
weigh nothing, and the machinery aboard can finish the work.*

*First the essentials: a Launch Pad, because nothing leaves without one. One mining bot was finished before I ran. It is
waiting in the hangar.*

A fighter waits beside it from the first minute (the owner, 2026-12-30). Nobody speaks of it until the story opens fights.

### Beat 2 — Send it to the Shallow Rift (the briefing)

*Launch the bot to the Shallow Rift and bring the Matter Mix into the hold.*

*No picture reaches me from out there, only the bots' logs. The monitor redraws the trip from them.*

The second paragraph says why a trip is a drawing and not a film (World Rules §4.3).

### Beat 3 — Teach the pad to unload itself (the briefing)

*Do I have to do this every time? Maybe I should automate it. The pad can run a program.*

It comes straight after the player has first unloaded the craft by hand (the owner, 2026-12-20). The program asks before it acts:
*if this carries cargo*, *unload this* (the owner, 2026-12-24).

### Beat 4 — the lawyer (a chat that plays by itself)

Drawing: `lawyer.svg`, Mara standing full length in a high-collared long coat, belted, and riding boots, her hair up in a
bun, reading the message on a tablet in her hand. Traced from the owner's reference, and still a figure and not a likeness:
the reference leaves the face blank. It stands beside all three chats.

| Who | Words |
|---|---|
| ME | *I didn't kill Varn.* |
| MARA | *Everyone says that. The records say you did, and they close the case at dawn.* |
| ME | *The records are forged.* |
| MARA | *There's a clip: you holding the stairwell door for a cleaner, Ruta Lind, in the corridor outside his lab, 02:14. Nobody even took her statement.* |
| ME | *I was never in that corridor.* |
| MARA | *Why should I trust you?* |

She does not believe him yet, and the last line is the owner's. The clip she names is where to look: the evidence mission is
the answer he thinks of. The prosecution knows who Ruta is, since she is in the clip, but the Arbiter reads records, so nobody
asked her anything. The scene is meant at about 01:15 the next night, home time, so a stratum exactly a day behind is an hour
from 02:14 of the murder night. At 1:30, the dawn about five hours off at home is about six days in the refuge stratum.

**The forged clip's tell.** In the clip Ilan holds the stairwell door while Ruta pushes her cart through. In truth nobody was
there, and she wedged the door open with her mop. The bot's recording shows that, and so Mara can ask an open question, how
Ruta got her cart through, that does not give the answer away; Ruta's answer then matches the recording without having been
led to it. "Alone" stays the headline everywhere, and the door is how she proves it, so a player who misses the mop in the
drawing still follows the story. The mission animation does not show the door: the lead's still drawing does.

### Beat 5 — Assemble the evidence bot (the briefing: his idea)

*She won't take my word. But one stratum runs a day behind home, and there that night hasn't happened yet. A machine of mine
could be in that corridor at 02:14 and film who really walks it.*

*The frame comes with nothing to film with, nothing to hold it up and nothing to hide it. Fit the camera, the hover engine
that carries it, and the camouflage that makes it pass for a ceiling light, then have the factory make it.*

### Beat 6 — the lead (one sentence; the button reads SUBMIT TO MARA)

*In a stratum a day behind home, my bot watched that night again: Ruta Lind walked the corridor
at 02:14, alone, and wedged the stairwell door open with her mop. Mara can ask her how she got through.* Drawing:
`corridor.svg`, the recording itself: the corridor outside Varn's lab in perspective, looking west and a little to the right as
the bot saw it from the ceiling, where it hung as one more light. Ruta is alone, seen from behind in her cap, work dress and
apron, and is pushing her cart through the stairwell door. The door stands open, held by her mop: the handle is braced under the
door's own and the head is out on the floor, clear of her way. It is framed by the viewfinder's brackets.

The plate's button reads *SUBMIT TO MARA* rather than CONTINUE. There is no choice to make: the
player never sends a guess, and the press confirms what the mission made certain (the owner,
2026-12-14).

### Beat 6 — Mara's first answer (a chat, straight after SUBMIT TO MARA)

| Who | Words |
|---|---|
| ME | *That corridor, that night. She's alone in it, and she props the door open herself.* |
| MARA | *That's no evidence. A door can open differently in another world. But I can ask her how she got her cart through.* |

Meant at about 02:30, home time, once the craft is home.

### Beat 7 — While Mara checks (the briefing)

*Her answer takes time at home, and far more of it here. So the ship works. The miner can fly again, and Central Computing can search
the news of a faster stratum for a ship that was lost. If it finds one, I want two armed bots, and I have one.*

| Step | Hint under it |
|---|---|
| Central Computing is scanning | Click Central Computing and press SCAN FOR SITES. |
| The miner is sent out again | LAUNCH on Launch Pad 1: MINING, the Shallow Rift, one bot. |
| Two bots carry a weapon | Open Robotics and press your fighter in the list, then CREATE COPY, ASSEMBLE and CONFIRM ASSEMBLE. |
| A ship wreck is found | The scan uses micro-cores nothing else needs. If it waits, hold an order. |
| The craft is home | |

All of it at once: the pad unloads the miner by the program of beat 3, and the scan runs meanwhile (the owner, 2026-12-30). Why a computer can find
such a place, and why its coordinates go stale, is World Rules §4.4 and section 3.6.

### Beat 8 — Take the ship wreck (the briefing)

*A small ship that never had a crew, and its own drones guard it. There is metal in them. Send both fighters.*

| Step | Hint under it |
|---|---|
| The fighters are sent to the ship wreck | LAUNCH to COMBAT with both. If the coordinates have run out, scan again. |
| The craft is home | |

They come home with nothing, and nobody is lost.

### Beat 9 — Find out why they ran (the briefing)

*One drone was left, and they came home with nothing. I was not there. But every bot keeps a log, and it says which of my rules it followed.*

It speaks of the fight just flown, and a player of the campaign may have flown another. After one that was won:

*They won. But one of my rules sends a bot home as soon as its armour is low, and the next swarm may be bigger. Before I trust them
with it, I want to see what that rule costs.*

After any other that brought nothing, its first sentence counts no drones:

*They came home with nothing. I was not there. But every bot keeps a log, and it says which of my rules it followed.*

And after one that was left with something aboard:

*They came home early. I was not there. But every bot keeps a log, and it says which of my rules it followed.*

| Step | Hint under it |
|---|---|
| Central Computing scans for another place to fight | Click Central Computing and press SCAN FOR SITES. |
| See why they came home (suggested) | On EVENTS, press REPLAY on the fight's line. Then press the lane of the bot that left first, where it turns back. |
| Every fighter keeps a program of yours | On Programs, pick Fighting drones under BOTS and change a block: that makes your copy, and the fighters in the hangar keep it. |
| It fights on down to 15 % armour | In IF armour is < 30 %, type 15 over the 30, then press APPLY. |
| Try it on twenty swarms (suggested) | Press SIMULATE, then RUN SIMULATION. Nothing is sent. |
| A crew comes home with scrap | LAUNCH to COMBAT with both. If a part is broken, press REPAIR on Robotics first. If nobody comes home, build again and scan again. |

They were not beaten. He told them to run. The simulation says what the change is worth, 11 fights won of twenty as flown and 18 with the number lowered, and what it
costs, ten broken parts where there were three. The two suggested steps never hold the beat. Mara's reply comes on her own
clock, and the glass waits for the craft.

### Beat 10 — Mara's reply (a chat; the demo ends on it)

| Who | Words |
|---|---|
| MARA | *I asked Ruta how she got her cart through that door. She jammed it with her mop, because nobody was there to hold it. She broke the handle doing it.* |
| MARA | *She'll be a witness for the defense. I'm taking your case. The first hearing is in one day.* |
| MARA | *Use that day well. The longer you wait, the further behind that night falls, and strata that far back are harder to reach.* |

Meant at about 04:00, home time, before the dawn the case would have closed at. The broken handle is why she remembers, and
it is a thing at home and not a record, which nobody can rewrite.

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
- **The strata**, the **refuge stratum** and the **lagging strata** are world rules (World Rules §2, §3 and §7): the
  refuge runs a month to each day at home, and near home lie strata a day, a week, a month behind it, where the night of
  the murder can still be watched. What a machine sees there is a **lead**, never evidence: who was really where.
- **The race.** The Concordance has promised a charter, sole rights to the strata, to the first
  company whose vessel shifts and returns reliably. Dozens are trying. Contract disputes in the
  race are settled by the Arbiter, like everything else.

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
- **Ruta Lind**, the night cleaner in the CCTV clip, and the first witness for the defense. The prosecution has her
  name from the clip and never asked her a thing.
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
them remembers a corridor without Ilan in it. The forger gave the clip one touch too many: Ilan
holds the stairwell door for the cleaner's cart, where in truth she jammed it open with her mop and
broke its handle doing it. The same is true of every earlier forgery: somebody
was on the loading dock the night the safety log says it failed, and somebody signed for the
patents the day the forged transfer says they changed hands.

**Where Varn was at 02:14** (the owner, 2026-12-22). Alive, at work in his lab, when Ruta finished there and left. He was
killed after she had gone, so she is the last to have seen him alive, and the forged clip has Ilan in the corridor at
02:14 on his way in. The building's other cameras have her elsewhere through the time of death, which is her alibi: she
is never a suspect, and nobody had a reason to forge those records. The story goes no further into the killing than
that unless it comes to matter.

### 3.4 The campaign, in four acts

1. **Refuge.** Ilan survives in the refuge stratum and builds the Dimenship up from an emergency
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

### 3.6 Later: the month before the first hearing (the owner, 2026-12-19; begun)

It extends the demo past Mara's reply. The demo as section 2 tells it, and the evidence bot's mission (#95), came first. **Item 1's
first steps are built**, as DIRECTIVES 9, 10 and 11, **and so is item 3's scan and first fight**, which the demo itself tells since 2026-12-30 (section 2,
beats 7 to 9). The rest is not.

1. **Better mining bots.** The player makes the extraction bots work better; #96 gives them programs. The first steps are
   built, straight after Mara's reply, where the publisher's demo stops. DIRECTIVE 9 makes the slow trip the next one explains:

   **Send two miners to the Rift**

   *Mara has the case, and the hearing is a month away out here. Metal is what I can make of a month. Build a second miner and send both to the
   Rift.*

   Its steps: *A second extraction bot is assembled*, *Two bots sent to the Shallow Rift*, *The craft is home*.

   DIRECTIVE 10 (`docs/superpowers/specs/2026-12-24-demo-teaches-the-miners-design.md`), which was the demo's lesson until the fights took its place:

   **Teach the miners to leave small rocks**

   *Two miners should have been quicker than that. Play the trip again and ask a bot why it flew where it did. A bot carries
   1,600 kg: teach them to leave any rock that holds less, and try it on the same rocks before you send them.*

   | Step | Hint under it |
   |---|---|
   | See why the last trip was slow (suggested) | On EVENTS, press REPLAY on the trip's line. Then press a mark on a bot's lane, or the lane. |
   | Every miner keeps a program of yours | On Programs, pick Mining rocks under BOTS and change a block: that makes your copy, and the miners in the hangar keep it. |
   | It leaves rocks too small to fill a bot | Drag WHERE into the target above SORT BY, set it to load >= 1600 kg, then press APPLY. |
   | Try it on the same rocks (suggested) | Press SIMULATE, under the replay or on Central Computing, then RUN SIMULATION. Nothing is sent. |
   | Two miners fly it and come home | LAUNCH with two bots. Each flies the program it keeps. |

   The briefing no longer names the fault: the slow trip's replay does (HM-K8 AND HM-B3 SPLIT ROCK 1: 800 AND 690 KG), and the
   simulation's setup says what the change is worth on those rocks (THIS FIELD 2:35 · AS FLOWN 3:15). The two suggested steps
   never hold the beat. The trip's report then compares: HOME IN 2:51. LAST TRIP WITH 2 BOTS: 3:15.

   And DIRECTIVE 11 (`docs/superpowers/specs/2026-12-20-mining-bot-programs-design.md`, Decision 10):

   **Teach the miners to share the field**

   *The miners leave the small rocks now, but both still go for the same one. When it runs out under them they split what is
   left, and each flies home part empty. One should look for a rock nobody has taken.*

   | Step | Hint under it |
   |---|---|
   | Every miner keeps a program of yours | On Programs, pick Mining rocks under BOTS and change a block: that makes your copy, and the miners in the hangar keep it. |
   | It prefers a rock nobody has taken | Drag SORT BY into the target above distance, set it to locks, low first, then press APPLY. |
   | Two miners fly it | LAUNCH with two bots. Each flies the program it keeps. |

   The step teaches the target picker (`docs/superpowers/specs/2026-12-21-target-picker-design.md`): a target is a kind
   and the stages that pick one, and a sort by locks before distance sends the second miner to a free rock. A where that
   skips a taken rock does as well on the Rift and also ticks the step.

   The payoff is the trip's report: the trip of DIRECTIVE 10, on the program that leaves small rocks, says HM-K8 AND
   HM-B3 SPLIT ROCK 1: 1,000 AND 651 KG, and the same field flown with this lesson's program has no such line.
2. **The ship's AI is upgraded.** She is introduced as a small hologram somewhere on the screen. Section 3.2 drafts her as
   Lyra.
3. **The computer scans for ships that were lost, and the first fight is what it finds** (the owner, 2026-12-29;
   `docs/superpowers/specs/2026-12-29-computer-scans-for-sites-design.md`, Decisions 1 and 11). This is what the story called
   Recon. No craft flies and no bot goes: Central Computing searches the news of a *faster* stratum, where more time has passed, from
   aboard. It does not wait for the AI's upgrade (item 2). What it finds is one place, whose coordinates go stale (World Rules
   §4.4) and are good for one trip. No voice speaks of it, since the AI is not introduced yet. It is built, as
   beats 7 to 9 of the demo (section 2). A computer cannot be asked for it before Mara checks the lead.

   None of it can fail for good: the Rift is always there and always safe, and a scan can always be run again. The words are drafts for the
   owner.
4. **Scavenging** sends scavenger and battle bots to what the scans find. Not designed.

Questions for what is left: where the hologram stands and whether she speaks; what upgrading her costs; what a scan finds after the
first wreck; and what the drones' own AI leads to.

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
5. **The time rate**: settled 2026-12-19 at 1:30. Whether a difficulty setting changes it is World Rules §9, question 9.
6. **The ending's last choice.**
7. **The evidence model** (2026-12-14): lagging strata, and leads the lawyer verifies with
   witnesses at home, are the owner's direction, written up in
   `docs/superpowers/specs/2026-12-14-evidence-witnesses-and-hearings-design.md`. No hearing is
   lost, the lawyer's lag between a submitted lead and her reply is the clock, and sampling several
   strata is for much later. Still open there: the lag and the trust slip, how many exhibits the
   frame has, and whether Hask has an AI advisor behind him (as the owner's older vision document
   has it). Acts 1 and 2 below still speak of sampling and of hearings as the clock, and follow the
   spec when it is settled.

8. **Why Ilan cannot ride a craft home** (2026-12-15): answered in part by the owner, 2026-12-31 (section 1, and World
   Rules §4.3). Arrest closes home, and the pull closes a lagging stratum. What is left, a ride to a place with no other
   version of him near, is World Rules §9, question 1.
9. **Whether the craft's return is Ilan's lead in the race** (2026-12-15). The charter goes to the
   first vessel that shifts and *returns reliably* (§3.1), and his craft do. Claude's proposal:
   that is his invention, proved for machines before it is proved for people.
10. **Where Varn was at 02:14**: answered by the owner, 2026-12-22 (§3.3). He was alive and working when Ruta left his
   lab, and was killed after; other cameras give her an alibi. The two answers set aside: he was not in the lab yet,
   or he was already dead in an inner room she did not clean.
11. **How the demo's minutes stand for home's hours** (2026-12-22; for the story's writer). At 1:30 (World Rules §3.2) the
   demo cannot play its story literally. In the recorded demo, Mara's first message comes 8 ship minutes after the shift,
   which is 16 seconds at home, where section 2 means it about 22 hours later (01:15 the next night, so that a stratum a
   day behind is an hour short of 02:14). Her reply comes 27 ship minutes after the shift, 55 seconds at home, where she
   is meant to have reached Ruta and heard her out by 04:00. So there are two gaps:

   - **The start.** Nearly a month aboard should pass between the shift and Mara's first message, and the demo plays 8
     minutes. It also leaves the story to say why Ilan writes to her only then.
   - **Every exchange with home.** Any back-and-forth with home costs the ship days, and the demo plays each in minutes.
     No choice of stratum mends this one.

   The ways seen so far, none chosen:

   - **A. The demo is a montage, with visible cuts**: a line before the lawyer's chat (*twenty-seven days aboard; at
     home, the next night*) and one before her reply. Words only, and it shows the 1:30 premise off; the month is what he
     spent building. The status bar's clock would read 8 minutes at a cut that says 27 days, so the demo would hide it or
     set it forward.
   - **B. Real skips**: at each cut the game runs the vessel forward through the days, so the clock tells the truth. It
     suits the campaign, where waiting on home is play, but a month aboard moves the economy (the dust collector alone
     gathers tonnes), and the checkpoints and beats would be redone.
   - **C. The story fits the clock**: Ilan reaches Mara minutes after he flees, still on the murder night, and the bot
     watches from a stratum about an hour behind, not a day. It mends the start only, needs strata at lags of hours
     (World Rules §9, question 2), and gives up the day-week-month ladder an audience grasps at once.

   Claude's lean, for the writer to overrule: A for the demo, B as the campaign's way of waiting on home.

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
- 2026-12-22: fixes from the physics and story review, to the owner's choices. The refuge's clock is said the right way round
  (his time runs fast against home's, so intro sentence 3 is "where I get a month for every day at home", and section 1's
  *slower-time stratum* is a *stratum where time stretches*). The craft's pull returns it to its pad and not to old
  coordinates. The messages lose their home stamps, which could not agree with the ship at 1:30 and put 02:14 in a
  stratum a day behind after the dawn deadline; section 2 keeps the times the scenes are meant at, now the night after the
  murder. Ruta is named in the lawyer's chat, and the forged clip gains a tell: Ilan holding the stairwell door, which she
  in truth wedged with her mop. Mara then asks how she got her cart through, a question that does not give the answer
  away. `corridor.svg` draws the door ajar with the mop in it; the mission animation does not change. Section 3.1 says
  how a lagging stratum's clock differs from the refuge's, and section 4 gains where Varn was at 02:14.
- 2026-12-22, later: the owner answers it. Varn was alive in his lab when Ruta left at 02:14 and was killed after, and the
  building's other cameras give her an alibi. Section 3.3 says so in one paragraph and no more, and question 10 is closed.
- 2026-12-22, later: how the world works moves to `docs/design/world-rules.md`. Section 1's shift, craft, gravity and time
  rate, section 3.1's strata and lagging strata, and question 8 of section 4 become one-line pointers there. No sentence
  the demo shows changes.
- 2026-12-22, later still: section 4 gains question 11, how the demo's minutes stand for home's hours, measured on the
  recorded checkpoints, with three ways and none chosen, left to the story's writer.
- 2026-12-23: the evidence bot hides on the ceiling, as one more of the corridor's lights, and not in the pillar's shadow (the
  owner, on issue #95). Beat 7's drawing is the recording seen from there; `corridor.svg` is redrawn with the bot. No
  sentence the demo shows changed with it: the two briefings' new words are in
  `docs/superpowers/specs/2026-12-17-evidence-drone-design.md`, Decision 9, and arrive with the demo's change.
- 2026-12-23, later: they have arrived. Beat 6 asks for the camera, and the watch's briefing ends *The bot will hang there as
  one more ceiling light from 01:59 to 02:29.* The mission animation now shows beat 7's door: she opens it, wedges it with her mop
  and pushes her cart through. Beat 7's drawing looks west from the bot's place, so Varn's lab is behind it and
  not in the picture.
- 2026-12-24: the Rift's field is grown from a seed and nobody waits at a rock, so DIRECTIVE 8's briefing and section 3.6's
  payoff are told again: two miners split a small rock and go home nearly empty. Its steps and what ticks them do not change.
- 2026-12-24, later: beat 7's drawing is redrawn, because nobody could tell that its cleaner was a woman, or a cleaner. The owner
  chose the moment out of three: she is already pushing her cart through the door, with the mop standing clear of her feet. No
  sentence the demo shows changes. The drawing is made from a small 3D scene, kept in `docs/art/corridor-scene/`.
- 2026-12-24, later still: the demo gains beat 9, in which the player teaches the miners to leave small rocks and the next trip is
  quicker, so Mara's reply is beat 10. The first mining briefing says why a trip is a drawing. The campaign's lesson after the
  reply is DIRECTIVE 9, and its briefing starts from miners that already leave the small rocks
  (`docs/superpowers/specs/2026-12-24-demo-teaches-the-miners-design.md`).
- 2026-12-25: beat 6's briefing loses the gripper. A bot is built from a bare frame now, so it comes with nothing in its tool
  socket (`docs/superpowers/specs/2026-12-25-bot-equipment-and-robotics-design.md`, Decision 12).
- 2026-12-27: beat 9's briefing stops naming the fault and asks the player to play the trip again and to try the change on
  the same rocks, and its checklist gains two suggested steps with a hint each
  (`docs/superpowers/specs/2026-12-27-demo-shows-why-and-tries-it-design.md`, Decisions 2 and 4).
- 2026-12-29: section 3.6's Recon becomes a scan the vessel's computer runs from aboard, and no longer waits for the AI's upgrade. The
  campaign gains DIRECTIVES 10 and 11 after DIRECTIVE 9: the scan, and the first fight at the ship wreck it finds. Scavenging is an item of its
  own. The publisher's demo still ends on the reply, and no sentence of it changes.
- 2026-12-30: the demo flies two fights. A miner and a fighter are aboard from the start, so the directive that assembled an extraction bot goes; beats 7, 8 and 9
  are the wait, the ship wreck and the program that made them run, and the miners' lesson moves behind Mara's reply, into section 3.6, as DIRECTIVE 10. The words of
  DIRECTIVES 10 and 11 of 2026-12-29 are told again there (`docs/superpowers/specs/2026-12-30-pgc-demo-fights-design.md`, Decisions 2, 7 and 8).
- 2026-12-31: section 1 gains what the owner settled while a pitch for PGC was being worded: the lagging strata show what led to
  the murder and not only its night, nothing closes and a moment only moves further behind, and Ilan can neither go home (arrest)
  nor into a lagging stratum (the pull of his other version). The rules are in World Rules §2.4, §4.3 and §6, and question 8 of
  section 4 is answered in part. No sentence the demo shows changes.
