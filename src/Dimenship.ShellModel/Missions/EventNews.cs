using System.Globalization;
using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Computing;
using Dimenship.ShellModel.Story;

namespace Dimenship.ShellModel.Missions;

/// <summary>
/// Which events are news, and how one reads as a sentence: the Missions panel's events card and a
/// pad feed's ticker, the two places the console shows a single event to someone who did not ask for
/// the log.
/// <para>
/// News is what happened that the player did not just do and would want to know: a craft
/// landed or called back, a bot in the hangar for the first time, a facility built, a slot's space made ready, an order done, the story
/// moving on, a site the computer found and the coordinates of one gone obsolete, a belt frozen with cargo it cannot put down. Routine work is not: a run, a haul, a
/// switch-over, a wait for input. An old plan short or left waiting was news too until the plans went
/// (room programs plan, Task 12). <b>A trip is news once, as it ends</b>: its launch was news too, and once the craft was
/// home the log had two lines a trip that opened the same replay. What happened on the way is <see cref="MissionLog"/>'s.
/// A pad's own ticker still says the launch (<see cref="IsPadNews"/>). The card once counted and showed every
/// event, so a quiet vessel read <c>76 NEW</c> over <c>RUN EXTRACTOR_01 task=0.001</c>, which is
/// the log's own line, in the log's own terms, with an id printed as a quantity. The log itself is
/// unchanged and still shows everything, because it is where an engineer goes to read the run.
/// </para>
/// <para>
/// A sentence names things by their labels (the pad's, the site's, the item's), read off the
/// snapshot and the catalog, never by ids. It carries no tick: the ticker sits under a header that
/// already says how long is left, and the card is about what happened, not when.
/// </para>
/// </summary>
public static class EventNews
{
    /// <summary>Whether <paramref name="e"/> is news (see the class remarks).</summary>
    public static bool IsNews(SimEvent e) => e.Code switch
    {
        EventCode.ExpeditionReturned or EventCode.ExpeditionCancelled or EventCode.ExpeditionLost => true,
        EventCode.FacilityBuilt or EventCode.OrderCompleted => true,

        // A space made ready is hours of bulkheads finished and a slot that can be built in from now
        // on. Starting one is not: it is the CONFIRM PREPARE the player has just pressed.
        EventCode.SpaceReady => true,
        EventCode.StoryFlagRecorded => true,

        // The one place a bot's name is said as it is given: from here on the vessel speaks of it by that name.
        EventCode.BotEnrolled => true,

        // A scan is started and then left to run, and its find goes out of date by itself: neither is anything the player has just pressed.
        EventCode.SiteFound or EventCode.LocationObsolete => true,

        // A frozen belt is cargo it cannot put down, a fault. A facility with nothing it can start
        // is usually a wait for ore, which its own card already says.
        EventCode.AllTasksBlocked => e.Category == EventCategory.Logistics,
        _ => false,
    };

    /// <summary>
    /// Whether the ticker of a pad's own feed says <paramref name="e"/>: the news, and the launch, which is not news to
    /// the log. Without it the ticker would say the last craft is home through the whole of the next trip.
    /// </summary>
    public static bool IsPadNews(SimEvent e) => e.Code == EventCode.ExpeditionLaunched || IsNews(e);

