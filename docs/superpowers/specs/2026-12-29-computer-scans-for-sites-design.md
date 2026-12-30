# Central Computing Scans for Sites: Design

Date: 2026-12-29
Status: Built, 2026-12-29, and approved by the owner the same day. The kernel's and the shell models' `Slow` and `Medium` tests are still to run; they
are parked until mid-January. The plan is `docs/superpowers/plans/2026-12-29-computer-scans-for-sites.md`, and its *As built* says what differs. Decisions marked **my call** were proposed by the session that
wrote this. The rest are the owner's, from the conversation of 2026-12-29.

## Goal

The player gives Central Computing (CC) a scan to run. It takes some micro-cores and some game time, and it finds a place to
go: the Ship Wreck, whose drones are the game's first fight. The place it finds goes stale, and is good for one trip.

This gives the computer its first research and brings fights into the campaign, where nothing records the flag they wait for.

## Source material

Issue #142, and the owner, 2026-12-29:

- "the scan is Recon, the result is the expiring location (the coordinates slowly becoming less precise and system marks those
  as obsolete when danger of jumping into something unstable exceeds 99.7, this is story/justification, but we won't
  implement any mechanics to make such jumps for now)"
- On what one location is good for: "One trip."
- "The expiration should be different per site, and starting easy should stay long enough to lazily build bots."
- On trying a fighter's program: "We have simulation. Also, we can offer team Vs same team starting simulation"
- On what a fight brings home: "This will bring simulation data"
- On reading this draft: "we don't need to show 99.7, probably just expiration remaining. But, we may add in-game knowledge base with
  lore and explanations for the players who are into this"
- On building it before PGC London: "We have time". On the publisher's demo: "we will update the plan for pcg demo a bit later,
  depending on what looks best".

Related documents: `2026-12-28-central-computing-micro-cores-design.md` ("the micro-cores spec"; its Decision 7 sets research's
rules), `2026-12-27-bots-fight-a-drone-swarm-design.md` ("the fight spec"), `docs/design/story.md` §3.6,
`docs/design/world-rules.md` §2.5 and §2.7.

## What exists, as read on 2026-12-29 at `bb3d781`

- **One site has a fight, `ship_wreck`.** In a scenario with story locks (the Campaign) the site, the combat purpose, the weapons, the
  armour and the fighters' programs wait for the story flag `ship_wreck`, which nothing records. Without locks (Sandbox) all
  are open from the start.
- **A site is always there.** Any open site can be launched to at any time, and as often as the player likes.
- **Research is a number**: `research: 6000` in `computers.json`, shown on the panel as `NOT INSTALLED`. No state, command or save
  field stands behind it.
- **The campaign goes one lesson past the demo**, to `share_field` (DIRECTIVE 9), and stops there.
- **A beat can record a story flag** as its briefing is closed (`Beat.RecordsFlag`). `RecordStoryFlag` takes only a flag that some
  site's `unlock` names.
- **The launch screen says a fight is `DANGEROUS`** and gives no number of drones (the fight spec, Decision 16).

## Approaches

How the game is changed to let the computer find sites:

1. **A location is a thing the vessel holds** (picked). The kernel runs the scan, keeps the one location found and when, and
   refuses a launch without a good one. It costs a save version. The rule holds everywhere: on every screen, in a replay
   script, and after a load.
2. **The scan only records the story flag.** This is almost free, since the flag already opens everything. It was in the ticket's
   shape before the owner ruled that a location expires and is good for one trip, which a flag cannot say.
3. **Every find is a new site made by a generator.** It fits "one particular ship" best and gives variety later. It needs a
   new tier of data (sites in the save and not in the catalog), and there is one kind of fight to generate from. The ticket
   asks for written sites first.

The owner answered what a location is and does. Holding it in the kernel follows from that, and is **my call**.

The order of the work was offered as scan first or simulations first. The owner put off the question of the demo's ending, and
the order stands as proposed: this scan, then the simulation of past fights, then a team against its own copy (*Later*).

## Decisions

### The scan

#### 1. A scan is Recon, run from aboard

The computer searches the news of a faster stratum, where more time has passed, for ships that were lost. No craft flies and no
bot goes. *The owner's.* It replaces the Recon mission of story §3.6.

#### 2. The player starts it on the computer's panel

The Research service becomes usable: `SCAN FOR SITES`. The command is `StartScan`. One scan runs at a time, and a press while one runs
is refused. ***My call:***

