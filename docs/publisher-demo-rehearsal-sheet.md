# Dimenship demo: the presenter's page

Run the console build, `Dimenship.console.exe`, never `Dimenship.exe`, which prints nothing and gives no exit code.

## Before the meeting, on the laptop

In PowerShell, from the build folder:

1. `.\Dimenship.console.exe --headless -- --verify-checkpoints` prints twelve `ok` lines.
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

| Beat | Target | What you do | Where F8 saves the wait |
| --- | --- | --- | --- |
| 0 Intro | 0:45 | Let the plate play its four drawings and sentences, then press Enter once | Nothing to wait for |
| 1 Build the first Launch Pad | 1:15 | Enter, Base Graph, click the dark Launch Pad 1 slot, BUILD, CONFIRM BUILD | Right after CONFIRM BUILD |
| 2 Assemble the extraction bot | 1:00 | Enter, Robotics, Extraction Bot, ASSEMBLE, CONFIRM ASSEMBLE | Right after CONFIRM ASSEMBLE |
| 3 Extraction mission | 1:15 | Enter, Base Graph, Launch Pad 1, LAUNCH. On the launch screen MINING, SHALLOW RIFT, CONFIRM LAUNCH. When home, UNLOAD TO HOLD | After UNLOAD. During the trip only to skip it |
| 4 The lawyer | 0:30 | Enter (this opens Investigation, which the launch screen shows locked until now) | Nothing to wait for |
| 5 Assemble the evidence bot | 1:00 | Enter, Robotics, Evidence Bot, ASSEMBLE, CONFIRM ASSEMBLE | Right after CONFIRM ASSEMBLE |
| 6 Program it | 1:00 | Enter. Programs opens on Archive Retrieval. Read it through | Nothing to wait for |
| 7 Fail, debrief, fix, succeed | 3:00 | Enter, Base Graph, Launch Pad 1, LAUNCH. On the launch screen INVESTIGATION, NATIVE STRATA ARCHIVE, CONFIRM LAUNCH. Enter on the debrief | During the trip only to skip it |
| 7, the fix | | Enter, Programs, ACTIONS tab. Drag WAIT UNTIL CLEAR onto the top half of TAKE SAMPLE in rule 3, so it lands before it | |
| 7, again | | Base Graph, Launch Pad 1, LAUNCH again: INVESTIGATION, NATIVE STRATA ARCHIVE, CONFIRM LAUNCH (the bot is back in the hangar). Enter on the debrief and the evidence plate | During the trip only to skip it |

Three trips fly, one to the Rift (42 s) and two to the Archive (50 s each) at the demo's speed, and they are your time to talk. The autopilot plays the whole demo in 4:30 with only reading pauses, so the rest of your ten minutes is talking.

## If something goes wrong

- A stuck wait: **F8**. A clock reading PAUSED under a trip: **Space**.
- A wrong turn: **F5**, then the beat again. A jump (F5, F6, F7) lands paused on the base graph: press **Space** to run. It puts back the program that checkpoint held, so your edits to Archive Retrieval go.
- Lost: **F7** to the next beat.
- The build will not start: play `C:\rehearsal\dimenship-demo.avi`.
