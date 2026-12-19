# Dimenship demo: the presenter's page

Run the console build, `Dimenship.console.exe`, never `Dimenship.exe`, which prints nothing and gives no exit code.

## Before the meeting, on the laptop

In PowerShell, from the build folder:

1. `.\Dimenship.console.exe --headless -- --verify-checkpoints` prints fourteen `ok` lines.
2. `.\Dimenship.console.exe -- --rehearse --rehearse-out C:\rehearsal` plays the demo by itself. Read `C:\rehearsal\report.md`: exit 0 is clean, 1 has findings, 2 did not finish.
3. After step 2, which makes `C:\rehearsal`: `.\Dimenship.console.exe --write-movie C:\rehearsal\dimenship-demo.avi --fixed-fps 30 -- --rehearse --rehearse-out C:\rehearsal\movie` records the fallback video on this GPU. It needs about 1 GB free, and writes its own report to `C:\rehearsal\movie`, so step 2's stays.

Leave the laptop alone while steps 2 and 3 run: a real click or key lands in the run and changes what it measures.

The commands leave `--resolution` off: Settings opens at 1920x1080, the window you will present in. The report's Window line says what it ran at. To rehearse another size, add `--resolution WxH` before `--`.

## In the meeting

Start the build with the presenter switch, then press **Campaign** on the start screen:

```
.\Dimenship.exe -- --presenter
```

Without `--presenter`, Campaign is the player's game: F5 to F8 do nothing, and it reads and saves your own panel layout. The rehearsal's `--rehearse` sets it by itself.

## The keys

- **F5** resets this beat, **F6** goes back a beat, **F7** forward a beat, **F8** fast-forwards a wait to its end.
- **Space** pauses. **Enter** acknowledges a briefing or plate.
- Any key or click finishes a reveal that is still rising, and Enter then does not also acknowledge.
- **Esc** or CANCEL closes the launch screen without launching. Space does nothing while it is up.

## Beat by beat

The **Beat** number is this sheet's and the rehearsal report's. **On screen** is what the glass says, which is what you will be looking at: the directives count 1 to 8 and skip the plates, so from the lawyer on the two numbers differ.

| Beat | On screen | Target | What you do | Where F8 saves the wait |
| --- | --- | --- | --- | --- |
| 0 Intro | Plate, four drawings | 0:45 | Let the plate play its four drawings and sentences, then press Enter once | Nothing to wait for |
| 1 Build the first Launch Pad | DIRECTIVE 1 | 1:00 | Enter, Base Graph, click the dark Launch Pad 1 slot, BUILD, CONFIRM BUILD | Right after CONFIRM BUILD |
| 2 Assemble the extraction bot | DIRECTIVE 2 | 0:45 | Enter, Robotics, Extraction Bot, ASSEMBLE, CONFIRM ASSEMBLE | Right after CONFIRM ASSEMBLE |
| 3 Extraction mission | DIRECTIVE 3 | 1:00 | Enter, Base Graph, Launch Pad 1, LAUNCH. On the launch screen MINING, SHALLOW RIFT, CONFIRM LAUNCH. When home, UNLOAD TO HOLD | After UNLOAD. During the trip only to skip it |
| 4 The lawyer | Plate, Mara | 0:30 | Enter (this opens Investigation, which the launch screen shows locked until now) | Nothing to wait for |
| 5 Assemble the evidence bot | DIRECTIVE 4 | 0:45 | Enter, Robotics, Evidence Bot, ASSEMBLE, CONFIRM ASSEMBLE | Right after CONFIRM ASSEMBLE. The wait is about 142 seconds at ×5 without F8, most of it the reactor refining 7,500 kg of rock and changing over twice, so press F8 unless you are talking over it |
| 6 Program it | DIRECTIVE 5 | 0:45 | Enter. Programs opens on Corridor Watch. Read it through | Nothing to wait for |
| 7 Fail, debrief, fix, succeed | DIRECTIVE 6, then DEBRIEF · ATTEMPT 1 | 2:45 | Enter, Base Graph, Launch Pad 1, LAUNCH. On the launch screen INVESTIGATION, NATIVE STRATA · A DAY BEHIND, CONFIRM LAUNCH. The camera looks to the drone as it spots the bot, and the header reads ALARM. Enter on the debrief | During the trip only to skip it |
| 7, the fix | DIRECTIVE 7 | | Enter, Programs (Evidence Bot picked on the left). Press + ADD NEW RULE at the foot of the canvas. CONDITIONS tab: drag CONTACT onto the new rule's EVERY TICK (its defaults already read nearest hostile distance less than 25 m). ACTIONS tab: drag HOLD POSITION into the new rule's empty body | |
| 7, again | DIRECTIVE 7, then DEBRIEF · ATTEMPT 2 | | Base Graph, Launch Pad 1, LAUNCH again: INVESTIGATION, NATIVE STRATA · A DAY BEHIND, CONFIRM LAUNCH (the bot is back in the hangar). The bot holds still in the pillar's shadow while the drone passes, then the header reads RECORDING and the REC frame closes on the cleaner as she walks past. Enter on the debrief | During the trip only to skip it |
| 7, the lead | Plate, the corridor | | The recording's plate. Its button reads SUBMIT TO MARA: press Enter. There is no choice to make, and that is the point: a lead is never a guess | Nothing to wait for |
| 8 While Mara checks | DIRECTIVE 8 | 1:00 | Enter. The checklist's faint lines are suggestions; only "Mara's reply arrives" holds the beat. Robotics, Extraction Bot, ASSEMBLE, CONFIRM ASSEMBLE. Then Base Graph, Launch Pad 1, LAUNCH: MINING, SHALLOW RIFT, click bay 2's ADD A BOT, pick Extraction Bot, CONFIRM LAUNCH. When home, UNLOAD TO HOLD | After ASSEMBLE, and after UNLOAD until her reply comes. During the trip only to skip it |
| 9 Mara's reply | Plate, Mara | 0:30 | Let the plate play, then Enter. The demo ends here | Nothing to wait for |

