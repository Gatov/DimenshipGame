# What the Program Words Mean: Design

Date: 2026-12-31
Status: Built, 2026-12-31. The owner approved the shape ("build it as described"); what is marked **my call** was settled by the session that built it.

## Goal

The player can look up what every word of the program language means, in the game, at the place where programs are written.

## Source material

- The owner, 2026-12-31: "We don't have any way to give the player the list of keywords, like min, max, need etc."
- `docs/superpowers/specs/2026-12-18-facility-programs-design.md`, which made the words, and
  `docs/superpowers/specs/2026-12-25-tasks-book-their-material-design.md`, Decision 3, which says what a need is.
- `docs/superpowers/specs/2026-12-29-fighter-programs-worth-writing-design.md`, Decision 20: a word not found yet is shown nowhere.
- Issue #129, the review of the whole language, which may rename words.

## What was missing

The palette showed how each block reads and nothing said what it does. `need` reads as what storage is short of, and is not that: it is what all the tasks
lack, less what is being made or on its way. `min` was a choice inside a list on the JOB block, so a player had to place the block and open the list
to learn that there is such a word.

## Decisions

### 1. The column beside the rules shows BLOCKS or WORDS

WORDS lists every word a program of this kind may say, under headings, each with a sentence or two and a short example. It stands where the blocks do and in place of
them: a dozen sentences among the blocks would push the block wanted off the screen, and a window over the editor would hide the program being asked about.
Which of the two is shown is kept with the rest of the screen's choices, so it stays when the player looks at the vessel and comes back.

Words that are only choices in a list are on it as well: `exactly`, `min(need, n)`, `all`, `full run`, the kinds of target, their properties and the tactics. Items are
not, since the language has nothing to add to an item's name.

### 2. A block says what it means under the pointer

A block of the palette says its word's sentence. A block in a program says that and a sentence for what is picked in it, so `min(need, n)` is explained on the
line that says it. What stops the program from running is said first. A list on a block says what is picked in it
by itself, since the pointer over a list never reaches the block behind it.

### 3. The list is read off the blocks

A second list would one day offer a word the editor refuses, or miss one it has. Read off `ProgramBlocks`, the list hides what is still to be found with
no rule of its own. A test goes through every kind of program and fails for a word with no sentence.

### 4. An example is a program (my call)

It is a step of the language, printed as the game prints a program and checked as the vessel checks one. Written as text, it would go on teaching a spelling the language had dropped,
and #129 may drop some. It names a product this vessel can make.

### 5. The sentences are in code and not in content (my call)

The words are the kernel's, and so are the tactics' maneuvers and the properties, each worked out in code by its name. Editing the catalog cannot change what `strength` measures, so
a sentence in the catalog could only come to disagree. A kind or a property that content adds and nobody explained shows an empty sentence in the game, and fails the test.

### 6. Tooltips are solid everywhere (my call)

The engine's tooltip is half transparent, which a name survives and a sentence over other text does not. The shell's theme now gives every tooltip a solid box.

## Not part of this

- **`max`.** The language has no such word. Whether it wants one is for #129.
- A search box. The longest list, a fighter's, is about thirty words under six headings.
- The knowledge base of lore and explanations the owner spoke of on 2026-12-29 (`docs/superpowers/specs/2026-12-29-computer-scans-for-sites-design.md`).
  `ProgramWords` is where it would read the language's part from.
