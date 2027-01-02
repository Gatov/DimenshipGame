# Dimenship demo: the presenter's page

Run the console build, `Dimenship.console.exe`, never `Dimenship.exe`, which prints nothing and gives no exit code.

## Before the meeting, on the laptop

In PowerShell, from the build folder:

1. `.\Dimenship.console.exe --headless -- --verify-checkpoints` prints thirteen `ok` lines.
2. `.\Dimenship.console.exe -- --rehearse --rehearse-out C:\rehearsal` plays the demo by itself. Read `C:\rehearsal\report.md`: exit 0 is clean, 1 has findings, 2 did not finish.
3. After step 2, which makes `C:\rehearsal`: `.\Dimenship.console.exe --write-movie C:\rehearsal\dimenship-demo.avi --fixed-fps 30 -- --rehearse --rehearse-out C:\rehearsal\movie` records the fallback video on this GPU. It needs about 1 GB free, and writes its own report to `C:\rehearsal\movie`, so step 2's stays.

Set the laptop's brightness to full: the picture is dark on purpose, and a dim screen loses it.

To learn the words, watch the demo with them as subtitles. In the repository, `tools/rehearse.sh build/rehearsal/pgc-video --movie --talk` plays it at the pace you present at and writes each line as it is said to `subtitles.srt`, and `python tools/subtitle-video.py build/rehearsal/pgc-video` burns them in, on a strip under the game. Change the words in the `.srt` and burn them in again without a new recording.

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
- **GO TO LAUNCH PAD**, beside ACKNOWLEDGE on the glass, does three steps in one: it acknowledges, opens the base graph and selects the pad. Other directives have the same button with another screen on it. The steps under it work too.
- A chat plays by itself: the messages come one at a time, each long enough to read.
- Any key or click finishes a reveal that is still rising, and Enter then does not also acknowledge.
- **Esc** or CANCEL closes the launch screen without launching. Space does nothing while it is up.

## Beat by beat

The **Beat** number is this sheet's and the rehearsal report's. **On screen** is what the glass says, which is what you will be looking at: the directives count 1 to 9 and skip the plates and chats, so from the evidence bot on the two numbers differ. The targets add up to 10:00. **Beats 7, 8 and 9 are new since 2026-12-30**: the autopilot has played them and nobody has yet played them by hand. Play them, and the rest, before you show the demo.

| Beat | On screen | Target | What you do | Where F8 saves the wait |
| --- | --- | --- | --- | --- |
| 0 Intro | Plate, four drawings | 0:30 | Let the plate play its four drawings and sentences, then press Enter once | Nothing to wait for |
| 1 Build the first Launch Pad | DIRECTIVE 1 | 0:30 | Enter, Base Graph, click the dark Launch Pad 1 slot, BUILD, CONFIRM BUILD | Right after CONFIRM BUILD |
| 2 Extraction mission | DIRECTIVE 2 | 1:15 | GO TO LAUNCH PAD, LAUNCH. On the launch screen MINING, SHALLOW RIFT, CONFIRM LAUNCH; the miner that was aboard is already in the bay. While the bot is out, click the EVENTS card in the console, read a line or two, and click the trip's card to come back. When home, UNLOAD TO HOLD | After UNLOAD. During the trip only to skip it |
| 3 Teach the pad to unload itself | DIRECTIVE 3 | 0:45 | Enter. Click Launch Pad 1, press PROGRAM: EMPTY, press + ADD RULE, drag IF this carries cargo into the rule, drag UNLOAD this into the IF, press APPLY. The checklist says how, one step at a time | Nothing to wait for |
| 4 The lawyer | Chat, Mara | 0:30 | Let the six messages play, then Enter (this opens Investigation, which the launch screen shows locked until now) | Nothing to wait for |
| 5 Assemble the evidence bot | DIRECTIVE 4 | 0:40 | Enter, Robotics, NEW BOT, SURVEYOR (beside FRAME), the TOOL box. In the side panel click High-Res Evidence Camera, which only highlights it, then press FIT HIGH-RES EVIDENCE CAMERA. The THRUSTER box, Hover Engine, FIT HOVER ENGINE. The DEFENSE box, Camouflage, FIT CAMOUFLAGE. ASSEMBLE, CONFIRM ASSEMBLE. Fit all three before you press: ASSEMBLE works without them, and makes a bot that cannot fly this trip | Right after CONFIRM ASSEMBLE. The wait is about 80 seconds at ×5 without F8, most of it the reactor refining 7,500 kg of rock and changing over twice, so press F8 unless you are talking over it |
| 6 Watch the night again | DIRECTIVE 5 | 1:45 | GO TO LAUNCH PAD, LAUNCH. On the launch screen INVESTIGATION, NATIVE STRATA · A DAY BEHIND, CONFIRM LAUNCH; its foot says MISSION IS UPLOADED, and there is nothing to set. The bot comes out of a ripple, clamps to the ceiling and lights up as one more light. The header reads RECORDING · DISGUISED, the time runs fast to 02:14, and the REC frame follows the cleaner out of the lab, beneath the bot and to the stairwell door, which she opens, wedges with her mop and pushes her cart through | During the trip only to skip it |
| 6, the lead | Plate, the corridor | | The recording's plate. Its button reads SUBMIT TO MARA: press Enter | Nothing to wait for |
| 6, her answer | Chat, Mara | | Two messages, then Enter. The game runs on under it | Nothing to wait for |
| 7 While Mara checks | DIRECTIVE 6 | 1:00 | Enter. Three orders, none of which waits for another. **Scan:** Base Graph, Central Computing, SCAN FOR SITES. **Mine:** Launch Pad 1, LAUNCH: MINING, SHALLOW RIFT, CONFIRM LAUNCH, with one bot. **Build:** Robotics, the fighter (HF-K8) in the list, CREATE COPY, ASSEMBLE, CONFIRM ASSEMBLE. When the craft is home, the pad unloads it itself | Once all three are given. Press it again until the glass rises |
| 8 Take the ship wreck | DIRECTIVE 7 | 0:55 | GO TO LAUNCH PAD, LAUNCH: COMBAT, SHIP WRECK, click bay 2's ADD A BOT, pick the other fighter, CONFIRM LAUNCH. Watch it: they run with one drone left, and the report opens with NOT WON · 91 % DAMAGE DEALT | Never. The fight is the beat |
| 9 Find out why they ran | DIRECTIVE 8 | 1:45 | Enter. **Scan first**, since it takes a minute: Base Graph, Central Computing, SCAN FOR SITES. **Why:** the EVENTS card in the console, REPLAY on the line of the fight. Press the lane of the bot that left first, where it turned back: the sentence under the lanes names the rule, GO HOME. **Change:** Programs, Fighting drones under BOTS. In the block IF armour is < 30 %, double-click the 30, type 15, press Enter, APPLY. Both fighters now keep your copy. **Try:** SIMULATE in the replay's row. Nothing needs setting: read the two lines of totals. RUN SIMULATION, look for a few seconds, and go on. **Fight:** Base Graph, Launch Pad 1, LAUNCH: COMBAT, SHIP WRECK, both are already in, CONFIRM LAUNCH. When home, the report opens with WON; then read its last lines: what landed, and what they learnt | If the scan has not ended when you reach the launch. Once the craft is home and the report is read, until her reply comes |
| 10 Mara's reply | Chat, Mara | 0:25 | Let the three messages play, then Enter. The demo ends here | Nothing to wait for |