Four trips fly, two to the Rift (42 s with one bot, 26 s with two) and two to the corridor (50 s each) at the demo's speed, and they are your time to talk. Mara answers on her own clock, 88 seconds of game time at the demo's speed after SUBMIT TO MARA, whatever you have done, so taking no suggestion only means waiting (or F8). If you take them, the crew is home a few seconds before she answers. The autopilot plays the whole demo in 5:22 with only reading pauses, so the rest of your ten minutes is talking.

The checklist for the directive you are on stands at the foot of the right-hand column, under the inspector, and ticks itself. The log in the console shows news in words; its VERBOSE button brings back every event in the kernel's terms, with the tick count on the status bar, if someone asks to see the simulation's own record.

## What to say

A draft, to put into your own words. It is here because the autopilot leaves about four minutes of the ten for talking, and the trips are when a publisher decides what the game is. Each block fits its trip.

**While the pad builds and the first bot is assembled (beats 1 and 2).** "Nothing here is scripted. BUILD placed an order; the factory is making the pad's unit from metal in the hold, and a line is carrying it across. The whole vessel runs like that: reactors, factories, storage, the lines between them. I supervise it; I do not place each piece."

**The first Rift trip (42 s).** "This is the loop the whole game stands on. I make a machine, I send it somewhere I cannot go, and what it brings back pays for the next machine. I cannot steer it once it leaves. The four sorties you are watching are the simulation's, not an animation played over it: the trip is as long as the work takes." Then the honest line, once, early: "Robotics and the bot's program say PREVIEW. They are where the game is going, and they are further behind than the vessel. The art and the music are placeholders."

**The lawyer (beat 4).** Let her sentence stand. Then: "That is the clock. A minute at home is a day here, so dawn at home is months for me. Long enough to build, send and fail."

**The first corridor trip (50 s, it fails).** "The program says two things: aim at the lab door, and come home with a recording. The recorder does the rest by itself: it walks the bot into reach and records. Watch the right of the corridor." When the camera turns to the drone: "There. Nothing in my program reacted to that."

**The debrief.** Read the last line aloud: "Spotted by the Security Drone at 20 m, at Corridor Corner, while the Evidence Collector was recording. No rule fired on a hostile." Then: "It does not tell me what to write. It tells me what my instruments saw: who, from how far, and that nothing reacted. My sensors see 30 metres and the drone sees 20, so a rule that reacts inside that gap is the fix, here and at any other site. And the next trip is the same night: the same drone, at the same second. The only thing that changes is what I wrote."

**The second corridor trip (50 s, it works).** "Same walk. Now, at 24 metres, it holds still in cover." When the drone leaves and the frame closes on the cleaner: "And that is what it was sent for." After the plate: "It is a lead, not evidence. In this world every record can be forged, and that is how I was framed. What a person saw cannot be. So the bot does not bring back proof; it brings back who to ask."

**While Mara checks, and the two-bot trip (26 s).** "This is the rest of the game in small. Her answer takes minutes at home and days here, and those days are mine: more bots, a crew of two brings the same load home in less time, a second pad, more sites. Strata a week and a month behind show the same night again, further back and less sure. Each answer from her opens the next question."

**Mara's reply.** Let it play. End on her last sentence, not on yours.

If you are asked what does not run yet: the programs of factories, reactors and launch pads run, and the player writes them in the Programs view. The bot's does not yet: the corridor's outcome is worked out from the program by a stand-in, a pure function of what you wrote, which is why the same program always gives the same trip. Programs the bots run are the next thing built.

## If something goes wrong

- A stuck wait: **F8**. A clock reading PAUSED under a trip: **Space**.
- A wrong turn: **F5**, then the beat again. A jump (F5, F6, F7) lands paused on the base graph: press **Space** to run. It puts back the program that checkpoint held, so your edits to Corridor Watch go.
- Lost: **F7** to the next beat.
- The build will not start: play `C:\rehearsal\dimenship-demo.avi`.