- **It may be started while a location is held.** Starting one does not take the old location away, whose own time runs on. The new one takes its place.
- **It can be started with too few micro-cores free**, and then waits by itself. `SIMULATE` refuses at the press because a
  simulation is something the player sits and watches. A scan is left to run.
- **It cannot be stopped.** It takes nothing from anybody (Decision 3), it always ends, and what it finds is never worse than what
  it replaces.

#### 3. A scan uses only what nobody else needs

It takes the computer's `research` share, 6 micro-cores. **It works on a tick only if that share is free once the facilities, their programs and
an open simulation have what they use**, and otherwise it stands still and keeps what it has done.

- A room asking to start a batch, and a player opening a simulation, are answered as if no scan were running. So neither ever waits
  for a scan, which is the micro-cores spec's rule that production never waits for research. That a simulation goes
  first too is **my call**.
- While it works, its share counts as in use on the card and the chart, and the computer draws power for it like any other use.
  Decision 3's rule is about micro-cores. A vessel at the limit of its power can still lose a run to that small draw, as it
  can to an open simulation.
- The line for a waiting room and the reason on a held `SIMULATE` give the figure free **without** the scan, or they would tell the
  player to free what is already theirs.

**On a full vessel this matters.** A campaign vessel of the size the demo builds has room for a scan with everything working. With
two or more of five factories and reactors busy, the finished vessel may leave a scan standing for a long time. The panel says so, and
holding an order is the way out, as it is for a simulation.

#### 4. A scan always finds something