Campaign continues with DIRECTIVE 9; the demo does not. After her reply the glass rises once more with *Send two miners to the Rift*: that is the campaign going on, and the place to stop presenting.

Five trips fly: two to the Rift with one bot, one to the corridor (50 s), and two fights (24 s each, and 5 s less or more), all at the demo's speed, and they are your time to talk. Mara replies on her own clock, 340 seconds of game time at the demo's speed after SUBMIT TO MARA, whatever you have done, so press **F8** once you have said what the second fight brought. The glass waits for both her reply and the second fight, so a slow lesson costs nothing.

**Never send a second mining trip, and never launch a fight twice, before the lesson.** The swarm is drawn as the craft launches, from a number each launch to the Rift or the wreck takes in turn. One launch more, and the first fight may be one they win: the glass then says so in other words and the lesson still works, but "Two drones down, one left" is no longer true. If it happens, press **F5** on the beat, which puts back the vessel as the beat began.

The checklist for the directive you are on stands at the foot of the right-hand column, under the inspector, and ticks itself. The log in the console shows news in words; its VERBOSE button brings back every event in the kernel's terms, with the tick count on the status bar, if someone asks to see the simulation's own record.

## The pitch, before the demo

A draft of 2026-12-31, to put into your own words. It is not in the rehearsal video. In it, *home* is always the world he fled; a bot comes *back*.

**One line.** "I can't go back, but my machines can."

**In about 36 seconds.** "Dimenship is a control-room strategy game for PC. You are an engineer framed for murder by forged records, hiding in a parallel world. Going home means arrest, so you build robots, program them with plain if-then rules, and send them out: to mine, to fight rogue drone swarms, and to versions of home that run behind it, to watch the night of the murder and what led to it. You never steer them. When they fail, the replay shows which rule did it. You fix one line and send them again."

**With a minute, add any of these.**

- *It is not time travel.* "It is not time travel and it is not home. It is a neighbouring version that runs behind. Nothing is ever out of reach, but the further back I look, the further I send them, the more it costs, and the less that world matches mine. So what a machine sees is a lead, never proof."
- *The clock.* "Every month I spend building out here is a day at home, and that night is a day further away."
- *The ship.* "That is what drives the ship: every step further back needs more power and a better pad."
- *Rogue AI.* "Out there are ships nobody ever crewed, guarded by drones whose AI nobody controls any more. You beat them with a better program and bring their tactics back."
- *Hard science fiction.* "The world has a short list of rules that are never broken, and each one is something you play with." This is safer than *based on physics*, which a listener can challenge, and the list is written down (`docs/design/world-rules.md`, section 8).

