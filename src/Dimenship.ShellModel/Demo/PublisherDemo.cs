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
/// The intro, the lawyer's words and the evidence fragment are the story's, and
/// <c>docs/Story v0.1.md</c> is where they are written and changed first: a sentence here is a copy
/// of one there, so the story cannot drift into code that nobody reads as a story. The lawyer's
/// words are not copied here: the beat reads <see cref="StoryPlates.Lawyer"/>, the plate the
/// Introduction plays when its first mining trip is home, so one sentence serves both.
/// </para>
/// <para>
/// The path is a loop. <c>corridor</c> sends the evidence bot out, <c>debrief</c> judges the trip by
/// the program it launched with, and a trip that was not recorded goes on to <c>fix</c>, which
/// sends the bot again and returns to <c>debrief</c>. Only a recording reaches <c>evidence</c>, so a
/// presenter whose first program is already right is never walked through a fix they did not need.
/// The beat list has no way to fail a presenter out of the demo: the loop ends when the program does.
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
            "The corridor needs a different kind of bot. Have the factory make an evidence bot.",
            new[] { new Objective("An evidence bot is assembled", d => Assembled(d.Snapshot, EvidenceBot)) },
            "Open Robotics, select Evidence Bot and press ASSEMBLE.",
            "loadouts/frames/surveyor_frame.svg"),

        Directive(5, "program", "Program it",
            new[]
            {
                "The evidence bot runs Corridor Watch: walk to the corridor, find the corridor corner, record, come home.",
                "Read it through before the bot goes.",
            },
            new[] { new Objective("Corridor Watch is open in Programs", d => d.ProgramOpen) },
            "Programs, then Corridor Watch in the list.",
            "demo/program_card.svg",
            opensProgram: CorridorWatch.Key),

        Directive(6, "watch", "Recover the evidence",
            "Send the evidence bot to the Native Strata · a day behind and bring the craft home.",
            new[]
            {
                new Objective("The evidence bot is in the hangar", d => Stock(d.Snapshot, Hangar, EvidenceBot) >= 1_000),
                new Objective("Launched to the Native Strata · a day behind", d => Undebriefed(d).Any()),
                new Objective("The craft is home", d => Undebriefed(d).Any(m => m.Phase == MissionPhase.Delivered)),
            },
            "Select Launch Pad 1 and press LAUNCH. On the screen choose INVESTIGATION and the Native Strata · a day behind, then CONFIRM LAUNCH.",
            "missions/scenes/native_day_behind.svg"),

        new Beat("debrief", BeatKind.Debrief, "", "Debrief", Array.Empty<string>(), Array.Empty<Objective>(),
            "In rule 3, add MISSION \u00b7 WAIT UNTIL CLEAR before RECORD.", Array.Empty<string>(),
            Next: d => d.LastDebrief?.Outcome.Kind == OutcomeKind.Recorded ? "lead" : "fix"),

        Directive(7, "fix", "Fix the program",
            "The debrief names the rule that fired. Change the program so the bot accounts for it, then send the bot again.",
            new[]
            {
                new Objective("Relaunched to the corridor", d => Undebriefed(d).Any()),
                new Objective("The craft is home", d => Undebriefed(d).Any(m => m.Phase == MissionPhase.Delivered)),
            },
            "Programs, Corridor Watch. Then LAUNCH on Launch Pad 1: INVESTIGATION, the Native Strata · a day behind, CONFIRM LAUNCH.",
            "demo/program_card.svg",
            next: _ => "debrief"),

        Plate("lead", new[]
        {
            "The archive kept the original: the door log that put me in Varn's lab was written three hours after he died.",
        }, "demo/evidence.svg"),
    };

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
    /// </summary>
    private static bool Assembled(WorldSnapshot snapshot, string bot) =>
        Aboard(snapshot, bot) && !RecipeOrder.UnderWay(snapshot, new ItemId(bot));

    private static bool RiftDelivered(WorldSnapshot snapshot) =>
        snapshot.Missions.Any(m => m.Site.Value == ShallowRift && m.Phase == MissionPhase.Delivered);
}
