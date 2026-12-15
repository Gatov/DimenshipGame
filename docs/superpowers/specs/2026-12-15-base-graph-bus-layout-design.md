# Base Graph Bus Layout — Design

Date: 2026-12-15
Status: Built

## Goal

Redraw the shipped vessel's base graph so its wiring reads at a glance and a new facility has an
obvious place to go. Resource Storage and the Hangar become **wide cards** that the facilities using
them stand directly above or below, so a link is a short straight stub rather than a route across
the vessel.

The owner's complaints, in their words: the layout is cramped, makes poor use of space, will be
difficult to extend, and the wiring is messy. Wiring is the one they singled out.

## Source material

- `docs/superpowers/specs/2026-08-01-base-graph-design.md`: the graph, its grid and its cards.
- `dimenship/scripts/ui/focus/CLAUDE.md`: the router, the four-row layout and why it was chosen.
- `dimenship/content/scenarios/default_vessel.json`: the placements and the 27 routes.
- A mockup shown to the owner on 2026-12-15 (full-width bars; the owner then asked for wide cards
  that do not span the page, which is Decision 2).

## Why today's wiring is messy

Traced through `GraphRouting.Route` on the shipped layout (18 drawn edges):

- **Cards that trade stand far apart.** Factory Alpha's treatment lines run the whole top row to
  the reactors. The Hangar takes a line from each factory but stands under the pads, so three lines
  leave by the right edge and come back along the bottom.
- **Resource Storage is one 220 px card with nine edges.** Five leave its left side, and five
  vertical legs share the 48 px gutter beside Launch Pad 1.
- **The grid is full round the hub.** A new facility has no cell that does not push lines through
  the pack, so each addition means solving the layout again.

The router is doing its job; the cards are in the wrong places, and a hub drawn as one small card
cannot be wired tidily wherever it stands.

## Goals

- Every hub link (Storage to a facility, a factory or pad to the Hangar) is one straight vertical
  stub.
- No crossings on the shipped vessel. Today's bound is 2.
- Adding a facility is one content entry: the next column in its row, with the wide cards one
  column longer. No existing card or line moves.
- No wider than today's 1292 px, and shorter than today's 632 px, so the fit zoom does not get
  worse.

## Non-goals

- Route lengths, the economy, the demo's checkpoints and the replay hashes. `lengthTicks` is
  authored distance and stays as it is, as it did for the four-row layout.
- Card anatomy for facilities, flow bands, belt pips, the selection halo, unbuilt chrome, the
  camera's rules. All unchanged.
- Player-authored layout, node dragging, a second deck, narrower facility cards. The owner expects
  one or two more pads, perhaps a research facility with no lines, and one or two facilities of
  undecided purpose; seven columns at today's card width holds that.

## Anti-goals

- **Wide cards drawn across the whole view.** The owner rejected full-width bars. A wide card spans
  the columns of the facilities that use it and no more.
- **A layout that only works for today's eleven cards.** If adding Launch Pad 3 needs anything but
  a content entry, the design has failed.
- **Moving the save or the kernel's behaviour for a change of drawing.**

## Approaches

**A. Regroup the cards on today's grid.** Factory Alpha beside the reactors, the Hangar beside the
factories. A content edit and the routing tests. It shortens the worst runs, but Storage stays a
nine-edge star on one card, the factory-to-hangar lines still go round something, and every new
facility reopens the puzzle. Rejected: it treats this vessel and not the cause.

**B. Storage and the Hangar as wide cards, facilities in rows against them.** The SCADA answer to a
hub. Costs a column span on a placement, a wide form for `StorageCard`, and router work for cards
that are not one cell wide. **Chosen by the owner**, with the wide cards sized to their users
(Decision 2) and not to the page.

**C. Keep the layout and widen the gutters by lane count.** Rejected early: it makes the graph
bigger without making any line shorter.

## Decisions

### 1. Two rows of facilities, each against the card it uses

```
 col:   0            1            2            3            4
 row 0  Reactor A    Reactor B    Extractor    (free)       Power
 row 1  [================ Resource Storage ================]
 row 2  Factory A    Factory B    Factory C    Pad 1        Pad 2
 row 3  [===================== Hangar =====================]
```

- Reactors and the extractor stand over Storage: they use it and nothing else on the hub.
- Factories and pads stand between Storage and the Hangar: each has a stub up and a stub (or, for a
  pad, its docking clamp) down.
- Factory Alpha stands in column 0 under Reactor Alpha, so its two treatment lines go round the
  left end of Storage, which is the short way. They are the only routes that bend.
- The factory chain (A-B, B-C) runs straight along row 2.
- Power has no lines and takes a top-row cell beside the free one. A research facility with no
  lines would take the free cell, or column 5 of the top row.

### 2. A wide card spans its users' columns, and grows with them

Storage and the Hangar each span columns 0 to 4 today, because their users do. The span is
**authored** on the placement, not derived, so the layout stays content and stays predictable.
Adding Launch Pad 3 at column 5 of row 2 means lengthening both spans to 5 in the same edit; a
loader check (Decision 4) refuses a placement whose stub would miss the card.

Nothing is drawn across the view: the wide cards end where the last user's column ends.

