using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.ShellModel.Story;

namespace Dimenship.ShellModel.Missions;

/// <summary>
/// Which events are news, and how one reads as a sentence: the Missions panel's events card and a
/// pad feed's ticker, the two places the console shows a single event to someone who did not ask for
/// the log.
/// <para>
/// News is what happened that the player did not just do and would want to know: a craft launched,
/// landed or called back, a facility built, a slot's space made ready, an order done or short, a plan left waiting, the story
/// moving on, a belt frozen with cargo it cannot put down. Routine work is not: a run, a haul, a
/// queued task, a claim, a switch-over, a wait for input. The card once counted and showed every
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
        EventCode.ExpeditionLaunched or EventCode.ExpeditionReturned or EventCode.ExpeditionCancelled => true,
        EventCode.FacilityBuilt or EventCode.PlanCompleted or EventCode.PlanUnplannable or EventCode.OrderCompleted => true,

        // A space made ready is hours of bulkheads finished and a slot that can be built in from now
        // on. Starting one is not: it is the CONFIRM PREPARE the player has just pressed.
        EventCode.SpaceReady => true,
        EventCode.AlertRaised or EventCode.StoryFlagRecorded => true,

        // A frozen belt is cargo it cannot put down, a fault. A facility with nothing it can start
        // is usually a wait for ore, which its own card already says.
        EventCode.AllTasksBlocked => e.Category == EventCategory.Logistics,
        _ => false,
    };

    /// <summary>
    /// <paramref name="e"/> in words, or null when it is not news. With <paramref name="about"/> the
    /// pad whose own feed shows the line, the pad is not named again: its header already says which
    /// pad it is.
    /// </summary>
    public static string? Sentence(SimEvent e, WorldSnapshot snapshot, ContentCatalog catalog, ExecutorId? about = null)
    {
        if (!IsNews(e))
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
            case EventCode.ExpeditionCancelled:
                return own ? $"Trip to {Site(e, snapshot, catalog)} cancelled" : $"{Executor(e.Subject, snapshot)}'s trip to {Site(e, snapshot, catalog)} was cancelled";
            case EventCode.FacilityBuilt:
                return own ? "Built" : $"{Executor(e.Subject, snapshot)} is built";
            case EventCode.SpaceReady:
                return own ? "Space ready" : $"{Executor(e.Subject, snapshot)}'s space is ready";
            case EventCode.PlanCompleted:
                return $"Order done: {Amount(e.Data.GetValueOrDefault("goal"), e.Subject, catalog)}";
            case EventCode.OrderCompleted:
                return Done(e, snapshot, catalog);
            case EventCode.PlanUnplannable:
                return $"Short: {Amount(e.Data.GetValueOrDefault("quantity"), e.Subject, catalog)} cannot be made";
            case EventCode.AlertRaised:
                return Waiting(e, snapshot, catalog);
            case EventCode.StoryFlagRecorded:
                return e.Subject == LawyerRequest.Flag ? "The lawyer asked for evidence" : "The story moved on";
            case EventCode.AllTasksBlocked:
                var line = snapshot.Transports.FirstOrDefault(t => t.Id.Value == e.Subject)?.Label ?? e.Subject;
                return $"{line} is blocked: its cargo cannot be put down";
            default:
                return null;
        }
    }

    private static string Executor(string id, WorldSnapshot snapshot) =>
        snapshot.Executors.FirstOrDefault(x => x.Id.Value == id)?.Label ?? id;

    /// <summary>The site of the mission an expedition event names, with its article: "the Shallow Rift".</summary>
    private static string Site(SimEvent e, WorldSnapshot snapshot, ContentCatalog catalog)
    {
        var mission = e.Data.TryGetValue("mission", out var id)
            ? snapshot.Missions.FirstOrDefault(m => m.Id.Value == id)
            : null;
        var label = mission is null ? null : catalog.Stratum(mission.Site)?.Label;
        return label is null ? "a site" : $"the {label}";
    }

    private static string Amount(long milliUnits, string item, ContentCatalog catalog) =>
        catalog.Item(new ItemId(item)) is { } definition
            ? $"{ItemQuantity.Short(definition, milliUnits)} {definition.Label}"
            : $"{Units.FormatCompact(milliUnits)} {item}";

    /// <summary>
    /// An order done, by its goal read off the snapshot's orders: the event carries the order's id and no
    /// item, because an event's data is numbers only. An order the book has since let go of reads plainly.
    /// </summary>
    private static string Done(SimEvent e, WorldSnapshot snapshot, ContentCatalog catalog)
    {
        var order = e.Data.TryGetValue("order", out var id)
            ? snapshot.Orders.FirstOrDefault(o => o.Id.Value == id)
            : null;
        return order is null
            ? "An order is done"
            : $"Order done: {Amount(order.Goal.Quantity, order.Goal.Item.Value, catalog)}";
    }

    private static string Waiting(SimEvent e, WorldSnapshot snapshot, ContentCatalog catalog)
    {
        var plan = e.Data.TryGetValue("plan", out var id)
            ? snapshot.Plans.FirstOrDefault(p => p.Id.Value == id)
            : null;
        return plan is null
            ? "An order is waiting behind another"
            : $"The order for {Amount(plan.Goal.Quantity, plan.Goal.Item.Value, catalog)} is waiting behind another";
    }
}
