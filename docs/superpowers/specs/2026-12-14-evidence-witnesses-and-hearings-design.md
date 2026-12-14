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

### 3. The ladder: fragment, lead, witness, question, verification

| Step | What it is | Where it comes from |
| :--- | :--- | :--- |
| **Fragment** | One observation from one stratum: who walked a corridor at 02:14, what a badge read. | A mission. |
| **Lead** | A claim about home, built from fragments that agree, with a trust level. | The player, from fragments (with analysis, below). |
| **Witness** | A person at home whose memory can contradict a forged exhibit. | A lead that names a person. |
| **Question** | A prepared prompt pointing one contradiction at one witness. | The player. |
| **Verification** | The witness's answer, at home. It drops the exhibit, or it does not. | Mara asks, at a cost, or the final hearing. |

The player's deduction is the **question**: which witness, which moment of which exhibit. The game
checks it by verification. A wrong question costs time and goodwill and never ends the game, as
GDD §3 requires of failure.

**The first case is the CCTV clip.** Whoever forged it edited Ilan into real footage, so the other
people in it were really there: a night cleaner, a courier, a guard on rounds. The registry cannot
be trusted to say who they are. A lagging stratum can. The cleaner who walked that corridor alone
at 02:14 remembers that nobody else was in it, and the clip falls.

### 4. Trust comes from sampling neighbouring strata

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

### 5. Lag is also energy

Vision 0.3 §3: the nearer a stratum is to home, the harder matter is pulled back toward it,
and the more stabilisation costs. A short lag is reliable and expensive; a long lag is cheap and
blurred. `strata.json` already carries an `energyCost` that nothing reads. This is what it is for,
and it pairs with the review's P3 (stabilisation burns fuel): choosing which strata to sample
becomes an energy budget, and energy finally binds (review issue 6).

### 6. Hearings are the clock

The Arbiter judges by probability, so the case has a confidence of guilt. Each exhibit verified as
forged lowers it. Below a threshold the Arbiter cannot close the case and must set another hearing.

- **Hearings are deadlines.** Each one ends an act. The dawn in the demo (`Story v0.1.md` §2,
  beat 4) is the first. This is what makes time matter (review issue 5): a minute at home is a day
  in the refuge, but the next hearing is coming either way.
- **Missions have two tracks.** *Discredit*: drop exhibits to win the next adjournment. *Culprit*:
  find who built the frame, which is what wins the case. Every mission the player sends is a choice
  between buying time and making progress.
- This holds up as fiction. A real defence that shows one exhibit was fabricated asks for time and
  challenges how every other exhibit was handled. A probabilistic judge makes the effect direct.

### 7. The ship AI analyses, and that costs time

Lyra can turn fragments into a lead, or suggest the next stratum to sample, when the player cannot
see it. It costs **simulated** time on the refuge clock that runs toward the next hearing, never the
player's real time (the vision's real-time delay belonged to its mobile design). Asking is never a
failure. It is a trade of time for clarity, and a hint system inside the fiction.

## What this changes elsewhere, and what it does not

- **`Story v0.1.md` §3** is redrafted in the same change: lagging strata replace the write-once
  archives, and the acts follow the hearings.
- **The demo is not changed.** Its site is the Native Strata Archive and its fragment is the archive's
  original door log, which belong to the old draft. §2 of the story proposes a new beat 8 sentence.
  Moving the demo to this design (the site becoming a stratum a day behind home, the bot recording
  rather than taking a sample, the fragment becoming a witness) is the owner's call, and it would
  touch `PublisherDemo.cs`, `strata.json`, the Mission domain's blocks and the checkpoints.
- **No kernel work is proposed yet.** Fragments as discrete items, analysis as a schematic and
  sampling as a mission over several sites all fit the existing kernel (review P7), but the paper
  prototype comes first.

## Open

1. **What a lost hearing does.** If the Arbiter's confidence stays above the threshold at a
   hearing, what happens? A worse position (fewer exhibits left to attack, a shorter time to the
   next hearing) keeps failure non-terminal.
2. **How many exhibits the frame has**, and how many must fall before the culprit track can win.
3. **What the player asserts on the Case Board** before a question can be prepared: linking a
   fragment to an exhibit by hand, or the game offering the link once trust is high enough.
4. **The reliability curve** *r(L)*, and the lags a campaign offers.
5. **Whether the antagonist has an AI advisor** (the vision's version), or is Hask and Marlow alone
   (the story draft).
6. **The next step is a paper case** (review P7): the CCTV clip, three people in it, five strata at
   different lags, one disagreement. Play it with someone who has not seen it.
