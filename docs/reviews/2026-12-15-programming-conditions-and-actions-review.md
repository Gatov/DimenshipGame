# Programming — General Conditions and Actions

Date: 2026-12-15
Status: Recommendations for the project owner. Nothing in `src/`, `dimenship/` or the other
documents is changed by it. The owner's answers to all nine open questions are recorded in *The
owner's answers* near the end; the proposals above that section are as first written.
Perspective: game designer, with the kernel's determinism contract in hand

## Goal

The owner's brief, 2026-12-14:

> We shouldn't use conditions like "stay away from patrol", that is just a direct way to satisfy a
> specific situation. I think we should rather do something like "If hostile detected at distance
> < X then switch static camouflage module on for 10 seconds" (a module that hides the bot while
> it doesn't do any active actions past scanning), or "If nearest target has > 1 locks of our bots
> then target it" for battle focus fire, or "If nearest target has > 1 locks of our bots then
> exclude that target for x seconds" for miners.

This review does three things with it:

1. lists every condition and action the documents, the Programs mock and the content name today,
   and marks the ones that are situation-specific in the way the brief objects to;
2. proposes a general vocabulary, shows the brief's three examples and every marked block
   re-expressed in it, and adds examples for other roles;
3. says what each proposal costs: what the kernel would have to simulate, what the player has to
   learn, and where a general rule is exploitable or degenerate.

It ends with a recommendation and the questions only the owner can answer.

**A word on vocabulary before anything else.** The brief says *module*. In this repository
`module` is the shipped bulk commodity (*Robot Module*, `assemble_modules`), and the thing a bot
carries in a socket is a **fitting** (`2026-08-21-bot-composition-design.md`, *A vocabulary
decision*). This document therefore writes *Static Camouflage fitting* where the brief says
*static camouflage module*, and means the same thing. A fitting sits in a **socket**; `slot` is a
facility position on the schematic and is not used here for anything else.

## Source material

- **Read in full:** `docs/Dimenship Programming v0.1.md`;
  `docs/superpowers/specs/2026-08-11-programming-view-design.md` (the editor and runtime spec);
  `docs/superpowers/specs/2026-08-21-bot-composition-design.md`;
  `docs/Dimenship Mission Visualization Proposal.md`; the Programs mock's vocabulary, library and
  model (`dimenship/scripts/ui/focus/programs/ProgramVocabulary.cs`, `ProgramLibrary.cs`,
  `ProgramModel.cs`); the neutral mission program and its stand-in resolver
  (`src/Dimenship.ShellModel/Demo/MissionProgram.cs`, `CorridorWatch.cs`); and the nested notes for
  the kernel, the content pipeline, the shell models and the Programs mock.
- **Read in the parts that carry decisions:** `docs/Game Design v0.9.md` (§1, §3, §4, §5.10, §7,
  §10, the glossary); `docs/reviews/2026-11-09-game-design-review.md` (issues 4 and 10, proposals
  P5 and P6); `2026-12-11-publisher-demo-design.md` (Decision 8, the throwaway table, *Left to the
  builder*); `2026-12-14-demo-watches-the-night-again-design.md` (Decision 4);
  `2026-12-14-evidence-witnesses-and-hearings-design.md` (Decision 9); `docs/Story v0.1.md` (the
  act outline).
- **Checked against the code and content:** `catalog/strata.json`, `catalog/programs.json`, the
  corridor scene's sidecar of places, `RngDomain`, `Robot`, the loadout mock's fitting list.

**The game was not run for this review**, and no replay was run. Everything below is read from
documents, content and code.

## Verdict

**The brief is right, and the objection is narrower and deeper than it first looks.**

Narrower: only the Mission domain is affected. The vessel-side vocabulary (seven conditions, five
actions) is already general. Each condition is *a reading, a comparison and a threshold*, and each
action is a command the player could have issued by hand. Nothing there names a situation.

Deeper: the Mission domain's two patrol blocks are not badly chosen words over a general system.
They are the only possible words over the system that exists, because **nothing at a mission site
is simulated today**. The kernel steps a mission through timed phases. The patrol is an authored
timeline in the shell. `Patrol In Range` holds exactly when the bot is at the corner and has not
yet waited, which is the puzzle's script and not a sensor. A general condition such as *hostile
within 40* needs a hostile with a position, a bot with a position, and a rule for detection, and
none of the three exists.

So the vocabulary cannot be generalised by renaming blocks. The brief's direction is a decision to
**simulate the site**, in a small and deterministic way, and three existing documents refuse
exactly that in writing (Finding 3). The refusals were reasonable when written. They need to be
withdrawn deliberately, not eroded by a block palette that quietly assumes distance and locks.

The recommendation, in one paragraph: adopt a one-sentence admission rule for blocks (Proposal 1),
one sentence shape for both domains (Proposal 2), and the smallest site model that makes the
brief's three examples true (Proposal 3): a one-dimensional track, authored contacts, detection by
range, locks, timed fitting activation, and bots that decide in bay order. Keep a mission a pure
function of site, loadout and program, so a site run is derived the way `SiteWork` is and a launch
preview becomes possible for the first time. Leave the publisher demo's mock as it is while it is
being rehearsed, and make the corridor the first test case of the real thing.

## Findings

### 1. The inventory

Every condition and action named anywhere today, by source. **G** is general (a reading or a
capability that would mean the same at a site or vessel not yet authored). **S** is
situation-specific in the brief's sense. **V** is vague: it names an intent with no instrument or
command behind it, so nobody can yet say which of the other two it is.

**The Programs mock, vessel domains** (`ProgramVocabulary`, mirroring the editor spec):

