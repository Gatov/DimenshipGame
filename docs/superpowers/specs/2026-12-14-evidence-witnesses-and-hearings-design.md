# Evidence, witnesses and hearings — Design

Date: 2026-12-14

Status: Draft, for the project owner. Nothing in `src/`, `dimenship/` or the demo is changed by it.

## Goal

Say what the player deduces in the investigation, and how the game checks it. The design review
(`docs/reviews/2026-11-09-game-design-review.md`, issue 7) found that every quest so far is a
capability gate and that the Case Board had no mechanic. This design gives it one. It is built from
the owner's older vision document and the owner's decisions in the conversation of 2026-12-14.

## Source material

- The owner's `vision 0.3.md` (kept outside the repository, on the owner's machine). It predates
  GDD v0.8: its platform (Android) and time model (close the app, resolve on return) were replaced
  by the GDD's PC and operational time and are not taken here. Its story half is taken: §3 (strata
  displaced in time, and information from a diverged stratum being a lead, not proof), §4 (records
  can be forged, human memory cannot), §9 (fragment, lead, witness, question, verification) and §10
  (the ship AI as an assistant that costs time).
- The conversation of 2026-12-14, where the owner:
  - judged the write-once archives of `Story v0.1.md` §3 implausible for our era;
  - proposed that the real mission explores the time just after the murder, to find who else is on
    the fabricated CCTV and could contradict it, which for the lawyer is proof of foul play;
  - set trust by how far a stratum lags home in time (a day is reliable, a month is not), with
    several neighbouring strata sampled and agreement giving confidence (P >= 0.98);
  - said that one contradiction drops one exhibit, so some missions discredit exhibits to win an
    adjournment to the next hearing and others look for the real culprit.
- The owner's second round of answers, the same day, on the draft's open questions:
  - no hearing is lost; the case is simply not complete until the lawyer has verified the player's
    claims with witnesses;
  - the lawyer works in the main stratum, so there is always a lag between submitting a lead and
    her reply, which confirms or rejects it and brings the next mission;
  - a lead is in most cases a person's name, but is not limited to one;
  - a mission can fail to find a lead (poor equipment, a poor program); the player retries, time
    has passed, and the lead's trust slips a little, which adds pressure and rarely changes anything;
  - a truly wrong lead is scripted, and means the next mission probes something else; rejections
    give pseudo-non-linear branches, and parallel branches come later, neither in the demo;
  - sampling several strata is for much later, because it needs substantial resources: noted, not
    decided; at first one sample is enough, because the crime is fresh.
- `docs/Story v0.1.md`, whose §3 is redrafted to match in the same change.
- The review's P6: a mission is a pure function of site, loadout and program. Randomness may decide
  what a site *is*; it never decides how one visit goes.

## Decisions

### 1. Records can be forged; memory cannot

In the Native Strata every record (video, logs, access records, registry entries) can be replaced
or poisoned by someone with the access and the tools. The one evidence that cannot be rewritten
after the fact is what a person saw. People lie, forget and can be leaned on, but their memory is
not a file.

So the case is broken by **people**, not by finding a better record. The forged evidence is the
target, and a witness is the tool.

**Rejected: write-once archives** (`Story v0.1.md` §3.1 as first drafted). An archive nobody can
edit is a record the antagonist could not forge, which makes the game "find the true file". The
owner judged it implausible, and it leaves the player nothing to deduce beyond where to look.

### 2. The past is observed in strata that lag home

Near the Native Strata lie strata that are almost copies of it, displaced in time: one runs a day
behind, another a week, another a month. In a lagging stratum the night of the murder is still
happening, or has only just happened. A bot sent there can watch it.

What a bot sees there is **not evidence**. It comes from a world that is not home and has drifted
from it, and the Arbiter will not admit it. It is a **lead**: who was where, at what minute,
seen from outside the forged records.

### 3. The ladder: fragment, lead, verification

| Step | What it is | Where it comes from |
| :--- | :--- | :--- |
| **Fragment** | One observation from one stratum: who walked a corridor at 02:14, what a badge read. | A mission. |
| **Lead** | A claim about home, built from fragments, submitted to the lawyer. In most cases the name of a person who can contradict a forged exhibit, but not limited to one (other kinds are to be designed). | The player, from fragments. |
| **Verification** | The lawyer, at home, puts the lead to the witness. Her reply confirms or rejects it and brings the next mission. | The lawyer, after a lag (Decision 8). |

The player's deduction is the **lead**: who, out of what the bots saw, can break which exhibit. The
game checks it by the lawyer's verification.

**A lead is never a guess** (the owner, 2026-12-14). The player submits a lead only once a mission
has made it certain, because the lawyer's goodwill is the last thing the player wants to spend. So
there is no list of names to pick from: the deduction is in getting the mission right, and the
submission confirms what it found. Neither kind of failure ends the game, as GDD §3
requires (Decision 9).

