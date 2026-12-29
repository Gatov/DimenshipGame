# The campaign intro and the lawyer's chat

Loaded when working under `dimenship/scripts/ui/intro/`. It draws on the projector glass (`dimenship/scripts/ui/glass/CLAUDE.md`), as the demo's briefings do (`dimenship/scripts/ui/demo/CLAUDE.md`).

These notes were moved out of the root `CLAUDE.md` to keep it small; a reference to another section ("the Gotchas", "the content pipeline", "the Godot shell", "above", "below") points to the nested file the root's *Where the detailed notes live* table names for it.

- **A new game of a scenario with an `intro` opens it as a story plate on rising glass**
  (`CampaignIntro`, `docs/superpowers/specs/2026-12-12-projection-panel-and-campaign-intro-design.md`,
  whose Part 1 projection panel this replaced and was never built). No shipped scenario has one
  since the Introduction was removed, so it shows only for content that adds one. The start screen
  offers Campaign, then Sandbox, then Settings and Quit, and records the
  press in `ShellLaunch` across `ChangeSceneToFile`, as `DemoSession` does; the driver starts a new game of
  `ShellLaunch.Playing`, and `ShellLaunch.TakeIntro()` answers true once
  per new game, so nothing records that the intro was seen. Campaign records the `campaign` scenario,
  which has no intro. The intro is the demo's glass and the demo's plate, not a copy of either: the
  scrim with its frost, a `GlassSlab`, `ProjectorGlass` under an empty `Projector` box, and a `PlateFrame` timed by
  `GlassPlateMotion`, with `GlassPace.First` on a new game and `Later` from the Vessel menu's
  *Introduction* (present only while the running scenario has one). It pauses the vessel and
  suspends the accelerators, and closing resumes neither the clock nor anything else; the settings
  menu's close keeps the keys suspended while the intro or a demo panel holds them. A press while
  it reveals finishes it, BEGIN or Esc closes it once whole, and its drawings are fitted to the
  centre view so the sentences still fit at 1280x720.
- **The lawyer's plate is `CampaignIntro` again, opened mid-campaign** (launch holoscreen spec, step C), telling a
  chat in place of paragraphs (a constructor of its own, taking `StoryChats.Lawyer`, the demo's own copy; its glass heading comes from
  the chat's kicker and title), and it
  opens only in a campaign with story locks that is not the demo's (Campaign's lawyer is its own beat),
  with three more parameters, which the intro's constructor fixes: `closeText` (`CONTINUE`, where the
  intro says `BEGIN`), `commandText` (`GO TO LAUNCH PAD`, a button before the close button that raises
  `Commanded` and then closes the plate as CONTINUE does; with it present the footer's gap widens, or the
  two buttons' corner brackets meet) and `note` (the footer's line, `VESSEL MENU › LAWYER'S REQUEST SHOWS THIS
  AGAIN` where the intro's names the Introduction; the wording is the implementer's and the owner's to
  change). **When it opens:** `ShellRoot.OfferLawyerPlate` is asked **every frame**, not on a new snapshot,
  because a trip that lands under the launch holoscreen or settings must wait for that to close and the
  clock may be paused by then, so no snapshot would come to ask again. It opens only when `LawyerRequest.Due`
  holds on the latest snapshot, the shell is not a demo's and not a rehearsal's, no new game's intro is
  still to open, the centre view has a size, no modal surface is up (`ShellActions.Modals.Any`) and it has not been offered before: the
  session guard `_lawyerOffered` is set when it opens and not saved, and without it a kernel refusal of
  the flag (content whose sites no longer wait for it) would reopen the plate every frame. It is held on
  `ModalLayer.Plate`, so the intro, the holoscreen and the plate cannot stack, and it pauses the vessel and holds
  the keys as the intro does; it does not switch the centre view. **On the first close, by either button
  or Esc, the shell records `RecordStoryFlag(lawyer_request)` through `ShellActions.Execute` (a refusal is
  a pushed warning), then releases the keys, then, if GO TO LAUNCH PAD was the
  button, calls `GoToLaunchPadRequested`**, in that order, so the day-behind site is open by the time the player
  reaches the pad. The Vessel menu lists *Lawyer's request* while the snapshot holds the flag, rebuilt on
  the menu's `AboutToPopup`, and it replays the plate at `GlassPace.Later` with `record` false: a replay
  records nothing, so the kernel is never asked twice and logs no refusal, and its GO TO LAUNCH PAD still
  works. The menu calls `OpenLawyerPlate` directly, as *Return to start screen* and *Quit* do, and not
  through a new `ShellActions` command. A Vessel popup already open when a trip lands lets the plate open
  under it, as the intro would.