| Block | Kind | Verdict |
| :--- | :--- | :--- |
| Storage : Item Amount (storage, item, comparison, units) | condition | G |
| Storage : Fill Percent (storage, comparison, %) | condition | G |
| Vessel : Item Amount (item, comparison, units) | condition | G |
| Vessel : Item Trend (item, rising / steady / falling) | condition | G |
| Facility : Status (executor, status) | condition | G |
| Facility : Queue Length (executor, comparison, tasks) | condition | G |
| System : Energy Reserve (comparison, %) | condition | G |
| `ExecutorBlockedBy`, `TicksSinceRuleFired` (spec only, not in the mock) | condition | G |
| Produce, Transfer, Set Priority, Hold, Reserve | action | G |

**The Programs mock, Mission domain** (`ProgramVocabulary`, `MissionProgram`, `CorridorWatch`):

| Block | Kind | Verdict | Why |
| :--- | :--- | :--- | :--- |
| At Waypoint (waypoint) | condition | G, site-bound | A position reading. It names a place of one site, as a vessel condition names one facility. See Finding 4. |
| **Patrol In Range** (no operand) | condition | **S** | Names the scenario's actor. No distance, no threshold. True exactly when the script says so (`_at == Corner && !_waited`). |
| Holding Recording (no operand) | condition | S in form, G in substance | "Carrying the thing I came for" is general; a block per kind of thing is not. It was *Holding Sample* until the demo's story changed, and the block had to be renamed with it. |
| Move To (waypoint) | action | G, site-bound | |
| **Wait Until Clear**, worded *wait until the patrol is out of range* | action | **S** | Names the actor, and its end condition is the puzzle's answer. It is a condition and an action welded together, so neither half can be used for anything else. |
| Record | action | S in form, G in substance | "Use the fitting I carry on the objective" is general; a verb per fitting is not. |
| Return To Craft | action | G | |

**`docs/Dimenship Programming v0.1.md`, Example A (Evidence-Safe Investigator):**

| Term | Verdict | Why |
| :--- | :--- | :--- |
| `evidence_sample_secured == true` | G | A cargo reading. |
| `signal_integrity < 45%` | V | A reading with a threshold, which is the right shape, of a system (a link to the vessel) nothing describes. |
| `hostile_detected == true` | G, but thin | A detection reading with no distance, no count and no selector. It cannot tell a patrol at the far end from one beside the bot. |
| `storage_capacity > 80%` | G | The bot's own cargo fill. |
| `return_to_dock` | G | |
| `retreat_to_safe_distance` | V | The threshold is hidden inside the word *safe*. This is the general form of "stay away from patrol", missing only its number. |
| `continue passive scan` | V | Implies that scanning is a fitting with an on state, which is the brief's idea, unstated. |
| `prioritize case fragments over industrial salvage` | V | A target preference with no selector to express it. |