The first draft had a **question** step between witness and verification, a prompt the player
prepared pointing one contradiction at one witness. The owner's answers put the work of asking with
the lawyer, so the player submits the lead and she does the rest. Whether the player ever prepares
questions (the final hearing of `Story v0.1.md` §3.4 act 4 has Ilan ask them himself) is left open.

**The first case is the CCTV clip.** Whoever forged it edited Ilan into real footage, so the other
people in it were really there: a night cleaner, a courier, a guard on rounds. The registry cannot
be trusted to say who they are. A lagging stratum can. The cleaner who walked that corridor alone
at 02:14 remembers that nobody else was in it, and the clip falls.

**The lawyer asks an open question, and the forgery's detail gives her one** (2026-12-22, from the physics and story
review). A lead that says "she was alone" invites a leading question ("was anyone with you?"), and an answer to a
leading question is weak. So the forged clip carries one interaction the recording contradicts: Ilan holds the
stairwell door for the cleaner's cart, where the recording shows her wedging it open with her mop. The lawyer asks how
she got her cart through, and the witness's own answer matches the recording without being led to it. The prosecution
already knows her name from the clip; nobody asked her, because the Arbiter reads records. Later cases can still turn on
finding an unknown witness. The words are in `Story v0.1.md` §2, beats 5, 7 and 9.

### 4. Trust comes from sampling neighbouring strata (noted for later, not decided)

**The owner's ruling:** sampling is for much later in the campaign, because it needs substantial
resources. At the start **one sample is enough**: the crime is fresh, the nearest strata lag by
little, and their data is trustworthy. As the campaign goes on, days pass in the main stratum (and
probably months in the refuge), the strata that still show the murder night lag further, and a
follow-up mission may need a few samples. What follows is kept as the direction, and **nothing in
this section is to be built or tuned yet.**

- **Lag sets the drift.** The further a stratum lags, the likelier any one of its facts has
  drifted from home. A day behind is nearly always right; a month behind often is not.
- **Each stratum's version of the night is fixed when the stratum is generated.** Whether a given
  fact agrees with home in a given stratum is decided once (authored, or drawn from
  `WorldState.Random`'s stream when the stratum is created) and never per visit.
- **Sampling is several strata, not several visits.** "Almost the same mission" means the same task
  sent to neighbouring strata. A second visit to the same stratum returns the same fragment and
  adds no trust. This is what stops sampling from being a grind of repeats, and it keeps P6.
- **Agreement gives confidence.** Three of three agreeing at short lags is a corroborated lead.
  The owner's bar is a trust of 0.98. The kernel would hold it in permille (980), as every ratio.
- **A disagreement is a choice.** When one stratum says something else, the player can:
  - run a **multi-sample** mission: dozens of strata at once, which costs bots, energy and time;
  - pay for **brute force**: a closer lag, which costs much more stabilisation energy;
  - **research** something that cuts the drift (better sensors, a finer reading of lag).

  Each spends a different resource, which is what makes the choice worth making.
- A stratum that disagrees is not only noise. Sometimes it is a place where history went
  differently, and that can be a lead of its own later in the campaign.

**Sketch of the arithmetic, to be tuned, not decided:** a stratum at lag *L* reports a fact
correctly with reliability *r(L)* permille, falling with *L*. Agreeing reports combine as
`1000 - (1000 - r1) * (1000 - r2) / 1000` and so on (90% and 80% make 98%). A disagreement holds
the lead below the corroborated band until a majority of a larger sample, or research, settles it.
The player sees bands (*rumour*, *lead*, *corroborated*) with the number beneath.

### 5. Lag is also energy (with Decision 4, for later)

Vision 0.3 §3: the nearer a stratum is to home, the harder matter is pulled back toward it,
and the more stabilisation costs. A short lag is reliable and expensive; a long lag is cheap and
blurred. `strata.json` already carries an `energyCost` that nothing reads. This is what it is for,
and it pairs with the review's P3 (stabilisation burns fuel): choosing which strata to sample
becomes an energy budget, and energy finally binds (review issue 6).

### 6. No hearing is lost

**The owner's ruling:** the player never loses a hearing. The case is not complete until the
lawyer has verified enough of the player's claims with witnesses, and until then it goes on.

The first draft made hearings deadlines that each ended an act, the Arbiter's confidence of guilt
falling with each exhibit verified as forged, and every mission a choice between a *discredit* track
(win the next adjournment) and a *culprit* track (find who built the frame). The two tracks and the
Arbiter judging by probability can stay as fiction, and `Story v0.1.md` §3.4 still adjourns the case
at dawn. What is gone is the deadline as a way to fail. The pressure comes instead from the lawyer's
lag (Decision 8) and from a lead's trust slipping while a mission is retried (Decision 9).

### 7. The ship AI analyses, and that costs time

Lyra can turn fragments into a lead, or suggest where to look next, when the player cannot see it.
It costs **simulated** time on the refuge clock, in which the lead's trust slips as it does while a
mission is retried (Decision 9), never the player's real time (the vision's real-time delay belonged to its mobile design). Asking is never a
failure. It is a trade of time for clarity, and a hint system inside the fiction.

