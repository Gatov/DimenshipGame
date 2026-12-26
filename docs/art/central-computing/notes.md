# Central Computing: mockup notes

Three variants of the Central Computing card and its side panel, drawn on 2026-12-26 for the owner to choose from,
before `docs/superpowers/specs/2026-12-26-central-computing-card-design.md` was written. The spec records which one
was chosen.

`mockup.html` draws all of them. Every colour is a `ShellPalette` token and every size a `ShellPalette` size; the
faces are the shell's three, read from `dimenship/assets/fonts`, so the file is opened from the repository. The icons
are the paths of `dimenship/assets/icons`, and `computing` (a chip with three pins a side) is the one drawn new, in
the same manner. `?only=strip`, `A`, `B` or `C` shows one section, which is how the four pictures were taken, at one
and a half times their size. Every figure is a placeholder: 64 PFLOPS and 0.5 MW.

| Picture | What it shows |
| :--- | :--- |
| `cards.png` | The three cards side by side at twice their size, and each as it might read while a simulation runs. |
| `A-instrument.png` | A on the base graph, its side panel, and the panel after SIMULATE is pressed. |
| `B-nameplate.png` | B on the base graph, its side panel, and the panel once Simulation exists. |
| `C-console.png` | C on the base graph, its side panel, and the projector glass a press raises. |
| `built-1920.png` | B as built, from the game: a new Sandbox at 1920 by 1080 with the card selected. |
| `built-1536.png` | The same at 1536 by 864. |

## A: Instrument

- **Idea:** Power's twin. Compute is a pool with a load, and the card reads `LOAD 0 PF` over a bar as the power card
  reads `DRAW`.
- **Panel:** five readings (CAPACITY, LOAD with its bar, FREE, POWER, RUNNING), then RESEARCH and SIMULATE side by
  side at the foot.
- **A stub, pressed:** both can be pressed, and the panel answers in one sentence under them.
- **It assumes** that work takes compute from a pool. Until something does, the bar stands at 0.

## B: Nameplate

- **Idea:** what the machine is and what it offers. The card's headline is the compute figure, with the power under
  it and one line a service with its state.
- **Panel:** the two figures large, one sentence on what the machine is for, then a box a service: its name, its
  state, a sentence on what it does, and its button.
- **A stub:** the button is off and its box says `NOT INSTALLED`, so nothing dead can be pressed. The day a service
  exists its state reads `READY` and its button is the panel's main command.
- **It assumes** least: no load, no meter and no screen of its own. A new service is one more box.

## C: Console

- **Idea:** what the machine is doing, and a door to it on the card. The headline is `IDLE` or `SIMULATING`, the two
  figures share a line, and SIMULATE stands on the card as PROGRAM does on a factory's.
- **Panel:** STATUS, COMPUTE and POWER as rows, LAST RUN, then SIMULATE and RESEARCH stacked.
- **A stub, pressed:** the projector glass rises, as for LAUNCH, with a plate that says what will be here and a CLOSE.
- **It assumes** that the Simulation opens on the glass, and that a run has a state and a history.
