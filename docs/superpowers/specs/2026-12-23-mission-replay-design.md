# Any Mission Can Be Replayed From the Log: Design

Date: 2026-12-23
Status: Built, 2026-12-23. Approved by the owner in conversation the same day; the plan is
`docs/superpowers/plans/2026-12-23-mission-replay.md`.
It takes up the "mission replay" that `docs/design/mission-monitor.md` §9 left for later.

## Goal

A trip's line in the event log carries a link that plays the trip again, for every trip of the campaign.

## Source material

The owner, 2026-12-23, in conversation:

- "Event log should have a 'hyperlink' to open replay of any mission. This would allow replaying it and most
  importantly analyse it (in the future), probably even debug. But this future part - put it off in the ticket."
- "To replay the mission, the composition of the bots, programs, mission id and random seed used to generate
  environment should be enough. This should be very small subset, so, we probably can keep all."

Analysis and debugging are issue #115 and are not designed here.

## What exists

- Every mission is kept for the life of the campaign and saved: its site, pad, bots, bays, a whole copy of each bay's
  program, its launch tick and its random stream. In the demo's checkpoints that is 265 to 835 bytes a mission.
- `Resolver.RunOf` works a field trip's run out from that record and the catalog, and the snapshot carries it
  (`MissionState.Run`) for finished missions too.
- `TripClock` turns a mission and a tick into the moment `MissionFeedView` draws. Nothing on screen has a clock of its own.
- The journal keeps the last 512 events of every kind, and an idle vessel emits about 240 an hour. A launch's line is
  gone after about two simulated hours.

## Approaches

1. **Work the trip out again from its record, and play it through the feed that drew it live.** Chosen. Nothing new is
   saved and the replay cannot disagree with the trip.
2. Record frames or legs as the trip flies. Rejected: it stores what can be worked out.
3. Run the whole vessel again up to the tick. Rejected: it needs every command ever given.

## Decisions

1. **A `missions` filter in the event log lists every trip of the campaign**, one line each in launch order: launch time,
   pad, site, standing, link. It is built from the mission records (`TripLog`), so neither the journal's 512 events nor
   the log's 200 lines cuts it. It reads the same at info and verbose. Mixing old trips into the main log was rejected:
   they would stand among hours whose other news is gone.
2. **In the other filters, a launch's and a landing's line carry the same link** while they last.
   *Changed 2026-12-24 at the owner's word: a trip has one line there, as it ends, and only a landing's has the link. The
   launch is a line at the verbose level only, with no link. What happened on the trip is a list of its own, `MissionLog`,
   worked out from the mission's record like the replay and not saved. Where it is shown is not decided (#115).*
3. **The link says what the trip is now.** `REPLAY` on a trip that is home, `WATCH` on one still away, which features its
   pad's live feed. A cancelled or lost trip has none: a cancelled craft never left. A site with no scene has none.
4. **A replay plays in the Missions panel's main space**, headed `REPLAY`, with PLAY or PAUSE, its speed (×1, ×5, ×30, the
   vessel's own steps), a scrub bar and CLOSE. It opens playing at ×5, the speed the demo flies its trips at. At its end
   it stops, and the trip's report shows as after a landing. PLAY at the end starts again.
5. **It has its own clock** (`MissionReplay`), in whole milli-ticks. It runs while the vessel is paused and never touches
   the vessel. Pausing the vessel does not pause it.
6. **A replay holds the main space.** A launch meanwhile waits as a card marked News, a landing is not marked seen, and
   events are counted as unseen. Featuring any feed closes the replay: a card, a pad selected on the graph, or the demo
   featuring a trip. CLOSE goes back to the feed that was featured before.
7. **Nothing about a replay is saved.** It is parked on the monitor's model, so it survives a switch of console panel and
   goes with its world on a demo jump.
8. **From a log outside the Missions panel**, the link opens the console on the Missions panel first.

## Known limits

- **A replay is worked out with today's catalog.** Retuning a site, a bot or a craft changes how old trips replay.
  Accepted; #115 asks what debugging needs.
- **The seeded field (#97) must save the seed the field was made from.** `Mission.RngStream` is documented as the
  generator as it now stands, not the seed it started from. Nothing draws from it today.
- A trip that waited at the pad to unload lands in the replay at the tick it docked: the wait is the hold's, not the
  trip's.

## Not in this change

Analysis, comparison, rule-by-rule explanations, replays with a changed program (#115), a replay link anywhere but the log.
