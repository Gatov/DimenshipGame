using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Story;

namespace Dimenship.ShellModel.Demo;

/// <summary>
/// The publisher demo's eleven beats (publisher demo spec, section 1): the one demo-specific part
/// of the director (D5), which owns no story of its own. The shell runs it only from the DEMO
/// entry (D10), never in a new campaign, so a player who starts a real game is not walked through
/// a script.
/// <para>
/// Almost every objective reads the snapshot, so it ticks from what the vessel did and not from a
/// button the player presses to say so. Two read the director's own observations instead, because
/// the snapshot cannot say them: <c>ProgramOpen</c> (the Programs view was on screen) and
/// <c>Debriefed</c> (a delivered trip was judged by the program it launched with). The ids it names are carried here as strings, as
/// <c>PowerCard</c>'s sink is, because this project names no content tree: a rename in content
/// fails the play-through test, which is where it should fail.
/// </para>
/// <para>
/// The intro, the lawyer's words, the lead and Mara's reply are the story's, and
/// <c>docs/Story v0.1.md</c> is where they are written and changed first: a sentence here is a copy
/// of one there, so the story cannot drift into code that nobody reads as a story. The lawyer's
/// words are not copied here: the beat reads <see cref="StoryPlates.Lawyer"/>, the plate the
/// Introduction plays when its first mining trip is home, so one sentence serves both.
/// </para>
/// <para>
/// The path is a loop. <c>watch</c> sends the evidence bot out, <c>debrief</c> judges the trip by
/// the program it launched with, and a trip that was not recorded goes on to <c>fix</c>, which
/// sends the bot again and returns to <c>debrief</c>. Only a recording reaches <c>lead</c>, so a
/// presenter whose first program is already right is never walked through a fix they did not need.
/// The beat list has no way to fail a presenter out of the demo: the loop ends when the program does.
/// </para>
/// <para>
/// After it the demo waits on Mara (demo design, Decisions 5 to 7). <c>lead</c> is the recording, and
/// its button, SUBMIT TO MARA, is a confirmation and never a choice: a lead is never a guess. The
/// director remembers the tick it was pressed, and <c>prepare</c> asks the player to build up while
/// she checks, with three suggested objectives it does not wait for and one it does, her reply,
/// which arrives <see cref="ReplyLagTicks"/> later whatever the player has done. <c>reply</c> is her
/// answer and her next request, and the demo ends on it, because the request is what the wait was for.
/// </para>
/// </summary>
public static class PublisherDemo
{
    private const string Dock = "dock_a";
    private const string DockHold = "dock_a_hold";
    private const string Hangar = "hangar";
    private const string ExtractionBot = "extraction_bot";
    private const string EvidenceBot = "evidence_bot";
    private const string ShallowRift = "shallow_rift";
    private const string NativeDayBehind = "native_day_behind";
    private const string MatterMix = "matter_mix";

