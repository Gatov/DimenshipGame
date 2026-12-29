using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Programs;

namespace Dimenship.ShellModel.Launch;

/// <summary>
/// What the launch holoscreen draws and what a press on it asks (trip simulation spec, Decision 7). A launch
/// (<see cref="LaunchComposer"/>) and a simulation's setup are both one, so the screen that crews a simulation is the
/// screen that crews a launch, and a second screen cannot drift from the first.
/// <para>
/// The screen reads a setup as it reads a composer: a choice sets state here, a <see cref="Refresh"/> follows against the
/// latest snapshot, and the screen draws what the setup then says. A sentence both have and word differently is in
/// <see cref="Words"/>; what only a simulation shows, the screen draws only over a <see cref="SimulationComposer"/>.
/// </para>
/// </summary>
public interface ILaunchSetup
{
    /// <summary>The screen's title: <c>LAUNCH · PAD 1</c>.</summary>
    string Title { get; }

    /// <summary>The pad whose craft flies, <c>PAD 1</c>.</summary>
    string PadName { get; }

    /// <summary>What that pad is, for its craft's bays and hold; null for one the catalog or the vessel lost.</summary>
    FacilityArchetype? Dock { get; }

    /// <summary>The mission kinds on offer, a locked one included (<see cref="KindLock"/>).</summary>
    IReadOnlyList<MissionKind> Kinds { get; }

    MissionKind Kind { get; }

    /// <summary>The chosen kind's sites, a locked one included (<see cref="SiteLock"/>).</summary>
    IReadOnlyList<StratumDefinition> Sites { get; }

    StratumDefinition Site { get; }

    /// <summary>Why <paramref name="kind"/> cannot be chosen, or null. The kind already chosen may have one too (<see cref="SiteLock"/>).</summary>
    LaunchLock? KindLock(MissionKind kind);

    /// <summary>
    /// Why <paramref name="site"/> cannot be chosen, or null. <b>The site already chosen may have one</b>: a site can close while the screen is
    /// open over it, and it then stays chosen with its crew, and the setup is not <see cref="Ready"/>.
    /// </summary>
    LaunchLock? SiteLock(StratumId site);

    /// <summary>
    /// The ticks the location of <paramref name="site"/> is good for yet, or null where there is none to run out: a site that is always there, one
    /// with no good location, and every site of a setup that sends no craft.
    /// </summary>
    long? ExpiresIn(StratumId site);

    /// <summary>Chooses a kind; false, and no change, for one that cannot be chosen.</summary>
    bool ChooseKind(MissionKind kind);

    /// <summary>Chooses a site; false, and no change, for one that cannot be chosen.</summary>
    bool ChooseSite(StratumId site);

    /// <summary>One bay per bay of the craft, in bay order.</summary>
    IReadOnlyList<LaunchBay> Bays { get; }

    /// <summary>How many bays hold a bot.</summary>
    int Crew { get; }

    /// <summary>The bots the rail lists.</summary>
    IReadOnlyList<HangarBot> Stock { get; }

    /// <summary>The bots bay <paramref name="bay"/>'s picker lists (bays from 1), the bay's own among them.</summary>
    IReadOnlyList<HangarBot> BotsFor(int bay);

    /// <summary>Puts <paramref name="bot"/> in a bay, or empties it when null; false, and no change, when refused.</summary>
    bool Fill(int bay, BotId? bot);

    /// <summary>The programs bay <paramref name="bay"/>'s bot may fly.</summary>
    IReadOnlyList<ProgramRow> ProgramsFor(int bay);

    /// <summary>
    /// A program picked for a bay. A launch answers the command that gives it to the bay's bot, which the screen sends
    /// at once; a setup that changes nothing aboard records the pick itself and answers null.
    /// </summary>
    Command? ChooseProgram(int bay, ProgramId program);

    /// <summary>The trip the crew in the bays would fly, phase by phase.</summary>
    TripEstimate Estimate { get; }

    /// <summary>A line that stands in place of <see cref="LaunchWords.Consequence"/> when there is one, lit; null otherwise.</summary>
    string? MissionNote { get; }

    /// <summary>Whether the confirming press would do anything, which is when the screen enables it.</summary>
    bool Ready { get; }

    /// <summary>The copy that differs from one kind of setup to another.</summary>
    LaunchWords Words { get; }

    /// <summary>Reads the vessel off <paramref name="snapshot"/> and settles the bays against it.</summary>
    void Refresh(WorldSnapshot snapshot);
}

/// <summary>
/// The copy a setup gives the launch holoscreen, so the screen holds no sentence that speaks of launching, of the hangar
/// or of assembling: a simulation drawn with a launch's words would promise a craft that never leaves.
/// </summary>
/// <param name="Confirm">The confirming command, <c>CONFIRM LAUNCH</c>.</param>
/// <param name="Consequence">The line beside CANCEL, in the crew's number: what the confirming press will do.</param>
/// <param name="AddABot">An empty bay's words while something could fill it.</param>
/// <param name="NoneToAdd">An empty bay's words, and the picker's second line, while nothing could.</param>
/// <param name="NoBotFree">The picker's one greyed row when it has no bot to list.</param>
/// <param name="Headline">The sentence under the title, which says what the screen is for.</param>
/// <param name="Stock">The caption over the rail's list of bots.</param>
/// <param name="NoStock">That list's one line when it is empty.</param>
/// <param name="NothingAboard">The trip's line while every open bay is empty: there is nothing to promise yet.</param>
public sealed record LaunchWords(
    string Confirm,
    Func<int, string> Consequence,
    string AddABot,
    string NoneToAdd,
    string NoBotFree,
    string Headline,
    string Stock,
    string NoStock,
    string NothingAboard);
