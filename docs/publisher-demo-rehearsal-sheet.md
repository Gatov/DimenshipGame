# Dimenship demo: the presenter's page

Run the console build, `Dimenship.console.exe`, never `Dimenship.exe`, which prints nothing and gives no exit code.

## Before the meeting, on the laptop

In PowerShell, from the build folder:

1. `.\Dimenship.console.exe --headless -- --verify-checkpoints` prints thirteen `ok` lines.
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
- A chat plays by itself: the messages come one at a time, each long enough to read.
- Any key or click finishes a reveal that is still rising, and Enter then does not also acknowledge.
- **Esc** or CANCEL closes the launch screen without launching. Space does nothing while it is up.

## Beat by beat

The **Beat** number is this sheet's and the rehearsal report's. **On screen** is what the glass says, which is what you will be looking at: the directives count 1 to 8 and skip the plates and chats, so from the lawyer on the two numbers differ. The targets add up to 10:00 and come from the autopilot's rehearsals. **Beats 2, 6 and 8 have new presses since 2026-12-25, and beat 9 since 2026-12-27** (the replay, the lane and the simulation). The autopilot has played them, each beat inside its target, and nobody has yet played them by hand: play all four before you show the demo.

| Beat | On screen | Target | What you do | Where F8 saves the wait |
| --- | --- | --- | --- | --- |
| 0 Intro | Plate, four drawings | 0:30 | Let the plate play its four drawings and sentences, then press Enter once | Nothing to wait for |
| 1 Build the first Launch Pad | DIRECTIVE 1 | 0:30 | Enter, Base Graph, click the dark Launch Pad 1 slot, BUILD, CONFIRM BUILD | Right after CONFIRM BUILD |
| 2 Assemble the extraction bot | DIRECTIVE 2 | 0:45 | Enter, Robotics, NEW BOT, HAULER (beside FRAME), AUTO FIT, Mining rocks in its list, ASSEMBLE, CONFIRM ASSEMBLE | Right after CONFIRM ASSEMBLE |
| 3 Extraction mission | DIRECTIVE 3 | 1:15 | Enter, Base Graph, Launch Pad 1, LAUNCH. On the launch screen MINING, SHALLOW RIFT, CONFIRM LAUNCH. While the bot is out, click the EVENTS card in the console, read a line or two, and click the trip's card to come back. When home, UNLOAD TO HOLD | After UNLOAD. During the trip only to skip it |
| 4 Teach the pad to unload itself | DIRECTIVE 4 | 0:45 | Enter. Click Launch Pad 1, press PROGRAM: EMPTY, press + ADD RULE, drag IF this carries cargo into the rule, drag UNLOAD this into the IF, press APPLY. The checklist says how, one step at a time | Nothing to wait for |
| 5 The lawyer | Chat, Mara | 0:30 | Let the six messages play, then Enter (this opens Investigation, which the launch screen shows locked until now) | Nothing to wait for |
| 6 Assemble the evidence bot | DIRECTIVE 5 | 0:30 | Enter, Robotics, NEW BOT, SURVEYOR (beside FRAME), the TOOL box. In the side panel click High-Res Evidence Camera, which only highlights it, then press FIT HIGH-RES EVIDENCE CAMERA. The DEFENSE box, Camouflage, FIT CAMOUFLAGE. ASSEMBLE, CONFIRM ASSEMBLE. Fit both before you press: ASSEMBLE works without them, and makes a bot that cannot fly this trip | Right after CONFIRM ASSEMBLE. The wait is about 142 seconds at ×5 without F8, most of it the reactor refining 7,500 kg of rock and changing over twice, so press F8 unless you are talking over it |
| 7 Watch the night again | DIRECTIVE 6 | 1:45 | Enter, Base Graph, Launch Pad 1, LAUNCH. On the launch screen INVESTIGATION, NATIVE STRATA · A DAY BEHIND, CONFIRM LAUNCH; its foot says MISSION IS UPLOADED, and there is nothing to set. The bot comes out of a ripple, clamps to the ceiling and lights up as one more light. The header reads RECORDING · DISGUISED, the time runs fast to 02:14, and the REC frame follows the cleaner out of the lab, beneath the bot and to the stairwell door, which she opens, wedges with her mop and pushes her cart through | During the trip only to skip it |
| 7, the lead | Plate, the corridor | | The recording's plate. Its button reads SUBMIT TO MARA: press Enter | Nothing to wait for |
| 7, her answer | Chat, Mara | | Two messages, then Enter. The game runs on under it | Nothing to wait for |
| 8 While Mara checks | DIRECTIVE 7 | 1:15 | Enter. Robotics, NEW BOT, the first miner's name (HM-K8) beside COPY OF, ASSEMBLE, CONFIRM ASSEMBLE. Then Base Graph, Launch Pad 1, LAUNCH: MINING, SHALLOW RIFT, click bay 2's ADD A BOT, pick the other Hauler (HM-B3), CONFIRM LAUNCH. When home, the pad unloads the craft itself | After ASSEMBLE. During the trip only to skip it |
| 9 Teach the miners | DIRECTIVE 8 | 1:30 | Enter. **Why:** click the EVENTS card in the console, then REPLAY on the line of the trip that has just come home. On the lanes under the picture press the first diamond of a lane, which stops the replay (its line, under the pointer, reads HM-K8 AND HM-B3 SPLIT ROCK 1: 500 AND 200 KG), then the lane just left of it: the sentence under the lanes reads CUTTING ROCK 1 · FIND: sort by distance low first, first of 12. **Change:** Programs, Mining rocks under BOTS. Drag WHERE onto the upper half of SORT BY, set it to load, type 1600, Enter, APPLY. Both miners now keep your copy: its row reads NEW BOTS, HM-K8, HM-B3. **Try:** SIMULATE in the replay's row. Nothing needs setting, and the setup reads THIS FIELD 2:50 AS FLOWN 3:37: read the two times here. RUN SIMULATION, and watch the copies for a few seconds, not to the end. **Fly:** Base Graph, Launch Pad 1, LAUNCH: MINING, SHALLOW RIFT, both bots are already in. CONFIRM LAUNCH, which takes the console from the simulation. When home, point at the report's first line: HOME IN 2:29. LAST TRIP WITH 2 BOTS: 3:37 | Once the craft is home and the line is read, until her reply comes. During the trip only to skip it |
| 10 Mara's reply | Chat, Mara | 0:45 | Let the three messages play, then Enter. The demo ends here | Nothing to wait for |