    /// <summary>The beats, in the order the director walks them.</summary>
    public static IReadOnlyList<Beat> Beats { get; } = new[]
    {
        Plate("intro", new[]
        {
            "I was tuning the Dimenship when my AI cut in: Elias Varn was dead \u2014 a rival's engineer, once a friend \u2014 and every record said I killed him.",
            "Enforcement was already on its way. It gave me four minutes.",
            "I had one way out. I shifted \u2014 out of the world, into the void of a distant stratum where time runs slow, and every minute at home lasts a day.",
            "Here I can think. I can plan. I can't go back \u2014 but my machines can.",
        }, "demo/intro_1.svg", "demo/intro_2.svg", "demo/intro_3.svg", "demo/intro_4.svg"),

        Directive(1, "build_pad", "Build the first Launch Pad",
            "Nothing leaves this vessel without a pad to leave from. Build the first Launch Pad.",
            new[] { new Objective("Launch Pad 1 is built", d => Built(d.Snapshot, Dock)) },
            "Select the dark Launch Pad 1 slot on the base graph and press BUILD in the inspector.",
            "demo/launch_pad.svg"),

        Directive(2, "extraction_bot", "Assemble an extraction bot",
            "A mining trip needs a bot to do the mining. Have the factory make an extraction bot.",
            new[] { new Objective("An extraction bot is assembled", d => Assembled(d.Snapshot, ExtractionBot)) },
            "Open Robotics, select Extraction Bot and press ASSEMBLE.",
            "loadouts/frames/hauler_frame.svg"),

        Directive(3, "rift", "Send it to the Shallow Rift",
            "Launch the bot to the Shallow Rift and bring the Matter Mix into the hold.",
            new[]
            {
                new Objective("The bot is in the hangar", d => Stock(d.Snapshot, Hangar, ExtractionBot) >= 1_000),
                new Objective("Launched to the Shallow Rift", d => d.Snapshot.Missions.Any(m => m.Site.Value == ShallowRift)),
                new Objective("The craft is home", d => RiftDelivered(d.Snapshot)),
                new Objective("The Matter Mix is in the hold", d => RiftDelivered(d.Snapshot) && Stock(d.Snapshot, DockHold, MatterMix) == 0),
            },
            "Select Launch Pad 1 and press LAUNCH. On the screen choose MINING and the Shallow Rift, then CONFIRM LAUNCH. When the craft is home press UNLOAD TO HOLD.",
            "missions/scenes/shallow_rift.svg"),

        Plate("lawyer", StoryPlates.Lawyer) with { RecordsFlag = LawyerRequest.Flag },

        Directive(4, "evidence_bot", "Assemble an evidence bot",
            "Watching that night again needs a bot that can watch unseen. Have the factory make an evidence bot.",
            new[] { new Objective("An evidence bot is assembled", d => Assembled(d.Snapshot, EvidenceBot)) },
            "Open Robotics, select Evidence Bot and press ASSEMBLE.",
            "loadouts/frames/surveyor_frame.svg"),

        Directive(5, "program", "Program it",
            new[]
            {
                "The evidence bot runs Corridor Watch: it targets the nearest objective, the lab door, and its Evidence Collector walks it into reach and records what passes. Holding a recording, it comes home.",
                "Read it through before the bot goes.",
            },
            new[] { new Objective("Corridor Watch is open in Programs", d => d.ProgramOpen) },
            "Programs, then Evidence Bot in the list on the left.",
            "demo/program_card.svg",
            opensProgram: CorridorWatch.Key),

        Directive(6, "watch", "Watch the night again",
            "A stratum a day behind home still has the night Varn died to come. Send the evidence bot to watch the corridor outside his lab, and bring the craft home.",
            new[]
            {
                new Objective("The evidence bot is in the hangar", d => Stock(d.Snapshot, Hangar, EvidenceBot) >= 1_000),
                new Objective("Launched to the Native Strata · a day behind", d => Undebriefed(d).Any()),
                new Objective("The craft is home", d => Undebriefed(d).Any(m => m.Phase == MissionPhase.Delivered)),
            },
            "Select Launch Pad 1 and press LAUNCH. On the screen choose INVESTIGATION and NATIVE STRATA \u00b7 A DAY BEHIND, then CONFIRM LAUNCH.",
            "missions/scenes/native_day_behind.svg"),

        new Beat("debrief", BeatKind.Debrief, "", "Debrief", Array.Empty<string>(), Array.Empty<Objective>(),
            "+ ADD NEW RULE. Drop CONTACT on its EVERY TICK (nearest hostile distance less than 25 m) and HOLD POSITION under its THEN.", Array.Empty<string>(),
            Next: d => d.LastDebrief?.Outcome.Kind == OutcomeKind.Recorded ? "lead" : "fix"),

        Directive(7, "fix", "Fix the program",
            "The debrief says who saw the bot, from how far, and what the bot was doing. Change the program so the bot reacts in time, then send the bot again.",
            new[]
            {
                new Objective("Relaunched to the corridor", d => Undebriefed(d).Any()),
                new Objective("The craft is home", d => Undebriefed(d).Any(m => m.Phase == MissionPhase.Delivered)),
            },
            "Programs, Evidence Bot. Then LAUNCH on Launch Pad 1: INVESTIGATION, NATIVE STRATA \u00b7 A DAY BEHIND, CONFIRM LAUNCH.",
            "demo/program_card.svg",
            next: _ => "debrief"),

        Plate("lead", new[]
        {
            "In a stratum a day behind home, my bot watched that night again: the cleaner in the clip walked the corridor at 02:14, alone. Mara can ask her what she saw.",
        }, "demo/corridor.svg") with { CloseText = "SUBMIT TO MARA", SubmitsLead = true },

        Directive(8, "prepare", "While Mara checks",
            "Mara is putting the lead to the cleaner, at home. When she answers she will need something new, and nothing says what yet. Build up while you wait: mine, and assemble bots.",
            new[]
            {
                new Objective("A second extraction bot is assembled", d => SecondBotAssembled(d.Snapshot), Suggested: true),
                new Objective("Two bots sent to the Shallow Rift", d => CrewTrips(d.Snapshot, d.LeadSubmittedAt).Any(), Suggested: true),
                new Objective("The craft is home", d => CrewTrips(d.Snapshot, d.LeadSubmittedAt).Any(m => m.Phase == MissionPhase.Delivered), Suggested: true),
                new Objective("Mara's reply arrives", ReplyArrived),
            },
            "Robotics: ASSEMBLE an Extraction Bot. Then LAUNCH on Launch Pad 1: MINING, the Shallow Rift, put a bot in bay 2, CONFIRM LAUNCH.",
            "demo/launch_pad.svg"),

        Plate("reply", new[]
        {
            "Mara: \u201cThe cleaner remembers that corridor, and she was alone in it. The clip is out, and the Arbiter can't close at dawn. Now find me who sent the courier.\u201d",
        }, "demo/lawyer.svg"),
    };

