# Dimenship — Story v0.1

The one place the story is written down. The owner writes the story; this document collects what
is already settled, names what is not, and holds the words the demo shows.

**Status:** started 2026-12-12. Only the premise and the opening are settled.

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
- **Where he is when it starts.** He is fine-tuning his own Dimenship.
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

The demo's intro shows the opening and the shift, and nothing later.

---

## 2. The demo's words

These are the six sentences the demo shows. The plate shows drawing *i* with sentence *i*.

The sentences are copied into `PublisherDemo.cs` (`Beats`), and a change starts here and is
copied there. `EveryStoryPlate_SaysSomething_AndNoPlaceholderShips` fails the build if a
placeholder comes back. The checkpoints do not hold the text, so a change to it needs no
re-recording.

The words are Claude's, written on 2026-12-12 at the owner's request from the opening above. The
owner may rewrite any of them. **Claude's inventions** in them, each the owner's to change:
the victim's name (Elias Varn) and that he was once a friend; the lawyer's name (Mara Quell);
the four minutes; the time rate (a minute at home lasts a day in the refuge stratum); the case
closing "at dawn, home time"; and the fragment being a forged door log.

### Beat 0 — the intro (four sentences, four drawings, about 0:45)

| # | Drawing (`dimenship/assets/demo/`) | Sentence |
|---|---|---|
| 1 | `intro_1.svg`: the Dimenship's control room; he stands at the console while the AI's warning and countdown fill the screen and the alarm lamp flashes | *I was tuning the Dimenship when my AI cut in: Elias Varn was dead — a rival's engineer, once a friend — and every record said I killed him.* |
| 2 | `intro_2.svg`: outside the lab at night, enforcement drones closing on the hangar dome, their beams converging, the countdown 3:59 in a heads-up frame | *Enforcement was already on its way. It gave me four minutes.* |
| 3 | `intro_3.svg`: the ring lifting off its cradle face-on, the world folding round it in ripples, a seam opening behind it | *I had one way out. I shifted — out of the world, into the void of a distant stratum where time runs slow, and every minute at home lasts a day.* |
| 4 | `intro_4.svg`: the ring in the void, the shift's ripples settling, shards barely falling; its craft leaving for the strata hanging far off | *Here I can think. I can plan. I can't go back — but my machines can.* |

### Beat 4 — the lawyer (one sentence, about 0:30)

*A message, stretched thin across the strata, from Mara Quell, my lawyer: "They close the case at
dawn, home time. Bring me something real."* Drawing: `lawyer.svg`, a figure and not a likeness,
because the face is the owner's to decide.

At a minute to a day, a dawn some hours off at home is months in the refuge stratum: a deadline
the player feels, and long enough to build, send and fail.

### Beat 8 — the evidence fragment (one sentence)

*The archive kept the original: the door log that put me in Varn's lab was written three hours
after he died.* Drawing: `evidence.svg`, a shard. It contradicts the case the way the spec asks:
the record that convicts him is shown to be made after the fact.

---

## 3. Open questions (the owner's to answer)

The demo's sentences answer some of these provisionally (marked **Demo:**); each answer is
Claude's invention until the owner confirms or replaces it. The rest wait for the campaign.

### 3.1 The opening, in detail

1. **The protagonist.** Name, age, and his place in his company: founder, lead engineer, or one
   of many.
2. **The local AI.** Does it have a name and a voice? Is it the same AI that flies the vessel and
   runs the schematic? Why does it know before anyone else? Is it trustworthy?
3. **The victim.** Who was the acquaintance, and what were they to him: friend, rival, former
   colleague? **Demo:** Elias Varn, a rival company's engineer, once a friend.
4. **The evidence.** The GDD says fabricated physical evidence, manipulated records and an
   administrative AI's judgement. Which of these does he learn about in the intro? **Demo:**
   records ("every record said I killed him"), and a forged door log is the first to fall.
5. **The capture.** Who is coming in those few minutes: police, a corporate security force, the
   administrative AI's enforcement? **Demo:** "Enforcement", with drones, left unnamed beyond
   that.

### 3.2 The world

6. **Slower-time strata.** Time runs at different rates on different strata. Is that a rule of the
   whole world, and is it known to everyone or only to the Dimenship companies? It could be what
   justifies the game's operational time (planning at leisure while the native strata barely
   move), but that link is a design choice and not yet made. **Demo:** the refuge stratum runs a
   day to each minute at home.
7. **The race.** Why do dozens of companies want a vessel that reaches the strata? What is the
   prize, and who funds it?
8. **The Native Strata.** Is it simply the home world? What does returning to it mean at the
   end: a trial, an exposure?

### 3.3 The frame

9. **Who framed him, and why.** Was it a competitor, his own company, the administrative AI, or
   someone who wanted his Dimenship?
10. **Why him.** Was he chosen because of the vessel, or because of something he knows?
11. **What really happened to the victim**, and what the truth looks like once it is
    reconstructed.

### 3.4 The people the demo shows

12. **The lawyer.** Who are they? Why do they still believe him? How do they reach him across
    strata? **Demo:** Mara Quell; her message arrives "stretched thin across the strata".
13. **The fragment.** What does the first piece of evidence show, and which part of the case does
    it contradict? **Demo:** the archive's original shows the door log that placed him in Varn's
    lab was written three hours after Varn died.

---

## 4. Revision notes

- v0.1 (2026-12-12): the document is started. It collects the premise from the GDD and the demo's
  beats from the demo spec, and records the owner's opening. It drafts the four intro sentences
  from that opening and flags `intro_1.svg` (the courtroom) as not fitting it. The same day
  `intro_1.svg` is redrawn as the Dimenship's control room. Then, at the owner's request, the six
  sentences are written and ship in place of the placeholders; the owner settles that the
  Dimenship is a ring vessel that shifts and never lands, and `intro_2` to `intro_4` are redrawn
  to the story (the owner chose from two sketches each).
