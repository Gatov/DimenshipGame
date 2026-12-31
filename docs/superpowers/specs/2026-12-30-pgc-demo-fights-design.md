# The PGC Demo Loses a Fight, and Fixes the Reason: Design

Date: 2026-12-30
Status: Approved by the owner, 2026-12-30, the shorter scan of Decision 4 included. Built, 2026-12-31 (`docs/reviews/2026-12-31-pgc-demo-rehearsal.md`).
For: PGC London, 18 and 19 January 2027. Rehearsed cleanly by **11 January**, or today's demo is shown instead (Decision 11).

## Goal

The owner sits with a publisher: ten minutes of play, driven by the owner, then ten minutes of talk. The demo has to make the
publisher interested in the concept. So in ten minutes it must show the whole of it: *I cannot go there, so I send machines; they
fail; I find out why; I fix it.*

Today's demo shows no failure. Its lesson is a mining trip that gets quicker, 3:37 to about 2:50. Fights were built after it, and
nothing of them is in it. This design puts a fight where the miners' lesson stands.

**Not goals:** a balanced campaign, a change to the economy, new combat features, new art.

**What would make it a failure although it works:** a demo that reads as a combat game and loses the murder case; a fight lost by bad
luck and not by a line the player can read; a demo that runs past ten minutes.

## Source material

The owner, 2026-12-30:

- "we had few new features that may look nice, like combat"
- "PGC demo is our 10 minutes gameplay (then 10 minutes of talk) to publisher we show concept of the game we propose"
- "to save time. we could put ready mining bot into the hangar"
- "we also could put one fighter bot ready and just make second one saving on metal and time. In addition we could manipulate
  conversion ratio or how much we get from one mining mission"
- "I would still run miners 'waiting' for lawyer reply, meanwhile scanning"