**The same document's vessel examples (D to G):** `Storage.X < 300`, `FactoryBeta.blocked_reason
== …`, `Storage.TotalUsage > 90%`, `ReactorFuel < 200` are G and are what the editor spec built
from. `restore balanced_refining`, `prefer fuel conversion from overflow_materials`,
`pause low_priority_mining_launches`, `resume paused_missions`, `request
refinery_support_program`, `restore previous queue` and `convert most_abundant_refined_material`
are V: each is a named behaviour bundle, and the editor spec already declined to build them
(Example D is re-expressed there with `Produce`, `SetPriority`, `Reserve` and `Hold`). They also
speak the refinery vocabulary GDD v0.9 withdrew, which the game design review recorded.

**Other documents:** the Mission Visualization Proposal's log (`SEARCH -> DEFENSIVE`,
`Contact detected`, `Evidence secured`) and event list (`ContactDetected`, `WeaponFired`,
`ProgramBranchChanged`) are general and assume contacts, weapons and named program branches.
Programming v0.1 §4.1 lists what doctrine should decide ("retreat threshold, scan priority,
resource selection … when to suppress, avoid, retreat, shield, or continue objective") as intents,
with no blocks. `catalog/programs.json` is empty and required to be.

**The count:** of the twenty-one blocks that exist in the mock or the spec, two are
situation-specific outright, two more are situation-specific in form, and all four are in the
Mission domain. The brief's quoted example, "stay away from patrol", is not a block anywhere; the
blocks it describes are `Patrol In Range` and `Wait Until Clear`.

### 2. What is wrong with a situation-specific block

It is worth stating precisely, because "specific" is not itself the fault. `Facility : Status`
names one facility and is fine.

- **It names the answer, not an instrument.** The debrief's line is "Nothing in the program checks
  for the patrol". The lesson the player takes is *add the patrol card*. With an instrument the
  lesson would be *I walked into its sight range, and I had a way to be unseen*, which is a
  technique that works again elsewhere.
- **The vocabulary grows with the content.** One block per threat means the second site with a
  camera, a tripwire or a hostile crew needs new blocks, new art for them and new resolver code.
  With instruments, a new threat is a new contact in a site file.
- **Programs cannot travel.** Programming v0.1 makes found programs a reward category
  ("Evidence-Safe Retreat", "Hazard-Aware Survey"). A program built from `Patrol In Range` is loot
  for exactly one corridor.
- **There is nothing to tune.** No distance, no duration, no count. Risk tuning ("aggressive,
  cautious or evidence-safe variants", §4.3) needs a number to move.
- **The condition and the action are fused.** `Wait Until Clear` can only wait, and only for the
  patrol. Split into *hostile within X* and *hold position*, each half joins every other rule.

In fairness to the demo: its spec says this vocabulary "informs the real language; the mock itself
stays a mock", and that the resolver is thrown away (`2026-12-11-publisher-demo-design.md`, the
throwaway table). Nothing in the demo is a defect. The finding is about what must not be carried
from it into the language.

### 3. The gap underneath: no site, by three written decisions

The brief's examples read four things: a hostile's distance, how many of our bots have locked a
target, a fitting's on state, and elapsed seconds. Today:

- **The kernel has no site.** An expedition is four timed phases and an unloading. A bot is an
  item of the bot tier; "no `Robot` is created. What happens at the site … is authored outside the
  kernel" (kernel notes, *Bots are items until robots are designed*). `hazardPermille` is unread
  on purpose.
- **`2026-08-21-bot-composition-design.md`, *What this deliberately does not add*:** "No tactical
  statistics. No range, accuracy, cooldown or facing … the simulation resolves missions rather
  than fights." And: "No per-tick field energy model."
- **`Dimenship Mission Visualization Proposal.md` §4:** "The game does not simulate tactical
  coordinates, pathfinding, cover geometry, or player-directed movement. The visualization
  translates mission state into a readable staged scene."

A distance threshold is a tactical coordinate. A lock count is a tactical statistic. A fitting
that runs for ten seconds and then has to recover is a cooldown. The brief therefore overrules two
sentences of the bot composition spec and one of the visualization proposal. That is the owner's
to do, and this review thinks it is the right call (the alternative is Finding 2 for the life of
the project), but it should be done in those documents, in words, with the boundary redrawn rather
than removed. Proposal 3 says where the new boundary can sit so that most of what those refusals
protected stays protected: no pathfinding, no geometry, no facing, no accuracy rolls, no field
energy.

One decision is untouched and constrains everything below: **a mission is a pure function of
site, loadout and program** (game design review P6; evidence spec Decision 9; the kernel leaves
`Mission.RngStream` at 0). A general vocabulary must not buy its generality with dice.

### 4. A smaller, related finding: programs name instances

`At Waypoint: Corridor Corner` binds a program to one site. `Facility : Status: Matter Reactor
Alpha` binds one to one vessel. Neither is situation-specific in the brief's sense, but both fail
the same practical test: the program cannot be found as loot, shared, or kept across a layout
change. The fix is the same instrument the brief reaches for in the field, a **selector**
("nearest cover", "any factory", "the facility with the longest queue"), and it is one reason to
give both domains one grammar (Proposal 2).

## Proposals

### 1. An admission rule for blocks

> **A condition reads an instrument. An action operates a capability. Neither names an actor of
> the scenario, and neither names an outcome.**

Three checks a proposed block has to pass, in the order they are cheapest to apply:

1. **Would it mean something at a site, or on a vessel, that has not been authored yet?** `Patrol
   In Range` fails. *Hostile within 40* passes.
2. **Can the player see the reading without the program?** A reading the Mission Monitor or the
   telemetry already shows (a distance, a lock count, a cargo bar) can be reasoned about and
   debugged. A reading that exists only as the truth value of a block cannot.
3. **Does it say what happens when its subject is absent?** *Nearest hostile* with no hostile
   detected must have one defined answer (Proposal 2: the condition is false and the action does
   nothing, with a trace line), as a zero denominator already has in the editor spec.

And one consequence to hold content authors to: **content adds contacts, fittings and places. It
never adds a block.** The day a site needs a new block to be playable, the rule has been broken.

Rejected: *stances* (`set stance: cautious`) as primitives. A stance is a bundle of thresholds the
player cannot see, which is the V column of Finding 1 with a friendlier name. A stance is fine as
a **preset program** made of ordinary cards, which is what the one-way simplicity rule of
Programming v0.1 §2.1 already asks for.

### 2. One sentence shape

Every rule, in both domains, reads:

```text
IF  <subject> <reading> <comparison> <value>      (0 to N of these, joined by AND)
THEN <verb> <object> [FOR <duration>]
```

The editor spec's vessel conditions already have this shape with the subject fixed to one
instance. The proposal is to make the **subject** a first-class part of the sentence.

**Subjects.**

| Subject | Means |
| :--- | :--- |
| `SELF` | The bot running the program. |
| `CRAFT` | The craft at its station. |
| `TARGET` | The contact this bot currently holds a lock on, if any. |
| `<selector> <class>` | One contact chosen from those this bot has **detected**. |
| `COUNT <class>` | How many detected contacts of a class match, as a number. |
| a named place or instance | `Corridor Corner`, `Matter Reactor Alpha`. Allowed, and it binds the program to that site or vessel; the validator says so. |

Selectors: `NEAREST`, `FARTHEST`, `WEAKEST` (lowest integrity), `STRONGEST`, `MOST LOCKED`,
`LEAST LOCKED`, `ANY`. Classes are a short closed list owned by the kernel, not by a site:
`HOSTILE`, `NEUTRAL`, `RESOURCE`, `OBJECTIVE`, `COVER`, `CREW`. A site assigns each of its
contacts one class; it cannot invent a class, for the reason Proposal 1 gives.

A selector may carry a filter built from the same readings: `NEAREST RESOURCE with locks < 1`.
The filter is what keeps most rules to one condition.

**Readings.** All integers.

| On | Reading | Unit |
| :--- | :--- | :--- |
| a contact | `distance` (from this bot) | site units |
| a contact | `locks` (crew bots other than this one holding a lock on it) | count |
| a contact | `integrity` | permille, shown as % |
| a contact | `targets me` / `targets crew` | 0 or 1 |
| a contact | `detected for` (ticks since first seen) | seconds |
| a resource contact | `remaining` | units |
| a resource contact | `yields <item>` | 0 or 1 |
| `SELF` | `integrity`, `cargo` (fill) | permille, shown as % |
| `SELF` | `holds <item>` | units |
| `SELF` | `hostile locks` (hostiles holding a lock on this bot) | count |
| `SELF` | `<fitting> is` on / off / recharging | state |
| `SELF` | `activity is` idle / moving / working / hidden | state |
| `SELF` | `distance to <place or CRAFT>` | site units |
| the mission | `time at site`, `time left` | seconds |
| a rule | `since fired` (the spec's `TicksSinceRuleFired`) | seconds |

`locks` counts **other** crew on purpose. If it counted the reader's own lock, a miner on a rock
alone would read 1 and a rule meant to say "somebody else is here" would need `> 1`, which reads
like a typo and behaves differently for the bot that holds the lock and the one that does not.

One tick is one simulated second (`Units`), so a duration is authored and shown in seconds and
stored in ticks, with no conversion to get wrong.

**Verbs.**

| Verb | Does | Channel |
| :--- | :--- | :--- |
| `TARGET <subject>` | Takes a lock on that contact, releasing any other. | target |
| `RELEASE` | Drops the lock. | target |
| `EXCLUDE <subject> FOR <duration>` | This bot's selectors skip that contact until the time runs out. | none (memory) |
| `USE <fitting> ON TARGET` | Works the target with a hardpoint or systems fitting: mine, cut, record, scan, fire. Closes to the fitting's reach first. | hardpoint, movement |
| `SWITCH <fitting> ON [FOR <duration>]` / `OFF` | Runs a fitting that has an on state. | that fitting |
| `MOVE TOWARD <subject>` / `MOVE AWAY FROM <subject>` | One step per tick at the bot's speed while the rule holds. | movement |
| `HOLD POSITION [FOR <duration>]` | Stays put. | movement |
| `RETURN TO CRAFT` | Goes to the craft and boards. Ends this bot's part in the trip. | movement, target |

Eight verbs, and none of them names a fitting's effect. *Record*, *mine*, *shoot* and *hide* are
what particular fittings do when used or switched on, declared by the fitting in content. This is
bot composition's own rule, "loadout defines what a bot can do; doctrine decides when to use it",
made literal, and its §8 already supplies the failure mode: a rule that names a fitting the bot
does not carry blocks the launch with a named cause.

**How a bot evaluates its rules.** The editor spec's conflict rule carries over unchanged, with a
bot's **channels** in the place of a facility's single values. Each tick, every rule whose
condition holds asks for its verb's channels. On each channel the highest priority wins, ties go
to the earlier rule, and each loser is a trace line naming the winner. So a camouflage rule (its
fitting's channel) and a mining rule (target, hardpoint, movement) can both act in one tick, and
a retreat rule at a higher priority takes movement from both. A verb with `FOR` keeps its channel
at its rule's priority until the time runs out or a higher rule takes it.

**The bot's job is cards too.** A miner's ordinary behaviour is its two lowest-priority rules,
shipped in the preset and visible: `TARGET NEAREST RESOURCE` and `USE Mining Laser ON TARGET`.
There is no hidden default loop under the program. The alternative, a built-in job that rules
only interrupt, is shorter to read and is rejected because it is the "second, hidden simulation"
the editor spec's *Doctrine and Processes* section exists to prevent, and because the brief's
miner example only makes sense if target choice is something a rule can see and change.

**Memory.** The language still has no variables. What a bot remembers is exactly four things, all
bounded and all visible on the monitor: its lock, its exclusion list with a time on each entry,
its fittings' timers, and each rule's time since it fired. That is enough for all the examples
below, and it keeps the editor spec's reason for refusing variables (evaluation stays a bounded
function with no watchdog).

**The vessel domain gets the same subjects, later.** `ANY FACTORY status is Blocked`, `the
STORAGE with the highest fill`. It is the fix for Finding 4 and costs a selector over executors
and storages in declaration order. It is listed here so the two domains are designed as one
grammar, and it is not needed for anything else in this review.

### 3. The site model the vocabulary needs

The smallest model that makes every reading in Proposal 2 a real number. Each line says what it
refuses.

1. **A site is a track.** Positions are integers along one axis, in site units. Distance is the
   absolute difference. This matches the Mission Monitor's left-to-right strip and the corridor's
   own drawing, and it refuses two dimensions on purpose: Euclidean distance needs a square root,
   which is a `double` in a kernel whose build fails on one, and with no second axis there is no
   pathfinding, no cover geometry and no facing. If one axis proves too thin, lanes (a few
   parallel tracks) are the next step, not a plane.
2. **A site authors its contacts.** Each has a class, a position, and for anything that moves an
   authored timeline of positions over the work span, which is what the corridor's patrol already
   is. A contact may carry a sense range, an integrity and a fixed behaviour of its own. A
   hostile's behaviour is authored and the same on every visit. Nothing is rolled.
3. **Detection is a comparison.** A senses B when `distance ≤ A's sense range × B's signature /
   1000`. A bot's sense range comes from its fittings (the loadout mock already carries a `Scan`
   stat). Signature is a permille stat of the frame and fittings, summed and applied once as bot
   composition §5 requires. **A bot's selectors see only what it has detected**, so a better
   sensor makes the same program react earlier, and a program cannot read the position of
   something its bot cannot see.
4. **A lock is a pair.** A bot holds at most one. `locks` on a contact is a count over the crew.
5. **A fitting with an on state declares it in content:** what it changes while on, the longest
   it runs, and how long it recharges. *Static Camouflage* sets the bot's signature to zero while
   on. This is a timer per fitting, and it deliberately is **not** a charge level or a field
   energy budget: bot composition §4's refusal of a per-tick energy model stands.
6. **Within a tick, contacts step first, then bots in bay order,** each bot seeing what the bots
   before it decided this tick. This departs from the vessel runtime's rule that every program
   reads the snapshot of the previous tick, and Cost 3 below says why it has to.
7. **A site run is derived, never saved.** Because nothing is rolled, the whole run is a pure
   function `SiteRun.Of(site, crew, programs)`, in the register of `SiteWork.Of`: every bot's
   position, lock and timer at every tick, the trace, how long the work took and what came back.
   A mission stores what it stores today plus the program each bot launched with. The mission's
   work length and yield become outputs of the run, where today they are a formula.

Point 7 buys three things the project has wanted and not had:

- **The debrief is exact.** The trace is the run. The demo already holds itself to "the debrief and
  the animation read one walk"; this is the same rule with a real walk.
- **The Mission Monitor stops being authored per site.** `DemoTimelines` lays out a bot's steps
  from the resolver's walk today; a derived run gives it the same thing for any site and program.
- **A launch preview is possible.** The editor spec dropped its `TEST` button because a dry run
  needs a forkable engine. A site run needs no engine at all. Whether the player *should* see the
  outcome before launching is a design question (Open question 6); the point is that it stops
  being a technical one.

### 4. The brief's three examples

**Static camouflage.**

```text
RULE  priority 80
IF    NEAREST HOSTILE distance < 40
THEN  SWITCH Static Camouflage ON FOR 10 s
```

While the fitting is on, the bot's signature is zero and no hostile detects it. "While it doesn't
do any active actions past scanning" has two possible meanings, and the difference is visible in
play:

- **(a) Acting breaks it.** The fitting works only while the movement and hardpoint channels are
  idle. A lower rule that keeps mining would then break the bot's own cover, and the player has to
  add a second rule to stand still.
- **(b) It holds the bot still.** Switching it on claims the movement and hardpoint channels at
  the rule's priority for the duration. One card is the whole behaviour, and a higher-priority
  rule (retreat at low integrity) can still break cover, with a trace line saying which rule did.

This review recommends **(b)**: one card, no trap, and the cost of hiding (ten seconds of no work)
is paid visibly. Sensors stay on in both readings, so the hidden bot still sees the hostile leave.
If the hostile is still inside 40 when the ten seconds end, the rule fires again once the fitting
has recharged; the gap between the two is the fitting's weakness and is content to tune.

**Focus fire.**

```text
RULE  priority 60
IF    NEAREST HOSTILE locks ≥ 1
THEN  TARGET NEAREST HOSTILE