Campaign continues with DIRECTIVE 9; the demo does not. After her reply the glass rises once more with *Teach the miners to share the field*: that is the campaign going on, and the place to stop presenting.

Four trips fly, three to the Rift (53 s with one bot, 43 s with two, which go for the same rocks and split them, and 30 s with the same two once they leave the small rocks) and one to the corridor (50 s) at the demo's speed, and they are your time to talk. Mara replies on her own clock, 186 seconds of game time at the demo's speed after SUBMIT TO MARA, whatever you have done. The glass waits for both her reply and the miners' second trip, so a slow lesson costs nothing.

The checklist for the directive you are on stands at the foot of the right-hand column, under the inspector, and ticks itself. The log in the console shows news in words; its VERBOSE button brings back every event in the kernel's terms, with the tick count on the status bar, if someone asks to see the simulation's own record.

## What to say

A draft, to put into your own words. It is here because the demo leaves you minutes for talking, and the trips are when a publisher decides what the game is. Each block fits its trip.

**While the pad builds and the first bot is assembled (beats 1 and 2).** "He left with the ship half built, because at home every section needed cranes and weeks. Here it weighs nothing, and the machines aboard can finish it. Nothing here is scripted. BUILD placed an order; the factory is making the pad's unit from metal in the hold, and a line is carrying it across. The whole vessel runs like that: reactors, factories, storage, the lines between them. I supervise it; I do not place each piece."