    /// <summary>
    /// How long Mara takes to answer, in ticks from the press of SUBMIT TO MARA (demo design,
    /// Decision 6). Her clock and not the player's: the reply comes whatever the vessel has done, and
    /// it is tuned so a presenter who follows the suggestions brings the two-bot trip home a little
    /// before it. A constant and not a site's or a scenario's, because the wait exists only in the demo;
    /// the campaign's lag is the evidence spec's, not yet built.
    /// <para>
    /// Measured on the playthrough (<see cref="DemoPlaythrough"/>), which takes every suggestion: when
    /// it was tuned the lead was submitted at tick 1543 and the two-bot trip was home at 1896, 353 ticks
    /// on (a second bot assembled, then the 130-tick crew trip). Since the kilogram economy the lead goes
    /// in at 1458 and the crew is home at 1796, 338 ticks on, so the reply (1898) lands 102 ticks after
    /// it and the constant was kept. Since the demo places orders (room programs plan, Task 10) the lead
    /// goes in at 1709 and the crew is home at 2030, 321 ticks on, so the reply (2149) lands 119 ticks
    /// after it, and the constant was kept again. A presenter adds <see cref="PresenterTicks"/> (50)
    /// before ASSEMBLE, so 353 plus 50 plus 30 to spare, rounded up to ten, is 440, which is 88 seconds
    /// at the demo's ×5. A presenter who talks longer over the briefing gets her reply sooner against
    /// the trip, which the spec allows: the plate rises over the trip and the trip goes on. A content
    /// change that moves the gap moves this by hand, and
    /// <c>ThePlaythrough_BringsTheCrewTripHome_BeforeMarasReply</c> fails until it does.
    /// </para>
    /// </summary>
    public const long ReplyLagTicks = 440;

    /// <summary>
    /// The ticks a presenter spends between SUBMIT TO MARA and the fast-forwarded ASSEMBLE, which the
    /// playthrough does not: the wait's briefing rising and being read, then Robotics, the bot,
    /// ASSEMBLE and CONFIRM ASSEMBLE. The overlay does not pause the clock, which is still at the demo's
    /// ×5 from the fix trip, so at <c>PresenterPace.Calm</c> (a 6 s read and four presses of 0.8 s,
    /// about 10 s in all) it is 50 ticks. The final review found the first tuning had left it out, so
    /// the rehearsal's crew landed a few seconds after Mara's reply.
    /// </summary>
    public const long PresenterTicks = 50;