### 3. Wide cards are shorter than facility cards, and rows take their own height

A wide card lays its contents across, so it needs less height: a title and fill meter at the left,
then its items in columns (Storage), or its bots (Hangar). Target height about 72 px against a
facility card's 128. Row heights therefore differ by row, which `GraphGeometry` does not support
today (one `CellHeight`). The geometry gains a height per row kind; how it is expressed is the
builder's call, provided cells stay integers and `CellRect` stays the one place cells become
pixels.

With 40 px gutters that is 128 + 40 + 72 + 40 + 128 + 40 + 72 = 520 px tall, against 632 today, and
1292 px wide as today.

Storage's wide form shows more than `StorageCard`'s three visible items, as many as fit its span.
The Hangar's wide form keeps the existing rule: bots only, counted.

### 4. Placement gains a column span

`placement` in the scenario JSON gains an optional `span` (columns, default 1, at least 1), carried
on `Scenario` and `BaseGraphLayout`. It is placement, so it stays in content and never reaches a
save. Loader rules, collected like every other content error:

- No two placements overlap, counting spans.
- A route or clamp whose two ends are in adjacent rows, one of them a spanning card, must have its
  other end inside the span. This is the check that makes "add a pad, forget to lengthen the
  Hangar" a load error and not a line drawn sideways.

Whether the second rule is a loader error or a layout test on the shipped vessel is the builder's
call; a loader error is preferred because the vessel is content.

### 5. The router learns cards wider than a cell

`GraphRouting` today picks an edge's sides by comparing the two cards' x positions and spreads
ports about a side's centre. Handed the layout above it produces 13 crossings and 30 runs through
cards (measured), because a wide card's x and centre say nothing about where its user stands. The
rules it needs:

- **A card directly over or under another, within its span, is joined top to bottom**, whatever
  their x positions.
- **The port on the wide card sits on the user's own port x**, so the stub is vertical. Two edges
  between the same pair (Factory Beta's two feeds) sit `PortSpacing` apart about that x.
- **An edge to a card in a non-adjacent row goes round the nearer end of the wide card between
  them** (the treatment lines).

Routes for layouts with no wide card must not change: the existing routing tests keep passing
unedited, apart from the shipped-vessel fixture, which is rewritten to the new layout.
`OnTheShippedVessel_TheEdgesCrossAtMostAHandfulOfTimes` tightens to zero if the router reaches it;
if one crossing survives for a reason the builder can state, the bound is 1 and the reason goes in
the test's comment.

### 6. The treatment lines run in a lane margin left of column 0 and above row 0

Factory Alpha, Reactor Alpha and Storage's left end all start at x = 0, so "round the left end"
means a lane outside the cards, which nothing allows today: `GraphRouting`'s detour never passes
left of column 0 and `GraphGeometry.ContentSize` measures from the origin. The grid is therefore
offset by a lane margin on the left and on the top (about one gutter each; the exact figure is the
builder's), so no coordinate goes negative. Reactor Alpha's line uses the left lane; Reactor Beta's
goes up the left lane and over the top of Reactor Alpha, which is the route with no crossing.

The size goals count cards, not lanes, as they do today: the present vessel's cards are 1292 wide
and its hangar lines already run to x = 1321 in a gutter beyond the last column, which
`BaseGraphFocus.Routes` grows the content for. With both margins the new drawing is about 1340 by
560, still shorter than today's and within a lane of its width. If the fit step at 1080p drops
because of the left margin, the builder falls back to the gutter between rows 0 and 1 for Reactor
Beta's line, accepts the one crossing with Reactor Alpha's stub, and sets the bound to 1. (My call,
not the owner's: they approved the picture, in which both lines go round the left edge.)

### 7. Route lengths are not re-derived

As with the four-row layout: the schematic is a diagram, not a map to scale. The scenario's notes,
and the per-route notes that describe where cards "stand", are reworded to the new layout; no
`lengthTicks` changes.

## What is left to the builder

- How `GraphGeometry` expresses rows of different heights and spanning cells.
- The wide card's exact height and how many items Storage shows per span.
- Badges: the wide cards keep theirs (`2`, `6`); position on the card is free.
- Where the unplaced strip and `ContentSize` need adjusting for spans.
- Whether `GraphCamera.Steps`' 65% step, added for the old layout under the raised console, is
  still needed. Keep it unless a test shows it unreachable.
- Updating `dimenship/scripts/ui/focus/CLAUDE.md`, `dimenship/content/CLAUDE.md` and the scenario
  notes, all of which describe the four-row layout.

## Verification

- `dotnet test DimenshipGame.sln` green, including the rewritten shipped-vessel routing fixture and
  new tests for spans (loader), row heights (geometry) and wide-card routing.
- `tools/replay-diff.sh master` identical: no behaviour moved. Because `span` is an optional field,
  the base build should accept the new content; if it refuses an unknown field, use
  `--base-content` and say so.
- The demo's checkpoints still verify (`--verify-checkpoints`, fourteen `ok` lines) without being
  re-recorded.
- One run of the game for the owner to look at: the graph fitted on a 1080p window, with the
  inspector open, and under the demo's raised console. No visual claim is made before that.