**The first Rift trip (53 s).** "This is the loop the whole game stands on. I make a machine, I send it somewhere I cannot go, and what it brings back pays for the next machine. I cannot steer it once it leaves. The flights you are watching are the simulation's, not an animation played over it: the trip is as long as the work takes. And it is not a camera. No picture comes back from out there, only the bots' logs, and the monitor redraws the trip from them." When you open EVENTS: "These are the logs." Then the honest line, once, early: "The art and the music are placeholders."

**The pad's program (beat 4).** "I have just done that by hand, and I do not want to do it again. So I tell the pad: if you carry cargo, unload it. That is a program, two lines of it, and the reactors and the factories run theirs the same way. What you read there is what runs."

**The lawyer (beat 5).** Say nothing while the messages play. Let "Why should I trust you?" stand for a moment. Then: "She has a clip of me in that corridor, and I have my word. A day at home is a month here, so dawn at home is ten days for me. Long enough to build something and send it."

**While the evidence bot is assembled (beat 6).** "There are strata that run behind home. In the nearest one, that night has not happened yet. So I do not argue about the clip. I send a machine to hang in that corridor and film who really walks it." As you fit the camera: "It is a bare frame until I fit it out. It has nothing to film with until I give it a camera." As you fit the camouflage: "And this is what makes it a ceiling light."

**The corridor trip (50 s).** "I send it with a mission uploaded and I watch. It was never going to fight anything: its whole job is not to be seen." When it lights up: "There. Count the lights: one of them is mine." When the frame closes on the cleaner: "And that is what it was sent for. She is alone. In the clip they have at home, I am walking beside her."

**The recording and her answer.** "It is not evidence, and Mara says so. In this world every record can be forged, and that is how I was framed. What a person saw cannot be. So the bot does not bring back proof; it brings back who to ask."

**While Mara checks, and the two-bot trip (43 s).** "This is the rest of the game in small. Her answer takes an hour at home and more than a day here, and that time is mine: more bots, a crew of two brings the same load home in less time."

**The miners' program (beat 9).** Before the replay, in the log: "Two bots, and it still took three and a half minutes. I do not have to guess why. Every trip in this log can be played again, and each bot says which rule sent it." On the mark and the sentence: "Both went for the nearest rock. It held 700 kilos, for two bots that carry 1,600 each." On the edit: "So I tell them: leave anything under 1,600 kilos." On the setup: "Before I spend a trip on it, the ship's computer flies it for me: the same rocks, the same two bots, only the program changed. Two fifty, against three thirty-seven." On the report: "A new field, so not the same number, but the same gain. That is my doing, and it stays done for every trip after this one."

**The Central Computing card, in any beat it is asked about.** "That is the ship's computer. It runs the simulations. Research is not installed yet."

**Mara's reply.** Let it play. The cleaner has a name, she is a witness, and Mara takes the case. The hearing is one day away, which is a month on the ship. End on her last message, not on yours.

If you are asked what does not run yet: the programs of factories, reactors and launch pads run, and the player writes them in the Programs view. An evidence bot flies a mission made for it, which the game says in two places as MISSION IS UPLOADED; mining bots run programs too, which the player writes in the same Programs view. Research is a card with nothing behind it: Central Computing shows it as NOT INSTALLED, and only its simulations run.

## If something goes wrong

- A stuck wait: **F8**. A clock reading PAUSED under a trip: **Space**.
- A wrong turn: **F5**, then the beat again. A jump (F5, F6, F7) lands paused on the base graph: press **Space** to run.
- Beat 9 running long: first do not watch the simulation (RUN SIMULATION, then straight to LAUNCH). If it is still long, leave the diamond out and press only a lane. Neither step holds the beat back: the checklist marks both *Suggested*.
- Lost: **F7** to the next beat.
- The build will not start: play `C:\rehearsal\dimenship-demo.avi`.