    /// <summary>
    /// Whether Mara has answered: <see cref="ReplyLagTicks"/> have passed since the lead was submitted.
    /// It lasts once it holds, as every objective must, because time only moves forward; and it is
    /// false before the lead, so no snapshot can reach her reply without SUBMIT TO MARA.
    /// </summary>
    public static bool ReplyArrived(DemoState state) =>
        state.LeadSubmittedAt is { } submitted && state.Snapshot.Tick >= submitted + ReplyLagTicks;

    private static Beat Plate(string id, string[] body, params string[] art) =>
        new(id, BeatKind.Plate, "", "", body, Array.Empty<Objective>(), null, art);

    /// <summary>
    /// A plate built from the story's shared copy (<see cref="StoryPlates"/>), which the campaign
    /// shows too: its sentences, and the drawing each names by <see cref="StoryArt.PathOf"/>. The
    /// plate's kicker and title are the campaign's glass's; a demo plate draws none, as before.
    /// </summary>
    private static Beat Plate(string id, ScenarioIntro plate) =>
        Plate(id, plate.Body.Select(p => p.Text).ToArray(), plate.Body.Select(p => StoryArt.PathOf(p.Art!)).ToArray());

    private static Beat Directive(int number, string id, string title, string body, IReadOnlyList<Objective> objectives, string hint,
        string art, Func<DemoState, string?>? next = null) =>
        Directive(number, id, title, new[] { body }, objectives, hint, art, next);

    private static Beat Directive(int number, string id, string title, string[] body, IReadOnlyList<Objective> objectives, string hint,
        string art, Func<DemoState, string?>? next = null, string? opensProgram = null) =>
        new(id, BeatKind.Directive, $"DIRECTIVE {number}", title, body, objectives, hint, new[] { art }, next, opensProgram);

    /// <summary>
    /// A director for the demo: these beats, judging trips to the Native Strata · a day behind by the
    /// stand-in resolver. The one place the two are put together, so the shell and the test that
    /// plays the demo through cannot build a director that judges differently.
    /// </summary>
    public static DemoDirector CreateDirector() =>
        new(Beats, new DebriefSource(new StratumId(NativeDayBehind), CorridorWatch.Resolve));

    /// <summary>
    /// The watch trips the director has not yet judged. "Undebriefed" is what lets the fix beat
    /// ask for a new launch: the first trip is still on the ledger and still delivered, and without
    /// the filter it would tick every objective of the beat the instant it opened.
    /// </summary>
    private static IEnumerable<MissionState> Undebriefed(DemoState d) =>
        d.Snapshot.Missions.Where(m => m.Site.Value == NativeDayBehind && !d.Debriefed.Contains(m.Id));

    private static bool Built(WorldSnapshot snapshot, string executor) =>
        snapshot.Executors.Any(e => e.Id.Value == executor && e.Built);

    /// <summary>What one storage holds of an item, present or held for a plan; none listed reads as none.</summary>
    private static long Stock(WorldSnapshot snapshot, string storage, string item) =>
        snapshot.Storages.FirstOrDefault(s => s.Id.Value == storage)?.Items.FirstOrDefault(i => i.Id.Value == item)?.Amount ?? 0;

    /// <summary>
    /// A bot is aboard when some storage holds a whole one or a craft carries one. Anywhere, not
    /// only in the hangar: the beat is about making it, and the next beat is about sending it.
    /// </summary>
    private static bool Aboard(WorldSnapshot snapshot, string bot) =>
        snapshot.Storages.Any(s => s.Items.Any(i => i.Id.Value == bot && i.Amount >= 1_000))
        || snapshot.Missions.Any(m => m.Manifest.Any(a => a.Item.Value == bot));