RULE  priority 10
THEN  TARGET NEAREST HOSTILE
```

The brief writes `> 1`. With `locks` counting other crew, `≥ 1` is the threshold that gathers a
crew: with `> 1`, two bots must already be on a target before a third joins, and nothing in the
rule gets the first two there. The selector form says the same thing in one card and has no
threshold to get wrong:

```text
THEN  TARGET MOST LOCKED HOSTILE        (ties: nearest, then the site's declaration order)
```

Both should exist. The threshold form is what a player writes first and can reason about; the
selector form is what they find later.

**Miners spreading out.**

```text
RULE  priority 60
IF    NEAREST RESOURCE locks ≥ 1
THEN  EXCLUDE NEAREST RESOURCE FOR 30 s

RULE  priority 10
THEN  TARGET NEAREST RESOURCE

RULE  priority 5
THEN  USE Mining Laser ON TARGET
```

Or, without memory, `TARGET NEAREST RESOURCE with locks < 1`. The two differ in a way worth
keeping: the filter re-decides every tick, so a miner comes back the moment the rock is free; the
exclusion commits for thirty seconds, so it does not dither between two rocks while another bot
drifts on and off one. `EXCLUDE … FOR` is the brief's best idea in this set, because it gives a
stateless language a bounded, visible memory.

It is the same condition as focus fire with the opposite verb. That symmetry is the argument for
the whole approach: one reading, two doctrines.

### 5. The marked blocks, re-expressed

| Today | In the general vocabulary |
| :--- | :--- |
| `Patrol In Range` | `NEAREST HOSTILE distance < X`, or `COUNT HOSTILE ≥ 1` for "any I can see". |
| `Wait Until Clear` | `IF NEAREST HOSTILE distance < X THEN HOLD POSITION` at a priority above the working rule, or the camouflage card. Which one works depends on the site: holding still in the open does not hide a bot; holding still at a `COVER` place, or switching camouflage on, does. |
| `Holding Recording` | `SELF holds Recording ≥ 1`. |
| `Record` | `USE Recorder ON TARGET`, after `TARGET NEAREST OBJECTIVE`. |
| `At Waypoint X` / `Move To X` | `SELF distance to X < 1` / `MOVE TOWARD X`; or by role, `MOVE TOWARD NEAREST COVER`. |
| "stay away from patrol" | `IF NEAREST HOSTILE distance < X THEN MOVE AWAY FROM NEAREST HOSTILE`. |
| `hostile_detected == true` | `COUNT HOSTILE ≥ 1`. |
| `retreat_to_safe_distance` | `MOVE AWAY FROM NEAREST HOSTILE`, under `IF … distance < X`. The hidden number becomes a parameter. |
| `continue passive scan` | Nothing to write: sensors are on unless switched off. An active scanner is `SWITCH Deep Scan Array ON`. |
| `prioritize case fragments over industrial salvage` | Two `TARGET` rules in priority order, each with a `yields <item>` filter. |
| `signal_integrity < 45%` | Not expressible, and should not be until a link to the vessel is a designed system with a reading the player can see (admission check 2). |

**Corridor Watch in the general vocabulary**, as a check that the demo's lesson survives:

```text
1  priority 10   THEN TARGET NEAREST OBJECTIVE
2  priority 10   THEN USE Recorder ON TARGET
3  priority 50   IF SELF holds Recording ≥ 1  THEN RETURN TO CRAFT
```

This is the preset. It walks up the corridor, into the drone's sense range, and is spotted. The
debrief can now say what happened without naming an answer: *"Spotted at 02:10 by Security Drone,
at distance 22. No rule fired on a hostile."* The fix is one card, as today:

```text
4  priority 80   IF NEAREST HOSTILE distance < 40  THEN SWITCH Static Camouflage ON FOR 10 s
```

or, for a bot without the fitting, `THEN HOLD POSITION` with the preset stopping at the pillar's
`COVER`. Two fixes, one of them a loadout decision, where the mock has one. And the same fourth
card is worth carrying to every later investigation site, which `Wait Until Clear` never was.

### 6. Further examples

```text
Miner, comes home full
IF SELF cargo ≥ 100%                      THEN RETURN TO CRAFT

Miner, leaves a spent rock
IF TARGET remaining < 1                   THEN EXCLUDE TARGET FOR 600 s

Any bot, retreat threshold (Programming v0.1's "Risk tuning")
IF SELF integrity < 40%                   THEN RETURN TO CRAFT            priority 100

Any bot, do not miss the craft
IF MISSION time left < 45 s               THEN RETURN TO CRAFT            priority 90

Scout, keep its distance and keep watching
IF NEAREST HOSTILE distance < 60          THEN MOVE AWAY FROM NEAREST HOSTILE

Combat bot, finish what is nearly finished
THEN TARGET WEAKEST HOSTILE with distance < 50

Escort, protect the crew
IF ANY HOSTILE targets crew = 1           THEN TARGET NEAREST HOSTILE with targets crew = 1

Any bot, shield when focused
IF SELF hostile locks ≥ 2                 THEN SWITCH Shield Emitter ON FOR 5 s

Evidence bot, record only unobserved
IF COUNT HOSTILE < 1 AND TARGET distance < 10   THEN USE Recorder ON TARGET

Scavenger, evidence first when nearly full
IF SELF cargo > 80%                       THEN TARGET NEAREST RESOURCE with yields Case Fragment
```

Every one uses the readings and verbs of Proposal 2 and nothing else. The fitting names are
illustrative; the loadout mock's art already includes a Countermeasure Pod, two sensor arrays and
a Mining Laser.

## What each proposal costs

### Cost 1. In the kernel

| Piece | What has to exist | Determinism notes |
| :--- | :--- | :--- |
| The track | A site's length, places and contacts in `strata.json`, with positions as integers. | Loader rejects fractions already. Contacts are evaluated in declaration order, which is also every selector's last tie-break. |
| Contact timelines | Position per tick for a moving contact, authored as legs with a speed in units per tick. | Integer speeds only. A leg that does not divide evenly must say where the remainder goes, once, in one place. |
| Detection | Sense range and signature on frames, fittings and contacts. | One multiplication and one division by 1000 per pair per tick. Floors, like every permille in the kernel. |
| Bots as machines | The designed `Robot`, at least its frame and what its sockets hold, at launch. | Today a bot is an item and "no `Robot` is created". A site run can read a **loadout template** by id instead and defer `Robot`, which is the cheaper first step. |
| Locks, exclusions, timers | Per-bot run state. | Derived with the run (Proposal 3.7), so no save field. If it were stepped and saved instead, it is a save version bump from 5 and a new case for `DeterminismSurvivesASave`. |
| Programs | A program model in `Dimenship.Core` as records, stored as authored content (`user:` ids), and **the copy a mission launched with**. | The largest prerequisite. `programs.json` is empty by rule, nothing persists a program today, and "a trip is judged by the program it launched with" has to become a kernel fact rather than a director's. |
| The run | `SiteRun.Of`, pure, integer, no clock, no random source. | `RngDomain` is not touched and `Mission.RngStream` stays 0. A run costs about work ticks × bots × rules × contacts, which at shipped sizes is tens of thousands of integer operations, once per launch and once per load. |
| Outcomes | Work length and yield come from the run. | **This moves the economy.** The Rift's 160 ticks and two-bot 80 are `SiteWork`'s formula today; under a run they are whatever the program achieves. Checkpoints and every replay hash that includes a launch move once. `tools/replay-diff.sh --base-content` is the check, and it is not a refactor. |

What it does not need: floating point, a random source, pathfinding, facing, accuracy, a field
energy model, variables, or loops.

### Cost 2. For the player

- **More parts per sentence.** `Patrol In Range` is one tile. `NEAREST HOSTILE distance < 40` is
  four choices. The mitigation is the one the design already has: presets with parameters first
  (the player sees one card with one number, 40), rule cards second.
- **Two new ideas, selectors and channels.** Selectors read naturally. Channels are the harder
  one: that a camouflage card and a mining card can both act, and that a retreat card beats both.
  The trace has to carry it ("Rule 2 wanted to move; Rule 4 held position at priority 80").
- **Units.** Distance needs a unit with a name, shown on the Mission Monitor as a scale and as
  sense-range marks, or `< 40` is a number tuned by trial. This is admission check 2 applied to
  distance, and it is not optional.
- **The first failure is less pointed.** "Nothing in the program checks for the patrol" all but
  hands over the answer. "Spotted at distance 22; no rule fired on a hostile" asks the player to
  take one more step. For a publisher demo that is a real cost; for the game it is the point.

### Cost 3. Where general rules go wrong

Each of these is a property of the general vocabulary that the specific blocks did not have.

1. **Two miners, one rock, for ever.** If every bot reads the previous tick's state, as vessel
   programs do, two miners with the brief's rule both see a free rock, both lock it, both see the
   other's lock, both exclude it, both move to the next rock, and repeat in step. Identical
   programs reading identical state cannot break a symmetry. **Bots must decide in bay order
   within a tick** (Proposal 3.6): bay 1 locks, bay 2 sees the lock and goes elsewhere. It is
   deterministic, it is legible ("bay 1 chooses first"), and it makes bay order a small decision
   on the launch screen. A random tie-break is the usual answer elsewhere and is ruled out here
   by P6.
2. **Focus fire that never starts.** `locks > 1` with no rule that produces the first locks
   (Proposal 4). The validator can warn when a rule's condition reads `locks` on a class no other
   rule targets.
3. **Hiding as a dominant strategy.** If hiding costs nothing, every non-combat program is "hide
   whenever anything is near" and the camouflage fitting is the mandatory socket bot composition
   §4 warns about. Hiding has to cost time that matters: a mission clock, a window (the cleaner
   walks the corridor once), a recharge gap, and the socket itself. This is a content obligation,
   and the game design review's issue 5 ("nothing makes time matter") is the same obligation seen
   from the vessel.
4. **A bot that hides for the whole trip.** A hostile that never leaves and a camouflage rule
   make a bot that does nothing until the craft goes home. It must end as a readable result
   ("hidden for 180 of 200 s; no rule recorded"), which the demo's Stalled outcome already
   models, and the mission clock reading gives the player the card that prevents it.
5. **Everything excluded.** A miner that has excluded every rock has no target. A selector over
   nothing is false and its verb does nothing, with one trace line per rule per stretch, not one
   per tick. The preset should carry a lowest rule that returns to the craft when idle.
6. **Flapping at a threshold.** A hostile at distance 39, 40, 39 switches a rule on and off each
   tick. `FOR` durations and the existing per-rule cooldown are the hysteresis; the editor spec's
   `SelfDefeatingPair` warning covers `MOVE TOWARD` and `MOVE AWAY` on one subject.
7. **One best program.** `TARGET MOST LOCKED HOSTILE` and `TARGET NEAREST RESOURCE with locks < 1`
   may simply be correct everywhere. A language this general is only a game if sites differ in
   ways that make the general answer wrong somewhere: a target that should not be focused, a rock
   worth sharing, a hostile that is better avoided than fought. That is site design, and it is
   where the difficulty moves to once the vocabulary stops carrying it.
8. **Reading what cannot be seen.** If `NEAREST HOSTILE` could see undetected contacts, a program
   would be a perfect sensor. Selectors range over detected contacts only (Proposal 3.3).

## Recommendation

**Adopt Proposals 1 to 3, in four stages, and decide Finding 3's reversals first.**

- **Stage 0, on paper, now.** The owner confirms the direction (Open questions 1 and 2). The bot
  composition spec's and the visualization proposal's refusals are amended to the boundary of
  Proposal 3: one axis, ranges, locks and timers are in; geometry, facing, accuracy, dice and
  field energy stay out. The admission rule goes into `Dimenship Programming v0.1.md`, whose
  examples are rewritten in the sentence shape (they also still speak v0.9's withdrawn refinery
  vocabulary, so the document is due an edit anyway). Then write three sites on paper, with
  contacts and positions, and check that no single program is best at all three (Cost 3.7). This
  is the game design review's P5 method applied to missions, and like P5 it is days, not weeks,
  and it decides the language before any of it is built.
- **Stage 1, one bot.** The track, contacts with timelines, detection, the `SELF` and
  nearest-contact readings, and `MOVE`, `HOLD`, `USE`, `SWITCH … FOR` and `RETURN`. No locks. The
  corridor is the test case: the preset is spotted, either fix works, and the run replaces
  `CorridorWatch`, which its own doc comment says is waiting to be replaced. This stage needs the
  program model in the kernel, which is the real cost of starting.
- **Stage 2, crews.** Locks, `locks`, `TARGET`, `EXCLUDE … FOR`, bay order. The Rift is the test
  case: two miners spread over the rocks because their program says so, where today lane `b`
  flies sortie `r × Bots + b` by formula. This is where the economy and the replay hashes move.
- **Stage 3, hostiles that fight back.** Integrity, weapons, shields, `WEAKEST`, `targets me`.
  Not before the story needs it, which by `Story v0.1.md`'s outline is its third act.

**Do not reshape the demo's mock in the meantime.** It is tempting to rename `Patrol In Range` to
*hostile within [40]* now. The stand-in resolver would ignore the number, and a slot that is a
lever doing nothing is the fault `MissionRule.Priority`'s own doc comment was written to prevent.
The mock is labelled a mock, its checkpoints are recorded and its rehearsal is measured; it should
change when Stage 1 can stand behind the words, and not before.

**Do not build:** stances as primitives, a block per threat, per-visit rolls, a second axis,
charge levels, or variables.

## Open questions for the project owner

1. **Is a simulated site in scope?** Everything here follows from yes. If the answer is no, the
   honest alternative is to keep sites as authored timelines and accept situation-specific blocks
   as the only vocabulary such a site can support.
2. **Static camouflage: (a) acting breaks it, or (b) it holds the bot still?** Proposal 4
   recommends (b).
3. **Does `locks` count other crew only?** Proposal 2 assumes so, which makes the brief's
   thresholds `≥ 1` where it wrote `> 1`.
4. **Is one axis enough?** It keeps the kernel integer and the monitor honest. It cannot express
   flanking or going around.
5. **What is the distance unit called, and how fast is a bot?** With one tick a second, a speed of
   2 and a sense range of 40 mean a bot crosses a hostile's sight in twenty seconds. The numbers
   are balance; the name is vocabulary and should be the GDD's.
6. **May the player preview a site run before launching?** It is free technically (Proposal 3.7).
   It would also remove the first failure, which the demo and the evidence spec both treat as the
   lesson. A middle course is to preview only sites already visited.
7. **Is the job really cards?** Proposal 2 puts a miner's ordinary loop in its preset's lowest
   rules. It is honest and makes every program a few cards longer.
8. **Should vessel programs get selectors too** (`ANY FACTORY`, Finding 4), or stay on named
   instances until found programs exist to need them?
9. **Hostile behaviour: authored timelines only, or hostiles that run programs of their own** in
   the same language? The second is elegant and makes "program archaeology" (Programming v0.1
   §4.3) literal. It also doubles what a site author has to test.

## The owner's answers, 2026-12-15

Given the same day, by question number. None is left open; question 5's numbers are a starting
point and not yet tested.

1. **A simulated site is a possible replacement, not a commitment.** Development is now on the
   presentation: a version of each part exists, and parts are enhanced or replaced to improve the
   feel of the game. Replacing a scripted part with a simulated one is one of those replacements,
   made where it improves the feel. So the stages of the Recommendation are candidates to take up
   one at a time, and Stage 0's amendments to the other documents wait for the first one taken.
2. **Activating the camouflage fitting freezes the bot** (reading (b)). The owner adds that the
   fitting itself is a suggestion for making the first evidence mission generic, and not a hard
   design requirement.
3. **`locks` is for distributing fire**: focusing it, dispersing it, or a specific distribution.
   The filter form covers the third: `TARGET NEAREST HOSTILE with locks < 2` puts at most two
   more bots on a target before the next bot looks elsewhere.
4. **One axis for now.** More is added when a site needs it.
5. **Metres, and the suggested speeds, for now.** The owner asked for suggestions and accepted
   the unit and the speeds below as a starting point. They are untested, and the ranges and the
   tuning rule beside them were offered with them and not ruled on:
   - **The unit is the metre, written `m`.** It needs no teaching, `hostile within 40 m` reads as
     a sentence, and one unit at every site is what lets a program travel. The Mission Monitor is
     a sensor reconstruction and need not be to scale, as the schematic is a diagram and not a
     map. The kernel stores millimetres, by its own milli-unit convention, so `40000` is 40 m and a
     speed is millimetres per tick, shown as m/s.
   - **Starting speeds:** a walking bot 1 m/s, the security drone 1.5 m/s, a thruster miner
     10 m/s. On an 80 m corridor the evidence bot then walks about 35 s to the corner and 35 s
     back out of the site's 200 ticks of work, which leaves room to hide and to record.
   - **Starting ranges:** the drone sees 20 m; a basic sensor array sees 30 m and a deep scan
     array 45 m; a recorder reaches 10 m and a mining laser 15 m; camouflage runs 10 s and
     recharges for 5 s.
   - **One rule to tune by:** warning time is `(our sense range - their sense range) / closing
     speed`, and a rule can only react inside it. With the numbers above it is 4 s, and a site
     where it is zero or less is one no program can pass, whatever its cards.
6. **A SIMULATE button, giving an estimate of the time and a success rate.** It runs the same
   code and shows less, and may deliberately leave out what is not known. This fits Proposal 3.7
   and answers its worry about the first failure: the estimate runs against what the vessel
   *knows* of the site, and the launch against the site as it is. A rate that is not a roll
   follows from that: run the site as known under each way its unknowns could turn out, and
   report the share that succeed. A surveyed site then reads 100% or 0%, and an unsurveyed one
   reads the honest spread (the review's P6: unknown site properties supply the uncertainty that
   dice would).
7. **The job belongs to the equipment** (the owner's proposal, after the question was restated:
   when none of the player's rules applies, what makes a miner mine?). A bot fitted with a mining
   tool mines its target, one fitted with a weapon attacks it, and so on: the fitting does its
   work, and no role and no built-in bot job is involved. This review adopts it over its own
   recommendation of visible low-priority cards, and it changes Proposal 2 in four ways:
   - **A fitting does its function on whatever the bot has named as its target.** The bot closes
     to the fitting's reach and the fitting works. What that does to each kind of target is the
     equipment type's own business, in its code, and not a gate in the language: a mining laser
     turned on a hostile is a poor weapon, and a weapon turned on a rock collects nothing. The
     owner notes this needs no design now, because it is contained in the equipment type.
   - **`USE <fitting> ON TARGET` is withdrawn**, leaving seven verbs. Every example above that
     ends in `USE` loses that card.
   - **`SWITCH <fitting> OFF` is "hold fire"**, and `RELEASE` stops work by dropping the target.
     Frozen under camouflage, a fitting pauses, because camouflage holds the hardpoint channel.
   - **The program's whole job is choosing the target, and the exceptions.** That is where all
     three of the brief's examples already sit. A miner's preset is one card, `TARGET NEAREST
     RESOURCE`, plus when to come home.

   It is the bot composition spec's rule made literal ("loadout defines what a bot can do;
   doctrine decides when to use it"): a new fitting brings its behaviour with it and adds no
   verb, which is Proposal 1's rule that content never adds a block. What it costs: the trace has
   to say what a fitting did by itself ("Mining Laser began cutting Rock 3"), since no card says
   it, and a wrong target is now a mistake the player can make (a weapon aimed at the rock the
   crew came to mine), which the same trace has to make plain.

   **A fitting never picks a target** (the owner, settling what this item first left open). It
   works on what the bot has specified and on nothing else, so a bot with no target rule does
   nothing. The owner's reason: it makes programming flexible, essential, and easier to
   understand. One rule decides what every fitting aboard is pointed at, and there is no second
   chooser to learn or to argue with.
8. **The base will have programs; no craft program is in view.** The question was about the base
   (this document's "vessel" is the Dimenship, not the mission craft): whether a base program
   should be able to say `ANY FACTORY` where today it names one facility. Nothing needs it yet,
   so it waits until base programs are built.
9. **Hostiles will run the real simulation at some point, and it is not a priority.** Authored
   timelines until then.

## What this review did not do

- It did not run the game, a replay or a test. No code or content was changed.
- It did not design the contact and fitting content schemas, the program model's records, or the
  save and drift rules for a launched program. Those belong to a design spec once Open question 1
  is answered.
- It did not re-examine the vessel-side vocabulary beyond confirming it passes the admission
  rule. Its known gap, derived readings such as "stock plus what is on order", is the game design
  review's P5 and is not repeated here.
- It did not cost the stages in days. The cost lines are relative.
