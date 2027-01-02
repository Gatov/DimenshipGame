# The Craft and the Bots on the Base Graph: Design

Date: 2027-01-02
Status: Built. Approved by the owner on 2027-01-02 ("Approve, build it").
For: the base graph, and with it the publisher demo, PGC London, 18 and 19 January 2027. The owner chooses the build on 11 January.

## Goal

The demo is about a craft and its bots, and the main page shows neither. A Launch Pad is a card of words, and the hangar lists each bot as a 16-pixel
item icon, the same one for a miner and a fighter. When a crew leaves, its icons vanish and the rest move up, so nothing on the page says that two
fighters are out, or whose they were.

**Goals:** the craft seen on its pad, and seen to be away; each bot of the hangar seen as what it is built for; a bot that is away still in its place,
so a glance says who is out.

**Not goals:** a picture of the vessel's hull; a room that looks at work; any motion; any change to a card's size, to the routes, to a rule of the
kernel or to a save.

**What would make it a failure although it works:** a pad's line of text cut shorter than today; a card that says a craft is home while its words say
it is away; a hangar whose cells move as a crew comes and goes.

## Source material

The owner, 2027-01-02: "can we improve visuals on the main page - base graph ?", then "Craft and bots". On 2026-12-31: "let's not do visual changes
for the sake of visuals". The recording of 2027-01-01 (`build/rehearsal/bots-closer`), its frames measured. The picture of this design:
`docs/art/craft-and-bots-on-the-graph.png`. `dimenship/scripts/ui/focus/CLAUDE.md`, and `2027-01-01-bots-drawn-closer-design.md`, Decision 1.

## Approaches

Of what to improve: **the craft and the bots** (picked), a room that looks at work, and the vessel's hull round the rooms, which needs a drawing of the
vessel that nobody has made.

Of where the craft stands on a pad's card:

1. **In the place of the pad's icon, at its size** (picked). Nothing on the card moves or is cut.
2. **Large, at the card's right**, as the first sketch had it. Turned down on the measurements: a pad's mission line already fills the card and is cut
   today on the corridor's trip (`NATIVE STRATA · A DAY BEHIND · WOR…`), and a picture beside it would cut every trip's.
3. **Outside the card, docked in the gutter beside it.** The best look, and a new kind of thing on the graph: the router, the hit test and the fit
   would each need to know it. Too much to prove before the build is chosen.

## Decisions

1. **A built pad's icon is its craft.** A new small drawing of the craft, `craft_small`, on the 24-unit square of the small bots and made as they are
   (a lit body under a full edge), stands where the pad's icon stood, at the same 40 units. An unbuilt or bare pad keeps the pad's icon, and so does
   the inspector, where the icons are taught.
2. **The craft is lit at home and faint away.** Home is no trip under way, a launch being prepared, or unloading: the rule that already words
   `Craft away`. It is written once, beside those words (`StandingWords`), so the picture and the word cannot disagree.
3. **The hangar shows each bot's small picture over its name**, the one the Robotics roster shows (`BotArt.Glyph`): a miner's cone, a fighter's
   barrel, the Surveyor's bowl. It shows what a bot is for, which the item icon of its frame did not.
4. **A bot keeps its cell while it is away.** The card lists every bot that keeps a place in the hangar, in roster order: home, aboard a craft, at
   the site, or at a factory for a refit. One that is not in the hangar has a faint picture and a dim name, and the card's tooltip says where it is in
   Robotics' words (`HF-K8 · AWAY · PAD 1`). Who keeps a place is the kernel's own count (`HangarBots.Count`), answered by a projection beside it and
   tested there.
5. **Faint, and never dashed.** On this graph a dashed outline means not built yet. Faint already means not here: an unbuilt card's readings, and a
   miner that stays aboard. No new colour: lit is `Projection`, faint is `TextFaint`. **The name of a bot that is out is `TextDim`**, one step
   under a home bot's `TextPrimary`: the design said faint for the name too, and the first rehearsal showed a faint name cannot be read at the
   demo's 65 %, on the card whose point is to say who is out.
6. **The small silhouettes, not the drawings of 2027-01-01.** A cell's picture is about 22 pixels in the demo, and those drawings read from 32.
7. **Nothing moves.** A craft or a bot changes on the tick it leaves or lands. A shift drawn on a card would be motion for its own sake.

## Left to the builder

The picture's size in a cell (32 units fits the card's 72), and how a thumbnail stays sharp above the resting zoom. As built: 32 units, and a
glyph is rasterised at twice its slot, as the icons import at twice theirs.

## Not changed

The hangar's `33% FULL` is still what is in it now, so it counts the lit bots and not the cells. A new bot is refused by the places kept
(`HangarBots.Count`), which is the cells. Making the reading say that is a change of what a number means, and was not asked for.

## How it is checked

The quick tests of the four suites. Then an export, its thirteen checkpoints, and a rehearsal, with stills of the base graph set beside the recording
of 2027-01-01 at a launch, during a fight and at a landing. The Medium and Slow tests are parked until mid-January and will not be run.
