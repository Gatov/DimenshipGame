using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.ShellModel;

/// <summary>
/// An icon by its domain and name under <c>res://assets/icons</c>, the pair the shell's <c>IconSlot.SetIcon</c>
/// takes. A pair rather than a bare name because a stage's icon is not always a status glyph: a held
/// order draws the pause control, and a missing material its item.
/// </summary>
public readonly record struct StageIcon(string Domain, string Name);

/// <summary>
/// The one table of which icon a stage is drawn with (the base graph icons spec, Decision 1). The base
/// graph's cards draw the icon in place of words that were cut short, and the inspector draws it beside
/// its words, which is where a player learns what each icon means; both read this table, so a card can
/// never show one icon for a stage the inspector teaches with another.
/// <para>
/// <c>status/alert</c> is deliberately absent: issue #94 gives it to the mark a room's card shows when
/// nothing will bring the material it is missing, and a stage drawn with it here would blunt that mark.
/// </para>
/// <para>
/// Nothing here throws. A member appended to a kernel enum later draws a quiet icon until it is placed,
/// where a throw would take a whole screen down mid-render.
/// </para>
/// <para>
/// It names icons and never draws one, so it lives here and not in the Godot project, where nothing could test it.
/// </para>
/// </summary>
public static class StageIcons
{
    private static readonly StageIcon Active = new("status", "active");
    private static readonly StageIcon Idle = new("status", "idle");
    private static readonly StageIcon Paused = new("control", "pause");
    private static readonly StageIcon Time = new("status", "time");
    private static readonly StageIcon Energy = new("status", "energy");
    private static readonly StageIcon Capacity = new("status", "capacity");
    private static readonly StageIcon Blocked = new("status", "blocked");
    private static readonly StageIcon Queue = new("status", "queue");
    private static readonly StageIcon Incoming = new("status", "incoming");
    private static readonly StageIcon Outgoing = new("status", "outgoing");
    private static readonly StageIcon Commissioning = new("status", "commissioning");
    private static readonly StageIcon Computer = new("facility", "computing");

    /// <summary>
    /// A built facility's stage. A pad with a craft under way is busy whatever its condition says (it
    /// runs no tasks, so the condition reads Idle for the whole trip). A room is read by its own wait,
    /// which tells waiting for a delivery from missing material where its standing calls both Waiting.
    /// Scrap a cancel left needs no case of its own: the room then reads goods leaving (outgoing) or a
    /// full storage, and the card's headline names the Scrap beside the icon. Anything else, the
    /// extractor included, is read by its standing.
    /// </summary>
    public static StageIcon For(ExecutorCondition condition, MissionState? underWay, RoomState? room)
    {
        if (underWay is not null)
        {
            return Active;
        }

        if (room is not null)
        {
            return For(room.Wait);
        }

        return For(condition.Standing);
    }

    /// <summary>The icon of the standing alone.</summary>
    public static StageIcon For(ExecutorStanding standing) => standing switch
    {
        ExecutorStanding.Working => Active,
        ExecutorStanding.ChangingOver => Time,
        ExecutorStanding.Waiting => Queue,
        ExecutorStanding.Throttled => Energy,
        ExecutorStanding.Held => Paused,
        ExecutorStanding.Blocked or ExecutorStanding.ProgramStuck => Blocked,
        _ => Idle,
    };

    /// <summary>
    /// An unbuilt slot's construction phase, or null for one nothing has planned: that line says whether BUILD would
    /// be accepted now (<c>READY TO BUILD</c>, <c>SHORT</c>, <c>CANNOT BUILD</c>; the card's
    /// <see cref="BuildVerdict"/>), which no phase icon says.
    /// </summary>
    public static StageIcon? For(ConstructionPhase phase) => phase switch
    {
        ConstructionPhase.Unplanned => null,
        ConstructionPhase.Queued => Queue,
        ConstructionPhase.ProducingUnit => Active,
        ConstructionPhase.InTransit => Incoming,
        ConstructionPhase.Blocked => Blocked,
        ConstructionPhase.Complete => Commissioning,
        ConstructionPhase.Waiting => Queue,
        ConstructionPhase.Held => Paused,
        _ => null,
    };

    /// <summary>
    /// A share of a room's time, drawn with the icon of the wait it counts, so the TIME rows teach the
    /// same icons the WAIT row and the card show.
    /// </summary>
    public static StageIcon For(UtilizationCategory category) => category switch
    {
        UtilizationCategory.Working => Active,
        UtilizationCategory.WaitingForDelivery => Incoming,
        UtilizationCategory.MissingMaterial => Queue,
        UtilizationCategory.StorageFull => Capacity,
        UtilizationCategory.Throttled => Energy,
        UtilizationCategory.SwitchingOver => Time,
        UtilizationCategory.Held => Paused,
        _ => Idle,
    };

    /// <summary>A room's wait alone, which the inspector's WAIT row draws beside the same words the card's tooltip carries.</summary>
    public static StageIcon For(RoomWait wait) => OfWait.TryGetValue(wait, out var row) ? row.Icon : Idle;

    /// <summary>
    /// The one short word a card's headline has for a wait, or null when it has none and shows an amount or the
    /// standing's own words. A card has no room for the wait's sentence, which stays in its tooltip and the inspector.
    /// </summary>
    public static string? ShortWord(RoomWait wait) => OfWait.TryGetValue(wait, out var row) ? row.Short : null;

    /// <summary>
    /// Whether a wait has a row of its own. <see cref="For(RoomWait)"/> draws one without as a room at rest rather than
    /// throw in a render, so a wait left out would look like nothing to see to; a test asks this of every wait instead.
    /// </summary>
    public static bool HasRow(RoomWait wait) => OfWait.ContainsKey(wait);

    private static readonly IReadOnlyDictionary<RoomWait, (StageIcon Icon, string? Short)> OfWait =
        new Dictionary<RoomWait, (StageIcon, string?)>
        {
            [RoomWait.None] = (Active, null),
            [RoomWait.NoOrders] = (Idle, null),
            [RoomWait.OrdersHeld] = (Paused, null),
            [RoomWait.WaitingForDelivery] = (Incoming, "DELIVERY"),
            [RoomWait.ChangingOver] = (Time, null),
            [RoomWait.MissingMaterial] = (Queue, null),
            [RoomWait.StorageFull] = (Capacity, null),
            [RoomWait.NoPower] = (Energy, null),
            [RoomWait.NoCores] = (Computer, "MICRO-CORES"),
            [RoomWait.GoodsLeaving] = (Outgoing, "LEAVING"),
            [RoomWait.NothingNeeded] = (Idle, null),

            // Only the player can end these, by changing the program, so none may look like a room at rest.
            [RoomWait.RecipeLocked] = (Blocked, "RECIPE LOCKED"),
            [RoomWait.NoLoadRule] = (Blocked, "FIX PROGRAM"),
            [RoomWait.SourceNotNamed] = (Blocked, "FIX PROGRAM"),
            [RoomWait.NoOrderedWorkRule] = (Blocked, "FIX PROGRAM"),
        };
}