### 8. The lawyer's loop: submit, wait, reply

The lawyer works in the main stratum, so every lead the player submits takes time to come back.
The loop is:

1. The lawyer's request is a mission (the demo's lawyer beat is the first).
2. The player sends bots; a mission returns fragments, or fails to (Decision 9).
3. The player submits a lead from the fragments.
4. A lag passes while the lawyer puts it to the witness at home.
5. Her reply confirms the lead, or rejects it, and in either case brings the next mission.

The lag is what makes time matter, where the first draft used hearings. **The wait is a push toward
planning** (the owner, 2026-12-14): the lawyer's next request is unknown until her reply, so the
player spends the wait developing the base (resources, bots) for when the need arises, working with
unknowns. Her reply never waits for the player. A player who is not ready for her next request loses
a few minutes of home time getting ready, which slips the next lead's trust a little (Decision 9): a
small price at the start, and pressure rather than a penalty. A confirmation drops an
exhibit; a rejection is a detour, never a loss.

**Branches.** Rejections are scripted, which gives the case pseudo-non-linear branches. Later the
lawyer may have several leads in work at once, which gives parallel branches. **Neither is in the
demo**, which keeps one mission, one lead and one reply.

### 9. Two kinds of failure, neither terminal

- **A mission that finds no lead.** Poor equipment, or a program that is too far from right, and
  the bot comes back without the fragment. The player fixes it and retries, as the demo's debrief
  already teaches. Time has passed, and the lead's trust slips a little: in most cases this changes
  nothing and only adds pressure. The slip is read from elapsed time, never rolled per retry (the
  review's P6).
- **A truly wrong lead.** This is scripted, not a judgement the game makes on the player's
  evidence. The lawyer's reply sends the next mission to probe something else. The owner's
  example: a mission watched a corridor, and in the nearest stratum someone was there, but at home
  that person stayed in the room, so the next mission watches another spot, from a window, to see
  whether someone else was there.

## What this changes elsewhere, and what it does not

- **`Story v0.1.md` §3** is redrafted in the same change: lagging strata replace the write-once
  archives, and the acts follow the hearings.
- **The demo is not changed.** Its site is the Native Strata Archive and its fragment is the archive's
  original door log, which belong to the old draft. §2 of the story proposes a new beat 8 sentence.
  Moving the demo to this design (the site becoming a stratum a day behind home, the bot recording
  rather than taking a sample, the fragment becoming a witness) is the owner's call, and it would
  touch `PublisherDemo.cs`, `strata.json`, the Mission domain's blocks and the checkpoints.
- **The demo's loop is already the first turn of Decision 8.** The lawyer asks, the player sends a
  bot and retries on a failure, and the evidence plate is the reply. Story lock step C opens
  Investigation as the lawyer's plate is acknowledged, which fits the lawyer's request being a
  mission. What the demo lacks is a lead submitted by the player and a lag before the reply.
- **No kernel work is proposed yet.** Fragments as discrete items, analysis as a schematic and
  sampling as a mission over several sites all fit the existing kernel (review P7), but the paper
  prototype comes first.

## Open

The first draft's six open questions, after the owner's answers:

- **What a lost hearing does:** answered. None is lost (Decision 6).
- **What the player asserts on the Case Board:** answered in part. The player submits a lead, in most
  cases a person's name (Decision 3); its other kinds are still to be designed.

Still open:

1. **The lag.** What sets how long the lawyer takes to reply (fixed per lead, or longer for some),
   in simulated time, and what the player does meanwhile. The wait means something only if there is
   useful work during it: mining, building, preparing the next crew.
2. **The trust slip.** How fast a lead's trust falls while a mission is retried, and whether it ever
   matters (a floor below which the lawyer will not act on it, or only a reading that adds pressure).
3. **Other kinds of lead** besides a person's name.
4. **Whether the player prepares questions** at the final hearing (Decision 3), or the lawyer does
   them all.
5. **How many exhibits the frame has**, and how many must fall before the case can be won.
6. **Whether the antagonist has an AI advisor** (the vision's version), or is Hask and Marlow alone
   (the story draft).
7. **Sampling and its energy** (Decisions 4 and 5): the reliability curve *r(L)*, the lags a
   campaign offers, and when in the campaign it starts. For later, by the owner's ruling.
8. **The next step is a paper case** (review P7): the CCTV clip, three people in it, one stratum,
   one lead submitted, one reply. Play it with someone who has not seen it. Sampling's version (five
   strata, one disagreement) waits for Decision 4.