There is no luck in it and it draws no random number. *My call, not objected to.* It finds the one site that has a scan (Decision 5).
**The loader refuses a second such site** for now: which of several a scan finds is a real choice, and it belongs to the
change that adds the second one (#148).

### The location

#### 5. A site says whether it must be found, and for how long a find is good

> *Note, 2026-12-30 (`2026-12-29-fighter-programs-worth-writing-design.md`, Decision 12, built):* there are two such sites now. The second, the Lost
> Freighter, names the first in `scan.after`, and can be found once the vessel has learned what the first one's drones teach. Scans find the sites
> that can be found in turn, in the order the content has them, and still draw no random number.

A site in `strata.json` may have `"scan": { "goodForTicks": N }`. One that has it can be launched to only with a good location. One
that has none is always there, as the Shallow Rift and the Native Strata are. *Per site: the owner's.*

Placeholders for the owner to tune: the Ship Wreck's location is good for 14,400 ticks, four hours aboard. The whole recorded demo
takes about 1,800 ticks, and builds a pad and several bots in it. A scan is 600 ticks of work, ten minutes, and is a number of
the computer (`computers.json`).

#### 6. The vessel holds one location, and it is good for one trip

*One trip: the owner's. The rest is* ***my call.***

- **It is taken by the launch**, so the other pad cannot send a second craft there.
- **A launch called back while preparing gives it back**, if it is still in date.
- **Going out of date stops new launches and nothing else.** A craft already launched, one still preparing included, flies its trip and
  comes home.
- **What became of the trip does not matter.** A crew that is lost has used its location too. Another scan finds another ship.

A location is therefore in one of four standings, worked out each time and never saved: good, taken (a craft is under way there), used,
or obsolete.

#### 7. The danger is the story's reason, and the screens show only the time left

The coordinates lose precision as time passes, and with that the danger of the jump grows. When it passes 99.7 % the system
marks them obsolete. *The owner's, as the story's reason.* No jump is ever made riskier.

**No screen shows the danger, the 99.7 % or the precision.** The player reads how long the location is still good for, and then that it is
obsolete. *The owner, on reading the draft:* "we don't need to show 99.7, probably just expiration remaining." A rising danger over a
launch that is in fact safe would also make a careful player wait or give up for nothing.

The reason is told in World Rules, and in the game once it has a place for such things (*Later*, 5).

#### 8. The kernel refuses, and the refusals say what to do

After the story's lock and before the pad is asked about, as a closed site is:

- `The Ship Wreck has not been found. Scan for it on Central Computing.`
- `The coordinates of the Ship Wreck are obsolete. Scan again.`
- `The coordinates of the Ship Wreck are used. Scan again.`
- `A craft is already on its way to the Ship Wreck.`

The rule holds in every scenario, Sandbox included, where weapons stay open from the start. *My call, not objected to.*

### What the player sees

#### 9. The panel and the card

```
RESEARCH                                        NEEDS 6 MICRO-CORES
Searches the news of a faster stratum for a ship that was lost.
[ SCAN FOR SITES ]

SCANNING 43 %                                   5:42 LEFT
WAITING FOR MICRO-CORES: NEEDS 6, 2.1 FREE. HOLD AN ORDER TO FREE SOME.

SHIP WRECK · COMBAT · 2 TO 4 DRONES
EXPIRES IN 2:50:00

SHIP WRECK · COORDINATES OBSOLETE
```

The card's line reads `RESEARCH · READY`, `· SCANNING 43 %` or `· WAITING`. A row `RESEARCH 6.0` joins the panel's list of where the
micro-cores go.

The event log gains two lines: `Central Computing found the Ship Wreck`, and `The coordinates of the Ship Wreck are obsolete` for a location nobody
used. No voice speaks, since the ship's AI is not introduced yet (story §3.6, item 2). ***My call.***

#### 10. The launch screen names the drones as a range

`2 TO 4 DRONES`, read from the site's `fewest` and `most`. *From the ticket.* This changes the fight spec's Decision 16, which said nothing of how
many. How many this trip meets is still not known before the craft arrives.

It also shows how long the location is good for. Without a good one the site is listed and cannot be chosen, with the reason, as a site
the story holds back is; its tag reads `NO COORDINATES`. Until now an open site could never close, and the screen relies on that. **A
location can go out of date, or be taken from the other pad, while the screen is open**: the site then stays chosen, the launch button is off, and the
reason is shown.

### The campaign

#### 11. Two lessons follow DIRECTIVE 9

Each records its flag as its briefing is closed, by the means the lawyer's chat uses.

**DIRECTIVE 10** records `recon`, a new flag that opens the scan. The computer names it (`unlock`), and `RecordStoryFlag` accepts it.
Until then, in a scenario with locks, the service reads `NOT INSTALLED` as it does today, so **no screen of the publisher's demo
changes**.

> **Find a ship wreck**
>
> *In a faster stratum more time has passed, and its news remembers ships that were lost. Central Computing can search it for one
> and work out where it drifts.*

| Step | Hint |
|---|---|
| Central Computing is scanning | Click Central Computing and press SCAN FOR SITES. |
| A ship wreck is found | The scan uses micro-cores nothing else needs. If it waits, hold an order. |

**DIRECTIVE 11** records `ship_wreck`, which opens the site and everything of a fight.

> **Take the ship wreck**
>
> *A small ship that never had a crew, and its own drones guard it. The coordinates get worse with time, but there is time enough to
> build two armed bots (each a Hauler for Fighting drones).*

| Step | Hint |
|---|---|
| Two bots carry a weapon | Open Robotics and press NEW BOT, then HAULER. Press AUTO FIT and choose Fighting drones, then press ASSEMBLE and CONFIRM ASSEMBLE. Do it twice. |
| A crew comes home from the ship wreck | LAUNCH to COMBAT with both. If nobody comes home, build again and scan for another wreck. |

As on every directive, a button beside ACKNOWLEDGE and on the tracker takes the player to the screen the open step is done on: Central Computing for
the scan, Robotics for the two bots and the Launch Pad for the trip. The step that waits for the find has none.

The words are drafts for the owner. *Weapons opening with the find follows from the owner's answer that the first location lasts long enough;
the two lessons are* ***my call.***

The second lesson has no way to fail for good: the Rift is always there and always safe, and a scan can always be run again.

### What is kept

#### 12. The save moves to version 21

The vessel's computer gains the scan under way (the ticks of work done) and the last location found (its site and the tick it was found). Both may
be absent. The last location stays after it is used or obsolete, so that a screen can say which. Version 20 is refused, as each version
before it was. A location at a site the catalog no longer has, or that no longer has a scan, is reported as drift. A find after the save's tick, or work
below nothing, is refused by path. **More work done than a scan takes today is not refused**: the length is content, and a retune must never
refuse a campaign. Such a scan ends on the next tick it works. The demo's checkpoints are recorded again.

## Answers to the issue's questions

1. **Written sites or generated ones?** Written.
2. **What does the computer do, in the story's words?** It searches a faster stratum's news.
3. **Does a scan replace Recon?** Yes.
4. **What is the second combat site?** Not settled here. #148 proposes one.
5. **What must a fight bring home?** Data that lets the player simulate it (*Later*).
6. **When does the first scan open?** After DIRECTIVE 9.
7. **Can a scan be stopped, and what is kept?** It cannot be. It stands still when its micro-cores are needed, and keeps all it has done.
8. **Who speaks?** Nobody yet: the panel, the event log and the briefings.

## Later, each a ticket and a design of its own, in this order

1. **A past fight can be simulated** (#147). Ruled by the owner: a fight brings home the data for it. Understood as: a fight that at least
   one bot comes home from can be simulated, and one that loses its crew cannot. This answers #147's first question.
2. **A team against its own copy.** Practice before the first real fight, from when weapons open. Two equal teams would most likely tie,
   so the player changes the program of one side. It is the largest of the three, because an enemy today is a simple drone and not a bot with parts
   that break. It needs a ticket.
3. **What the drones' AI leads to**: the ticket's second half, where salvaged drones give the computer a task that finds the next site. It waits
   for a second site (#148), and needs a ticket.
4. **The publisher's demo.** Whether it ends on a scan and a fight is the owner's, later. Nothing here may make that harder: the scan's length
   and the location's are content, and the two lessons are ordinary beats. One thing would have to change: the presenter's fast-forward
   (`FastForward.SomethingUnderWay`) does not count a scan as something under way, and must if the demo ever shows one.

5. **A knowledge base in the game**, with the lore and explanations for players who want them: why coordinates go stale, what a faster
   stratum is. The owner's idea ("we may add"), undecided, with no ticket yet. Nothing here waits for it.

## Constraints

- No `float` or `double` in the kernel, no Godot there, and declaration order stays the determinism contract.
- `(catalog, state)` is sufficient: a save and load with a scan half done, standing still, or a location half out of date, changes nothing.
- **Production is the same tick for tick with a scan running as without one**, on a vessel that is not at the limit of its power. A test holds it.
- Mining trips and the publisher's demo do not change.
- No tuning. The numbers here are placeholders.
- **The long tests are parked until mid-January** (the owner). This is built on the quick tests, and the Slow and Medium runs it needs, for a change
  to rooms and the save, are added to what is owed then.
- `claude/simplify-wave-2` is reworking the content loader and other kernel files. Whichever is merged second takes on the other.

## Non-goals

- Any danger in a jump, or a craft sent to obsolete coordinates.
- More than one location held, a list of finds, or a choice of what to scan for.
- A second site, a second swarm, and what a hacked drone gives.
- Simulated fights.
- A change to the publisher's demo.
- The ship's AI, her voice, or a hologram.

## Anti-goals

- **A clock that punishes.** A player who takes their time over the first fight and finds the location gone has been failed by the numbers.
- **A factory that slows down for a reason nobody shows**, because a scan is running.
- **A number that looks like a risk and is not one** (Decision 7).
- **A player who can never fight again**, whatever they lost.

## Left to the builder

- Where in the tick the scan's work is counted, so long as a load at any tick changes nothing. The computer's draw is read as a tick begins, and the scan should
  work on that same reading.
- The names of the content fields, the state and the new events, and how the snapshot carries a location.
- How the launch screen lays out the time left, and how the panel fits the states of Decision 9.
- How the tests and the random player get a location before they fly to the Ship Wreck. The replay harness needs none, since nothing in it flies there.
- How the campaign's playthrough plays the two lessons, a lost crew included.

## Documents that change with the build

- `docs/design/story.md` §3.6: item 3's Recon becomes the scan, and no longer waits for the AI's upgrade.
- `docs/design/world-rules.md`: §2.5 (what the faster strata are searched for, and from where), §2.7 (a trip to a ship wreck is a trip to one found
  ship), a rule that coordinates drift, and §8 (no craft jumps past 99.7 %).
- `docs/design/game-design.md`: §5.9 (research has a use), §5.13, the glossary (*Scan*, *Location*) and a revision note.
- `docs/design/balance.md`: the scan's length and the location's, as placeholders.
- The fight spec's Decision 16 and the micro-cores spec's Decision 7, each with a note of what changed it.
- The nested `CLAUDE.md` files of the code touched, the root file's save version, and the index in `docs/README.md` where it needs it.

## Done when

- In a campaign, a player who has finished DIRECTIVE 9 scans, finds the Ship Wreck, reads its type and its drones, arms two bots, and
  flies there. In Sandbox the same works from the start.
- A second launch on the same location is refused, and so is one after it is obsolete, each with its reason. A launch called back can be made again.
- A scan standing still for want of micro-cores says so, and goes on by itself.
- The publisher's demo plays as it did, and its checkpoints verify.
- The two follow-ups with no ticket (*Later*, 2 and 3) have one.