Documents: `2026-12-11-publisher-demo-design.md` (the arc and its first authored failure, since cut),
`2026-12-27-demo-shows-why-and-tries-it-design.md` (the lesson this replaces), `2026-12-29-computer-scans-for-sites-design.md` ("the scan
spec"), `2026-12-29-fighter-programs-worth-writing-design.md` ("the fighter spec"), `docs/reviews/2026-12-30-fight-tuning.md`.

## What was checked before writing

The new order was played through the kernel on 2026-12-30 by a throwaway program, on content 0.12.0, with one miner and one fighter in the
hangar and the start seed 91. The fight was drawn by the game's own view.

| What | Result |
|---|---|
| Metal | Enough. The second fighter is finished 202 ticks after the lead, before the second mining trip is home (253) |
| Fight 1, Basic Fighter | Four drones, three shot down, then both bots go home. Nothing landed, nothing broken, nobody lost |
| The same swarm without the line `if armour is < 30 %` | Won, nothing broken |
| SIMULATE, twenty swarms | As flown **12 won, 0 parts broken**; with the line deleted **20 won, 10 parts broken** |
| Fight 2, line deleted | Three drones, won, 360 kg of Scrap landed, and `circle` found |
| On today's start seed | Fight 1 is won, so there would be nothing to explain |
| A scan | 600 ticks, two minutes at ×5. A location is good for one trip, so two fights take two scans |

![Three drones down, one left, and a bot is already on its way out](../../art/pgc-demo/first-fight-one-drone-left.png)

**Not checked:** a presenter's hands on it, and so every time in Decision 2.

## Approaches

1. **The fight is the lesson, in place of the miners' two beats** (picked). It shows the concept in one sequence. It is the most work.
2. **The fight is a finale after Mara's reply.** Less work, but it shows a fight without its why, and the case is no longer the last thing seen.
3. **The demo stays, and a fight is kept ready for the talk.** The safest, and never seen if nobody asks.

The first is built in an order that gives the third on the way (*The order of the work*).

## Decisions

"The owner's" marks what the owner asked for. Everything else is ***my call***.

### 1. One miner and one fighter are aboard from the start

*The owner's.* Each is a Hauler on the basic set of its purpose. DIRECTIVE 2, *Assemble an extraction bot*, goes. The publisher still sees a bot
built: the evidence bot, where each fitting is chosen for a reason.

- The bots are the `campaign` scenario's and not the default vessel's, so Sandbox does not change. The loader refuses `bots` beside `basedOn`
  today and has to allow it. A player's Campaign is the same scenario, so it opens with both bots too.
- **The fighter is seen before fights open.** It stands in the roster from the first minute, while its weapon and its purpose wait for the story. It must not
  be flown, copied or refitted before they open, and no screen may break on it or offer other weapons. The kernel refuses the launch and the copy
  already. It checks a refit's new build only, so today the fighter could be made a miner, and that needs a rule of its own. If the owner is asked:
  "that one is for later".

### 2. The beats

| # | On screen | What happens | Target |
|---|---|---|---|
| 0 | Intro | Unchanged | 0:30 |
| 1 | DIRECTIVE 1, build the Launch Pad | Unchanged but for a sentence that a miner is ready | 0:30 |
| 2 | DIRECTIVE 2, send it to the Shallow Rift | Unchanged, with the miner that is aboard | 1:15 |
| 3 | DIRECTIVE 3, teach the pad to unload itself | Unchanged | 0:45 |
| 4 | The lawyer | Unchanged | 0:30 |
| 5 | DIRECTIVE 4, assemble the evidence bot | Unchanged | 0:40 |
| 6 | DIRECTIVE 5, watch the night again; the lead; her answer | Unchanged | 1:45 |
| 7 | DIRECTIVE 6, while Mara checks | Scan, mine and build at once (Decision 3) | 1:00 |
| 8 | DIRECTIVE 7, take the ship wreck | Fight 1. The crew comes home with nothing | 0:55 |
| 9 | DIRECTIVE 8, find out why they ran | Why, change, try, fight 2 (Decision 5) | 1:45 |
| 10 | Mara's reply | Unchanged. The demo ends here | 0:25 |
| | | | **10:00** |

There are still thirteen checkpoints: one directive goes and one comes. Rows 5, 8 and 10 were set again from the rehearsal with the words said (2026-12-31).

### 3. The wait is mining, scanning and building at once

*The owner's: the miner still flies while Mara checks, and the scan runs meanwhile.* Three presses, and then the vessel works by itself:

1. Central Computing, SCAN FOR SITES.
2. Launch Pad 1, LAUNCH: the miner to the Shallow Rift. One bot. The pad unloads it by the program taught in beat 3, which is the payoff of that lesson.
3. Robotics, NEW BOT, COPY OF the fighter, ASSEMBLE, CONFIRM ASSEMBLE.

The beat ends when the wreck is found, the second fighter is in the hangar, and the miner is home. **The presenter presses F8 for the last of it**: the
scan alone is a minute at ×5, which is the beat's whole target before a word is read. The flags that open
the scan and everything of a fight are recorded as this beat's briefing closes, because the copy needs the weapon open. How two flags become
one press (a second flag on a beat, or one flag for both) is the builder's.

### 4. A scan takes 300 ticks instead of 600

One minute at ×5. Both scans then hide behind work the presenter is already doing: the first behind the mining trip, the second behind the
lesson. The number is a placeholder of the scan spec. **It changes the scan everywhere, Sandbox included; the owner approved it on 2026-12-30**: at 600 the demo works
too, with an F8 before each fight. Nothing else in the content changes. **The ratio of rock to metal, a trip's yield and the opening stock stay as they are**, since the metal
is enough without them and the whole game is balanced on the first two.

F8 has to count a scan as something under way. It does not today (`FastForward.SomethingUnderWay`).

### 5. The lesson: they were not beaten, they were told to run

| Step | What the presenter does |
|---|---|
| Scan for another wreck | SCAN FOR SITES. First, because it takes a minute |
| See why they came home (*Suggested*) | REPLAY on the fight's line in the log, then the lane of the bot that left first, where it retreats. The sentence names the rule: `Go home` |
| Every fighter keeps a program of yours | Programs, Basic Fighter under BOTS; the first edit makes the copy, and both fighters take it |
| It fights on down to 15 % armour | Delete the `if armour is < 30 %` step, APPLY |
| Try it on twenty swarms (*Suggested*) | SIMULATE. Read the two lines: 12 of 20 as flown, 20 of 20 now, and 10 parts broken where there were none |
| A crew comes home from the wreck with scrap | LAUNCH to COMBAT with both |
| Mara's reply arrives | Awaited, as today |

**The last rule stays**: a bot that cannot fire still goes home. The step is ticked by a program with no retreat on an armour above it, however it is written,
as the miners' steps are ticked by what a program does and not by its text.

**The broken parts are said aloud.** The fix has a price, and the simulation shows it before it is paid. The talk can start there.

**"See why" is ticked by the replay of a fight.** Today a lane picked on the replay of any crew of two ticks it, and stays ticked, so this lesson and the
miners' (Decision 8) would tick each other's.

Fight 2's report says the crew found `circle`, the drones' own way of flying. It is the last thing before Mara's reply and answers "what comes next?" by itself.

### 6. The Campaign starts on a seed of its own

The seed decides which swarms are met. It is authored on the scenario (a new optional field, allowed beside `basedOn`), and a scenario without
one starts as today, so Sandbox and every replay stay as they are. The save already holds the streams, so its version does not move.

**A test holds what the seed is for, and not only the number.** On the demo's own playthrough: fight 1 is not won, nobody is lost, nothing is broken and at
least two drones fall; the same swarm is won by the taught program; fight 2 is won. Of 3,000 seeds tried, 513 give this pair of fights, so
a retune of the fights that breaks it is mended by another seed. The test's failure says so. 91 is the first candidate.

**A trip more or less changes the fights**, because each launch to a field or a swarm draws the next number. The demo flies exactly two mining trips
before fight 1. A presenter who launches another presses F5, and the sheet says so.

**A player of the Campaign may well win fight 1, and the lesson still holds**: the line costs them eight fights of twenty whichever swarm they met. So

- the lesson's briefing has a second wording for a first fight that was won (Decision 7), chosen as it rises;
- its last step takes a crew home with scrap from any site with a swarm, since a won fight teaches `circle` and the next scan may then find the Lost
  Freighter. Its scan step asks for a place to fight and does not name the wreck. The line is wrong at the freighter too: without it a pair wins
  76 % there, with it 32 %.

### 7. The words

Written first in `docs/design/story.md`, section 2, and copied from there. Drafts, the owner's to change:

> **Build the first Launch Pad** (its second paragraph): *First the essentials: a Launch Pad, because nothing leaves without one. One mining bot was finished before I ran. It is
> waiting in the hangar.*
>
> **While Mara checks:** *Her answer takes time at home, and far more of it here. So the ship works. The miner can fly again, and Central Computing can search
> the news of a faster stratum for a ship that was lost. If it finds one, I want two armed bots, and I have one.*
>
> **Take the ship wreck:** *A small ship that never had a crew, and its own drones guard it. There is metal in them. Send both fighters.*
>
> **Find out why they ran:** *One drone was left, and they came home with nothing. I was not there. But every bot keeps a log, and it says which of my rules it followed.*
>
> The same, after a fight that was won: *They won. But one of my rules sends a bot home as soon as its armour is low, and the next swarm may be bigger. Before I trust them
> with it, I want to see what that rule costs.*

The first is written for the demo's fight. After any other fight that was not won it must not count the drones: *They came home with nothing.*

The presenter's line on the replay: "They were not beaten. I told them to run."

The case stays in front: Mara's wait frames the fights, her reply ends them, and no fight stands after it.

### 8. The Campaign after the demo

It goes on with the miners, who lose nothing: the three directives stand after Mara's reply in the order they had.

1. **A second miner, and both to the Rift.** This is what today's *While Mara checks* asks for, under a title and a briefing that no longer speak of her. The next lesson
   needs the slow trip of two that it makes.
2. **Leave small rocks**, as it is, less its last step, *Mara's reply arrives*.
3. **Share the field**, as it is.

The scan's and the first fight's directives have moved into the demo and are not asked twice.

### 9. Mara's clock is tuned again

`ReplyLagTicks` is measured on the new playthrough by the rule it has today: her reply comes a little after fight 2 is home at a presenter's pace. In the kernel's
run with a scan of 300 ticks, fight 2 lands 843 ticks after the lead. A presenter who says every line takes some 820 more, so it is 1700 (2026-12-31).

### 10. The presenter's kit follows

The checkpoints are recorded again, the autopilot plays the new beats, and the sheet (`docs/publisher-demo-rehearsal-sheet.md`) gets the new table and the new words to say.
F5 to F8 work in each new beat as in the old.

### 11. Today's demo is kept as a build, not as code

Before anything changes, the demo of today's `master` is exported, checked and rehearsed, and that folder goes on the laptop with its fallback video.
The repository holds one demo. *Rejected:* two beat lists side by side, which would mean two sets of checkpoints and two autopilots to keep.

**On 11 January the owner decides** which one is shown. The new one needs a clean rehearsal by the autopilot and one by the owner's own hands within ten minutes.

### 12. What is cut if it runs over

The targets add up to ten minutes and leave nothing spare, and nobody has played them. So the cuts are chosen now, in this order:

1. The simulation is read and not watched: two lines, then on.
2. The replay's lane is pressed and the diamonds are not.
3. **Fight 2 is left out**, with its scan: the lesson ends on *20 of 20* and her reply follows. It saves the most, about 45 seconds, and loses the win on screen. For
   this the last two presses of the lesson are built so that one constant makes them *Suggested*.

The first two need nothing built. The third is the owner's to take after playing it by hand.

## The order of the work

1. **Today's demo, exported and rehearsed.** The fallback exists from the first day.
2. **The vessel and the seed**: two bots aboard, the authored seed, the shorter scan, F8 on a scan.
3. **The beats, their words, the playthrough and the checkpoints.** From here F7 leads to a fight that is ready, which already serves the talk.
4. **The autopilot and the sheet**, then rehearsals and the times.
5. **The owner plays it by hand**, and the words and targets are corrected.

## Done when

- The new demo plays from the intro to Mara's reply in ten minutes, once by the autopilot with a clean report and once by the owner.
- Fight 1 comes home empty and fight 2 is won, in every run that follows the sheet, and the test of Decision 6 holds it.
- F5, F6, F7 and F8 work in every beat, and `--verify-checkpoints` prints thirteen `ok` lines.
- Sandbox opens as it did, apart from the length of a scan.
- The quick tests pass. The Medium and Slow tests and `tools/replay-diff.sh` are parked until mid-January, and each pull request says what it owes.
- The laptop holds both builds and a fallback video of each.

## Left to the builder

How a beat records two flags, the seed's name in the scenario, how a locked fighter is worded in the roster, the hints under the steps, and which directive art is
reused.