**If you are asked.**

- *Why does he not go home?* He would be arrested, and nothing he has would be heard.
- *Why does he not stop the murder?* It is another version of home. His Varn is already dead.
- *Why does he not go and watch himself?* Another version of him is there, and the pull keeps him out.
- *Is it only for programmers?* No. A bot flies a ready program from the start, a better one can be found, and a player who wants to changes a block or writes their own.
- *Is the case something you play?* Today one evidence trip flies, to a day behind, on a mission made for the bot. The Case Board and the trips further back are not built.

The ask of the publisher, and the two or three games you compare it with, are yours to add. Check any sales figure before you quote it.

## What to say

A draft, to put into your own words. The rehearsal video has these words as subtitles, each where it is said here. They take about three minutes of the ten, so there is room to breathe and to answer a question. Say nothing over the intro, the lawyer's messages and Mara's reply: the room is reading.

**1, the first Launch Pad.** On the glass: "He left with the ship half built. At home every section needed cranes and weeks. Here it weighs nothing, and the machines aboard can finish it." As you press BUILD: "I place an order. The factory makes the parts and a line carries them across. I supervise. I do not place each piece."

**2, the Rift.** On the glass: "This is the loop the game stands on. I send a machine somewhere I cannot go, and what it brings back pays for the next one." While it flies: "I cannot steer it once it leaves. What you see is the simulation, not an animation played over it." In EVENTS: "And it is not a camera. Only the bots' logs come back, and the monitor redraws the trip from them."

**3, the pad's program.** On the glass: "I have just done that by hand, and I do not want to do it again. So I tell the pad: if you carry cargo, unload it." With the two blocks in place, before APPLY: "That is a program, two lines of it. What you read there is what runs."

**4, the lawyer.** Nothing. Let "Why should I trust you?" stand for a moment.

**5, the evidence bot.** On the glass: "She has a clip of me in that corridor, and I have my word. But in a stratum that runs a day behind, that night has not happened yet." At the TOOL box: "It needs a camera, and something to hold it up. And the last part makes it pass for a ceiling light."

**6, the corridor.** As it leaves: "It was never going to fight anything. Its whole job is not to be seen. Count the lights: one of them is mine." On the recording: "She is alone. In the clip they have at home, I am walking beside her." On her answer: "It is not proof. Every record can be forged; that is how I was framed. What a person saw cannot be. So the bot brings back who to ask."

**7, while she checks.** On the glass: "Her answer takes an hour at home and more than a day here, and that time is mine." After CONFIRM ASSEMBLE: "The computer looks for a wreck, the miner flies, the factory copies my fighter. Three orders, and the ship works by itself."

**8, the ship wreck.** On the glass: "Now something that fights back." During the fight: "I gave my orders before they left. From here I can only watch."

**9, why they ran.** On the glass: "Two drones down, one left, and they came home with nothing. I was not there, so I ask." At the lane: "Go home if armour is under thirty percent. They were not beaten. I told them to run." As you type 15: "So I lower it. Fifteen." On the setup: "Before I risk them again, the computer flies twenty swarms. Eleven wins of twenty as they were. Eighteen now. And ten broken parts where there were three: it has a price, and I see it before I pay it." As they leave: "The same bots, the same guns, one number lower." On the report: "They won. And they bring back more than metal: the way the drones fly. My fighters can learn it."

**10, Mara's reply.** Nothing. The cleaner has a name, she is a witness, and Mara takes the case. End on her last message, not on yours. The talk starts here, and this is the place to say, once: "The art and the music are placeholders." The start screen says it too.

**The Central Computing card, in any beat it is asked about.** "That is the ship's computer. It runs the simulations, and it searches the news of a faster world for ships that were lost."

If you are asked what does not run yet: the programs of factories, reactors and launch pads run, and the player writes them in the Programs view. An evidence bot flies a mission made for it, which the game says in two places as MISSION IS UPLOADED; mining bots run programs too, which the player writes in the same Programs view. No voice speaks of the scan or the fights yet: the ship's own AI, who will, is not in the game.

## If something goes wrong

- A stuck wait: **F8**. A clock reading PAUSED under a trip: **Space**.
- A wrong turn: **F5**, then the beat again. A jump (F5, F6, F7) lands paused on the base graph: press **Space** to run.
- Beat 9 running long, in this order: read the simulation's setup and do not run it; press the lane and nothing else on the replay; and last, stop after APPLY and say the second fight ("Eighteen of twenty") without flying it. The first two hold nothing back: the checklist marks both *Suggested*. The third leaves the beat open, so press **F7** to go to her reply.
- Lost: **F7** to the next beat.
- The build will not start: play `C:\rehearsal\dimenship-demo.avi`.
