# The PGC demo with its two fights, rehearsed

Status: Rehearsed by the autopilot on the exported build, 2026-12-31. Nobody has played it by hand yet. Design:
`docs/superpowers/specs/2026-12-30-pgc-demo-fights-design.md`.

The demo runs 6:08 against its ten minutes at the pace of a presenter who reads each panel once, and no beat is over its target. The report is CLEAN.

| # | Beat | Target | Run | Waiting on the game |
| --- | --- | --- | --- | --- |
| 0 | Intro | 0:30 | 0:12 | 0:07 |
| 1 | Build the first Launch Pad | 0:30 | 0:13 | 0:01 |
| 2 | Extraction mission | 1:15 | 1:02 | 0:44 |
| 3 | Teach the pad to unload itself | 0:45 | 0:14 | 0:00 |
| 4 | The lawyer | 0:30 | 0:20 | 0:15 |
| 5 | Assemble the evidence bot | 0:40 | 0:17 | 0:00 |
| 6 | Watch the night again | 1:45 | 1:18 | 0:55 |
| 7 | While Mara checks | 1:00 | 0:25 | 0:07 |
| 8 | Take the ship wreck | 0:55 | 0:39 | 0:24 |
| 9 | Find out why they ran | 1:45 | 1:08 | 0:25 |
| 10 | Mara's reply | 0:25 | 0:16 | 0:11 |
| | Total | 10:00 | 6:08 | |

## With the words said

At a natural talking pace (9 s a briefing, 6 s a plate, 1.5 s a press) the same demo takes 8:14, so there is room for a question. That run found two things, both changed:

- **Mara's reply came in as the second fight's craft landed** and covered the report while it was being talked about. Her clock was set for a presenter who only reads. It is now 1700
  ticks after the lead, not 1200, and a quicker presenter presses F8.
- **Two beats ran over by a few seconds**, the evidence bot and the ship wreck. Each target is ten seconds longer, taken from her reply, which plays in seventeen.

The video is recorded slower still (11 s, 8 s and 2.4 s), to be the ten minutes it was asked to be: 9:59. Its report names seven rows as over their targets, which is what that
pace does and not a fault of the demo. All 36 subtitles were read on stills: whole, over the picture they are about, and on a strip under the game, since on it they hid the report.
It is made by `tools/rehearse.sh build/rehearsal/pgc-video --movie --talk` and `python tools/subtitle-video.py build/rehearsal/pgc-video`.

## What was looked at

- **The checkpoints**: thirteen `ok`, exit 0, on the exported build.
- **Stills of the three new beats**, one every four seconds. No text is cut off or covered. SCAN FOR SITES stands whole above the lesson's checklist, with no room to spare: a
  step or a hint more in that checklist would push it under the fold.
- **The first fight** leaves one drone of four and nothing landed; the replay's sentence at the turn reads `HF-K8 · RETREATING · GO HOME: if armour is < 30 %`.
- **The simulation** reads 20 OF 20, AS FLOWN 12, and 10 BOT PARTS BROKEN, AS FLOWN 0.
- **The second fight** meets three drones, is won, lands 360 kg of scrap, and finds how the drones circle.
- **The keys**: a run that jumped to the new beats with F7, went back with F6 and pressed F5 on each of the three played all three to the end, so the lesson works from a
  checkpoint. After a jump the glass takes 1.5 s to rise and not 0.7 s, since the world is a new one.

## What is known and left

- The corridor trip logs `Invalid polygon data, triangulation failed` twice at most, from a thruster's flame of no length (`CovertStage.cs`). It is older than this change and nothing is seen of it.
- Four things only a campaign player can meet, and never the demo: the lesson's title, *Find out why they ran*, and its step *See why they came home* stand even over a won first fight; a
  player who took the line out before that fight is told that one of their rules sends bots home; after a crew is lost at the wreck the checklist does not say to build and scan again;
  and the last fight's hint does not say to scan again when the coordinates are used up, though the launch screen does.

## What was not run

The Slow and Medium tests and `tools/replay-diff.sh` are parked until the demo is shown (the owner's word). The seed, the scan's length and the bots aboard have changed since they last ran.