    /// <summary>
    /// A bot is assembled when one is aboard and no order for it is still under way
    /// (<see cref="RecipeOrder.UnderWay"/>), which is to say when ASSEMBLE's plan has carried it to
    /// the hangar and let it go. Aboard alone ticked while the bot still sat in the factory's buffer
    /// or on the line to the hold, held for the plan that made it. The next beat then opened on a
    /// bot the hold could not count as free stock, so the next order planned a second bot behind the
    /// first; F8 stopped where the first order finished, with the bot part-way onto the pad, and
    /// LAUNCH was refused; and the second order finished mid-flight, which pauses the driver and
    /// stood the trip still under the presenter.
    /// <para>
    /// It also lasts, which Aboard alone did not: the finished bot was whole in the buffer for one
    /// tick, and the next put half a unit of it on the line. F8 stops on the tick an objective first
    /// holds, and a running clock can advance once more before the shell hands the director a
    /// snapshot, so the director missed that tick and the beat stood still until the whole bot
    /// reached the hold. A bot the finished order has let go stays where it is until the presenter
    /// moves it.
    /// </para>
    /// <para>
    /// The demo places orders now (room programs plan, Task 10), and the rule reads them unchanged:
    /// a bot's order is under way until the room's return has landed it in the hangar, which is when
    /// the kernel counts it delivered and completes the order.
    /// </para>
    /// </summary>
    private static bool Assembled(WorldSnapshot snapshot, string bot) =>
        Aboard(snapshot, bot) && !RecipeOrder.UnderWay(snapshot, new ItemId(bot));

    /// <summary>
    /// Two whole extraction bots aboard with no order for one under way: <see cref="Assembled"/>'s
    /// rule for a second bot, counting the first wherever it is (<see cref="BotsAboard"/>), because
    /// the presenter may have sent it mining again before making the second.
    /// </summary>
    private static bool SecondBotAssembled(WorldSnapshot snapshot)
    {
        var bot = new ItemId(ExtractionBot);
        return BotsAboard(snapshot, bot) >= 2_000 && !RecipeOrder.UnderWay(snapshot, bot);
    }

    /// <summary>
    /// How much of a bot the vessel has, in milli-units: in its storages and in the manifest of every
    /// craft away. It lasts, since a bot sent is still counted in its craft and one landed is back in
    /// the hangar. A craft unloading is not counted, the one phase of <see cref="MissionPhases.IsUnderWay"/>
    /// left out: its bots land in the hangar in the tick it lands, and counting both would read one bot
    /// as two. The playthrough counts with it too, so it and the objective cannot disagree.
    /// </summary>
    internal static long BotsAboard(WorldSnapshot snapshot, ItemId bot) =>
        snapshot.Storages.Sum(s => s.Items.Where(i => i.Id == bot).Sum(i => i.Amount))
        + snapshot.Missions.Where(m => MissionPhases.IsUnderWay(m.Phase) && m.Phase != MissionPhase.Unloading)
            .Sum(m => m.Manifest.Where(a => a.Item == bot).Sum(a => a.Quantity));

    /// <summary>
    /// The Rift trips a crew of two or more flew after the lead went to Mara. The launch time is what
    /// keeps the rift beat's one-bot trip, still on the ledger and delivered, from ticking a line about
    /// a crew; the manifest is what keeps a later one-bot trip from doing so. The playthrough reads its
    /// crew trip here as well.
    /// </summary>
    internal static IEnumerable<MissionState> CrewTrips(WorldSnapshot snapshot, long? leadSubmittedAt) =>
        leadSubmittedAt is not { } submitted
            ? Enumerable.Empty<MissionState>()
            : snapshot.Missions.Where(m => m.Site.Value == ShallowRift && m.DepartedAtTick >= submitted
                && m.Manifest.Where(a => a.Item.Value == ExtractionBot).Sum(a => a.Quantity) >= 2_000);

    private static bool RiftDelivered(WorldSnapshot snapshot) =>
        snapshot.Missions.Any(m => m.Site.Value == ShallowRift && m.Phase == MissionPhase.Delivered);
}