    /// <summary>
    /// <paramref name="e"/> in words, or null when neither the log nor a pad's ticker says it. With <paramref name="about"/> the
    /// pad whose own feed shows the line, the pad is not named again: its header already says which
    /// pad it is.
    /// </summary>
    public static string? Sentence(SimEvent e, WorldSnapshot snapshot, ContentCatalog catalog, ExecutorId? about = null)
    {
        if (!IsPadNews(e))
        {
            return null;
        }

        var own = about is { } pad && pad.Value == e.Subject;
        switch (e.Code)
        {
            case EventCode.ExpeditionLaunched:
                return own ? $"Launched to {Site(e, snapshot, catalog)}" : $"{Executor(e.Subject, snapshot)} launched to {Site(e, snapshot, catalog)}";
            case EventCode.ExpeditionReturned:
                return own ? $"Home from {Site(e, snapshot, catalog)}" : $"{Executor(e.Subject, snapshot)}'s craft is home from {Site(e, snapshot, catalog)}";
            case EventCode.ExpeditionLost:
                return own ? $"Crew lost at {Site(e, snapshot, catalog)}" : $"{Executor(e.Subject, snapshot)}'s crew was lost at {Site(e, snapshot, catalog)}";
            case EventCode.ExpeditionCancelled:
                return own ? $"Trip to {Site(e, snapshot, catalog)} cancelled" : $"{Executor(e.Subject, snapshot)}'s trip to {Site(e, snapshot, catalog)} was cancelled";
            case EventCode.FacilityBuilt:
                return own ? "Built" : $"{Executor(e.Subject, snapshot)} is built";
            case EventCode.SpaceReady:
                return own ? "Space ready" : $"{Executor(e.Subject, snapshot)}'s space is ready";
            case EventCode.OrderCompleted:
                return Done(e, snapshot, catalog);
            case EventCode.StoryFlagRecorded:
                return e.Subject == LawyerRequest.Flag ? "The lawyer asked for evidence" : "The story moved on";
            case EventCode.BotEnrolled:
                return $"{Bot(e, snapshot)} JOINED THE HANGAR";
            case EventCode.SiteFound:
                return $"{ComputingReport.Title} found {SiteOf(new StratumId(e.Subject), catalog)}";
            case EventCode.LocationObsolete:
                return $"The coordinates of {SiteOf(new StratumId(e.Subject), catalog)} are obsolete";
            case EventCode.AllTasksBlocked:
                var line = snapshot.Transport(new ExecutorId(e.Subject))?.Label ?? e.Subject;
                return $"{line} is blocked: its cargo cannot be put down";
            default:
                return null;
        }
    }

    /// <summary>The bot an enrolment names, by name: the event carries its id, and a bot lost since is named by the trip it was lost on.</summary>
    private static string Bot(SimEvent e, WorldSnapshot snapshot) =>
        (long.TryParse(e.Subject, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? BotNames.Of(snapshot, new BotId(id)) : null) ?? "A bot";

    private static string Executor(string id, WorldSnapshot snapshot) =>
        snapshot.LabelOf(new ExecutorId(id));

    /// <summary>The site of the mission an expedition event names, with its article: "the Shallow Rift".</summary>
    private static string Site(SimEvent e, WorldSnapshot snapshot, ContentCatalog catalog) =>
        MissionOf(e, snapshot) is { } mission ? SiteOf(mission, catalog) : NoSite;

    /// <summary>
    /// The mission an expedition event names, or null for an event that names none. Looked for from the
    /// newest: every trip of the campaign is listed, and the recent events name the last few of them.
    /// </summary>
    internal static MissionState? MissionOf(SimEvent e, WorldSnapshot snapshot)
    {
        if (e.Data.TryGetValue("mission", out var id))
        {
            for (var i = snapshot.Missions.Count - 1; i >= 0; i--)
            {
                if (snapshot.Missions[i].Id.Value == id)
                {
                    return snapshot.Missions[i];
                }
            }
        }

        return null;
    }

    /// <summary>A mission's site with its article, shared with <see cref="TripLog"/> so the log names a site one way.</summary>
    internal static string SiteOf(MissionState mission, ContentCatalog catalog) => SiteOf(mission.Site, catalog);

    private static string SiteOf(StratumId site, ContentCatalog catalog) =>
        catalog.Stratum(site)?.Label is { } label ? $"the {label}" : NoSite;

    private const string NoSite = "a site";

    private static string Amount(long milliUnits, string item, ContentCatalog catalog) =>
        catalog.Item(new ItemId(item)) is { } definition
            ? $"{ItemQuantity.Short(definition, milliUnits)} {definition.Label}"
            : $"{Units.FormatCompact(milliUnits)} {item}";

    /// <summary>
    /// An order done, by its goal read off the snapshot's orders: the event carries the order's id and no
    /// item, because an event's data is numbers only. An order the book has since let go of reads plainly. A refit is told
    /// by its bot, since its goal is one unit of the frame and would read as a new bot made.
    /// </summary>
    private static string Done(SimEvent e, WorldSnapshot snapshot, ContentCatalog catalog)
    {
        var order = e.Data.TryGetValue("order", out var id)
            ? snapshot.Order(new OrderId(id))
            : null;
        return order is null ? "An order is done"
            : BotOrder.Refitted(snapshot, order.Id) is { } bot ? $"{BotNames.Of(snapshot, bot) ?? "A bot"} was refitted"
            : $"Order done: {Amount(order.Goal.Quantity, order.Goal.Item.Value, catalog)}";
    }
}
