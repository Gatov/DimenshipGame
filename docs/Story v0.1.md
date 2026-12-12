# Dimenship — Story v0.1

The one place the story is written down. The owner writes the story; this document collects what
is already settled, names what is not, and holds the words the demo shows.

**Status:** started 2026-12-12. Only the premise and the opening are settled.

**Where the story was before this document** (each one still says what it says; this document
does not replace them):

- `docs/Game Design v0.9.md`, §1 High Concept and the *Campaign Frame* row: the premise.
- `docs/superpowers/specs/2026-12-11-publisher-demo-design.md`, Decision 1 *The arc*: the demo's
  story beats.
- `src/Dimenship.ShellModel/Demo/PublisherDemo.cs`: the sentences the demo shows, still
  `[PLACEHOLDER]`.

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

The demo's intro shows exactly this, and nothing later.

---

## 2. The demo's words

These are the six sentences the demo shows. The plate shows drawing *i* with sentence *i*.

The sentences are stored in `PublisherDemo.cs` (`Beats`). Once a line here is final, copy it
there and drop the `[PLACEHOLDER]` prefix. After a text change, re-record the demo checkpoints:

```
dotnet run --project tools/Dimenship.DemoCheckpoints -- dimenship/content dimenship/demo/checkpoints
```

### Beat 0 — the intro (four sentences, four drawings, about 0:45)

The drafts below are Claude's wording of the owner's opening above. They are for the owner to
rewrite, not shipped copy.

| # | Drawing today (`dimenship/assets/demo/`) | Draft sentence | Fits the opening? |
|---|---|---|---|
| 1 | `intro_1.svg`: the Dimenship's control room; he stands at the console while the AI's warning and countdown fill the screen and the alarm lamp flashes | *"I was fine-tuning the Dimenship when my AI broke in: a rival's engineer — someone I knew — was dead, and the evidence said I did it."* | **Yes.** Redrawn 2026-12-12; it was a courtroom. |
| 2 | `intro_2.svg`: a seam torn between worlds | *"It gave me minutes before they came for me."* | **Partly.** The seam is the flight. The countdown has no drawing yet. Sentences 2 and 3 could swap drawings, or the countdown could get its own. |
| 3 | `intro_3.svg`: the vessel adrift by a folded stratum | *"So I took the ship and ran to a stratum where time runs slow — slow enough to think."* | **Yes.** It is the slower-time stratum. |
| 4 | `intro_4.svg`: a craft lowering toward a site | *"I can't go back. But my machines can."* | **Yes.** It is the hook, and it leads into beat 1. |

If the intro needs five sentences (for example, the countdown as its own), it also needs a fifth
drawing. The plate steps through drawings and sentences in pairs.

### Beat 4 — the lawyer (one sentence, about 0:30)

Placeholder: *"A message arrives from the one person who still believes me."* The spec's intent
is a contact on the native strata: bring something real, or the case is dropped. Drawing:
`lawyer.svg`, a figure and not a likeness, because the face is the owner's to decide.

### Beat 8 — the evidence fragment (one sentence)

Placeholder: *"One sentence from the fragment the bot brought home."* The spec's intent is one
sentence that **contradicts the case**. Drawing: `evidence.svg`, a shard.

---

## 3. Open questions (the owner's to answer)

Answering 3.1 to 3.4 unblocks the demo's six sentences. The rest can wait for the campaign.

### 3.1 The opening, in detail

1. **The protagonist.** Name, age, and his place in his company: founder, lead engineer, or one
   of many.
2. **The local AI.** Does it have a name and a voice? Is it the same AI that flies the vessel and
   runs the schematic? Why does it know before anyone else? Is it trustworthy?
3. **The victim.** Who was the acquaintance, and what were they to him: friend, rival, former
   colleague?
4. **The evidence.** The GDD says fabricated physical evidence, manipulated records and an
   administrative AI's judgement. Which of these does he learn about in the intro?
5. **The capture.** Who is coming in those few minutes: police, a corporate security force, the
   administrative AI's enforcement?

### 3.2 The world

6. **Slower-time strata.** Time runs at different rates on different strata. Is that a rule of the
   whole world, and is it known to everyone or only to the Dimenship companies? It could be what
   justifies the game's operational time (planning at leisure while the native strata barely
   move), but that link is a design choice and not yet made.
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
    strata?
13. **The fragment.** What does the first piece of evidence show, and which part of the case does
    it contradict?

---

## 4. Revision notes

- v0.1 (2026-12-12): the document is started. It collects the premise from the GDD and the demo's
  beats from the demo spec, and records the owner's opening. It drafts the four intro sentences
  from that opening and flags `intro_1.svg` (the courtroom) as not fitting it. The same day
  `intro_1.svg` is redrawn as the Dimenship's control room.
