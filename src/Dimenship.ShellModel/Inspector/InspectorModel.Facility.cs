using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel.Computing;

namespace Dimenship.ShellModel.Inspector;

/// <summary>A built facility's rows: a Launch Pad's, a room's and a passive source's.</summary>
public sealed partial class InspectorModel
{
    /// <summary>
    /// A facility by where it stands. The icon name is the facility kind lowercased, as the card's is: the inspector and
    /// the card it was opened from must not name one kind two ways.
    /// </summary>
    private InspectorView Facility(WorldSnapshot snapshot, ExecutorState executor, bool verbose)
    {
        var rows = new Rows();
        var (subject, action, order) = executor switch
        {
            { Built: false } => Slot(rows, snapshot, executor, verbose),
            { Type: FacilityType.MissionDock } => (Pad(rows, snapshot, executor), null, null),
            _ => (Working(rows, snapshot, executor), null, null),
        };
        return rows.View(subject, executor.Label, $"FACILITY · {CatalogWords.FacilityKind(executor.Type)}",
            new("facility", executor.Type.ToString().ToLowerInvariant())) with
        {
            Action = action,
            Order = order,
            Queue = RoomReport.Queue(snapshot, catalog, executor.Id).Select(Line).ToList(),
            WayOut = WaitText.WayOut(snapshot, catalog, executor.Id),
        };
    }

    /// <summary>
    /// A task as its queue shows it. An order's does not say that it is the one in hand: its card marks that on its job. It says
    /// what it lacks and not whether somebody makes it, because one amount of a part may be coming and two orders lack it.
    /// </summary>
    private QueueLine Line(QueueRow row)
    {
        var output = JobRecipe.Of(catalog, row.Work).Output;
        var standing = new[]
        {
            row.ByProgram ? "BY PROGRAM" : null,
            row.ByProgram && row.InHand ? "NOW" : null,
            row.Lacks is { } lacks ? WaitText.Needs(lacks, catalog) : null,
        };
        return new QueueLine(
            row.Order,
            $"{_words.Item(output.Item)} {_words.Quantity(output.Item, row.Asked - row.Made)}",
            string.Join(" · ", standing.OfType<string>()));
    }

    /// <summary>
    /// A pad runs no schematic and is never queued work, so a factory's SETUP and RUN would read UNCONFIGURED and a
    /// dash for ever. What a pad has is its hold, the cargo a trip lands, and its controls, which say where its craft is.
    /// </summary>
    private InspectorSubject Pad(Rows rows, WorldSnapshot snapshot, ExecutorState pad)
    {
        Standing(rows, ExecutorCondition.For(snapshot, catalog, pad.Id), PadMissions.For(snapshot, pad.Id).UnderWay, pad);
        PowerDraw(rows, pad);
        MicroCores(rows, pad);
        rows.Heading("PAD HOLD", StorageIcon);
        Contents(rows, snapshot, pad.LocalStorage, presentOnly: true);
        return InspectorSubject.Pad;
    }

    private InspectorSubject Working(Rows rows, WorldSnapshot snapshot, ExecutorState executor)
    {
        var condition = ExecutorCondition.For(snapshot, catalog, executor.Id);
        Standing(rows, condition, null, executor);

        // The output's icon beside the recipe in words: the card draws the recipe in icons alone, and
        // this is where the player learns which icon is which.
        rows.Add("SETUP", StandingWords.Setup(condition, _words),
            icon: condition.Setup is { } setup && MadeBy(setup) is { } made ? ItemIcon(made) : null);
        PowerDraw(rows, executor);
        MicroCores(rows, executor);

        if (condition.Standing == ExecutorStanding.ChangingOver)
        {
            var elapsed = condition.ChangeoverTicksTotal - condition.ChangeoverTicksRemaining;
            rows.Add("CHANGEOVER", $"{elapsed} / {condition.ChangeoverTicksTotal} ticks", ColourOf(condition.Tone),
                ShellMath.Fill(elapsed, condition.ChangeoverTicksTotal), TimeIcon);
        }

        // Zero total means no run in progress, so the bar renders empty rather than dividing.
        var done = executor.RunTicksTotal - executor.RunTicksRemaining;
        rows.Add("RUN", executor.RunTicksTotal == 0 ? "—" : $"{done} / {executor.RunTicksTotal} ticks",
            fill: ShellMath.Fill(done, executor.RunTicksTotal), icon: TimeIcon);

        // What the run will deposit (U2): its inputs are already consumed, so until it lands this
        // is the one place that material is anywhere at all.
        if (executor.RunOutput is { } output)
        {
            rows.Add("OUTPUT", $"{_words.Item(output.Item)} {_words.Quantity(output.Item, output.Quantity)}", icon: ItemIcon(output.Item));
        }

        // A room's storage stands under its controls: what it is asked to make and the orders with work in it, then
        // the program that takes them. A passive source runs no program, and its standing run is the rows above.
        var room = executor.Room is not null;
        if (room)
        {
            rows.Controls();
        }

        rows.Heading("LOCAL STORAGE", StorageIcon);
        Contents(rows, snapshot, executor.LocalStorage);
        return room ? InspectorSubject.Room : InspectorSubject.Readings;
    }

    private ItemId? MadeBy(SchematicId setup) =>
        JobRecipe.FrameOf(setup) ?? (catalog.Schematics.TryGet(setup, out var recipe) ? recipe.Output.Item : null);

    /// <summary>
    /// STATUS, from the projection the card reads (U3), so the two never disagree about whether a facility is waiting or
    /// blocked. The icon is <see cref="StageIcons"/>' with the room's own wait, so a room waiting for a delivery and one
    /// missing material, both Waiting by standing, each show the icon its card shows.
    /// </summary>
    private static void Standing(Rows rows, ExecutorCondition condition, MissionState? underWay, ExecutorState executor)
    {
        var (status, tone) = StandingWords.Standing(condition, underWay);
        rows.Add("STATUS", status, ColourOf(tone), icon: StageIcons.For(condition, underWay, executor.Room));
    }

    private static void PowerDraw(Rows rows, ExecutorState executor) =>
        rows.Add("POWER", $"{Units.Format(executor.PowerDraw)} MW", icon: EnergyIcon);

    /// <summary>
    /// What it uses of the vessel's computer, its program's share beside the whole, so that a player who trims a program sees what that
    /// saved (micro-cores spec, Decision 9). With two decimals, since one step of a program is 0.05. No row on a vessel with no computer,
    /// and no share for a facility no program may touch.
    /// </summary>
    private static void MicroCores(Rows rows, ExecutorState executor)
    {
        if (executor.Cores is { } cores)
        {
            var program = executor.Program is null ? string.Empty : $" · PROGRAM {CoreText.Fine(cores.Program)}";
            rows.Add("MICRO-CORES", CoreText.Fine(cores.Total) + program, icon: ComputingServices.Icon);
        }
    }
}
