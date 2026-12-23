using System;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Godot;

namespace Dimenship.Ui;

/// <summary>One production facility: what it is set up for, what it is doing, and how far in.</summary>
public sealed partial class ExecutorCard : NodeCard
{
    /// <summary>
    /// What a facility that is not a room has to say on its queue line: what it makes, for one set up
    /// for a recipe (the extractor's standing order, <c>MAKES VOID DUST</c>), and nothing for one that is
    /// not (a Launch Pad). It once counted TASKS QUEUED, which on the extractor was its one standing
    /// order for ever and on a pad was 0 for ever, since nothing in play queues work any more (ruling R31,
    /// Task 12 fix round 1).
    /// </summary>
    private static string Standing(ExecutorState executor) =>
        executor.Configured is { } recipe ? $"MAKES {Labels.Makes(recipe)}" : string.Empty;

    private readonly ExecutorId _id;
    private readonly StorageId _buffer;

    /// <summary>
    /// Whether the inspector can build this slot: its archetype names a construction unit. Read once, because it is
    /// content and a slot's archetype never changes.
    /// </summary>
    private readonly bool _buildable;

    /// <summary>The order BUILD would place for this slot, null for one that cannot be built; content, so read once.</summary>
    private readonly ConstructionOrder? _construction;

    /// <summary>
    /// Plans an order as BUILD would (<see cref="ShellContext.PlanOrder"/>), or null before the graph is mounted. The
    /// card quotes its own build with it while it is unordered, so the player sees which slots can be built now
    /// without selecting each (<see cref="BuildVerdict"/>, issue #80).
    /// </summary>
    private readonly Func<OrderRequest, OrderPlan?> _planOrder;

    private IconRow _detail = null!;
    private RecipeRow _recipe = null!;
    private Label _queue = null!;
    private CardMeter _run = null!;
    private CardGauge _hold = null!;
    private ProgramButton _program = null!;

    public ExecutorCard(
        ExecutorId id, string label, FacilityType type, string badge, StorageId buffer,
        Func<OrderRequest, OrderPlan?> planOrder)
        : base(
            new GraphSelection(GraphNodeKind.Executor, id.Value),
            label,
            badge,
            // The icon name is the facility kind, lowercased: one file per kind, and a kind added
            // to the enum without an icon beside it renders an empty slot rather than the wrong one.
            type.ToString().ToLowerInvariant())
    {
        _id = id;
        _buffer = buffer;
        _planOrder = planOrder;

        var archetype = ShellContent.DefaultVessel.Facilities.FirstOrDefault(f => f.Id == id)?.Archetype;
        var definition = archetype is { } archetypeId ? ShellContent.Catalog.Facility(archetypeId) : null;
        _buildable = definition?.ConstructionUnit is not null;
        _construction = definition is null ? null : ConstructionOrder.For(definition, id, buffer);
    }

    /// <summary>Raised by the card's <c>PROGRAM</c> button, which opens the program this facility runs.</summary>
    public event System.Action<ExecutorId>? ProgramPressed;

    protected override void BuildBody(VBoxContainer column)
    {
        // Closer together than another card's rows: the program's button is a fifth row in a cell that had room for
        // four, and a card that outgrew its cell would stand on the ends of the lines that meet it.
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);

        // One of the two shows at a time: the recipe in icons while the facility is set up for one,
        // the words (with an icon where one says something) for everything else.
        _detail = Row(column, "status", ShellPalette.TextDim);

        // The phase line stays at full strength on an unbuilt card, beside the name: it is what a player choosing
        // the next build reads (NodeCard.ApplyDimming, issue #80).
        KeepLegible(_detail);
        _recipe = new RecipeRow();
        column.AddChild(_recipe);
        _queue = Row(column, ShellPalette.TextFaint, reading: true);
        _run = Meter(column, ShellPalette.StateOk);
        _program = new ProgramButton(compact: true);
        _program.Pressed += () => ProgramPressed?.Invoke(_id);
        column.AddChild(_program);

        // Accent, the colour a storage card fills its own meter with: the two report the same
        // thing, and a buffer that read in a different colour would look like a different quantity.
        _hold = Gauge(ShellPalette.Accent);
    }

    public override void Refresh(WorldSnapshot snapshot)
    {
        var executor = snapshot.Executors.FirstOrDefault(e => e.Id == _id);
        if (executor is null)
        {
            Status(string.Empty, "ABSENT", ShellPalette.StateFault);

            // Emptied rather than left alone: a gauge still showing the last reading of a facility
            // that is gone is the one failure a card this small cannot afford.
            _hold.Set(0f);
            return;
        }

        // Read every snapshot, not watched for a FacilityBuilt event: the snapshot already carries
        // Built on every delivery, so a plain read here is what re-chromes the card the tick
        // commissioning sets it, with no second path duplicating what the snapshot already says.
        SetBuilt(executor.Built);
        _program.Refresh(snapshot, executor);

        // A bare slot is a plate with its facility's icon and nothing written on it (NodeCard.SetBare), so
        // there is nothing to read for it. Its space moves on only to Preparing, which shows the card
        // again. The tooltip says why it cannot be built in, which the icon alone does not.
        var space = executor.Space;
        SetBare(space.State == SpaceState.Bare);
        if (space.State == SpaceState.Bare)
        {
            TooltipText = "Bare hull. Its space has to be prepared before anything can be built here.";
            return;
        }

        // One reading for the card and the inspector (U3): blocked is output that cannot be put
        // down, and a facility waiting for input it asked for is amber, not the fault colour.
        // With the catalog, so a room on its program reads its wait in the inspector's own words.
        var condition = ExecutorCondition.For(snapshot, ShellContent.Catalog, _id);
        var mission = executor.Built && executor.Type == FacilityType.MissionDock
            ? PadMissions.For(snapshot, _id).UnderWay
            : null;

        // No caption: the standing is the card's headline and says what it is on its own. The stage
        // icon says the rest, so the words are only what an icon cannot (Headline).
        var (text, color, _) = Conditions.Standing(condition, mission);
        var (words, item) = Headline(executor.Room, mission, text, snapshot.Scrap);
        Status(string.Empty, words, color, StageIcons.For(condition, mission, executor.Room), item);

        // A slot nothing has commissioned spends this line on where its construction stands instead
        // of on what it is configured for, because it is configured for nothing and an unbuilt dock
        // reading MISSION DOCK · UNCONFIGURED is equally true of a working idle one. The word is
        // what makes the state legible with the colour taken away — the dimming and the dashed
        // outline beside it are a silhouette and a mark, and neither of them is a sentence.
        //
        // Safe unconditionally: ConstructionProgress.For throws only for a slot the snapshot does
        // not carry, and the executor-is-null branch above already returned for that case.
        //
        // Before any plan, the phase word was UNBUILT directly under a headline already reading Not
        // built. That one case spends the line on what to do about it instead; every phase after it
        // still names itself here, in the vocabulary the inspector shares.
        //
        // A built pad with a craft out spends the line on the mission instead, in the words its
        // inspector controls use: MISSION DOCK · UNCONFIGURED is true of a pad whose craft is at
        // the site, and says nothing about the one thing the pad is doing.
        //
        // A built facility set up for a recipe draws it in icons (RecipeRow): the words were cut on
        // every card. One set up for nothing keeps its words, since there is nothing to draw, and a
        // pad's line never had a recipe to show.
        var progress = executor.Built ? null : ConstructionProgress.For(snapshot, _id);
        BuildQuote? quote = null;
        var verdictColour = ShellPalette.TextDim;
        var recipe = progress is null && mission is null && (condition.Setup ?? condition.SwitchingTo) is not null;
        _recipe.Visible = recipe;
        _detail.Visible = !recipe;
        if (recipe)
        {
            _recipe.Set(condition.Setup, condition.SwitchingTo);
        }
        else if (progress is null)
        {
            _detail.Set(
                (StageIcon?)null,
                mission is not null
                    ? $"{Labels.Site(mission.Site)} · {Labels.Phase(mission, snapshot.Tick)}"
                    : $"{Spaced(executor.Type)} · {Conditions.Setup(condition)}");
        }
        else if (space.State == SpaceState.Preparing)
        {
            _detail.Set(
                snapshot.PreparationMaterial is { } fitting ? new StageIcon("item", fitting.Value) : null,
                Preparing(space, snapshot.PreparationMaterial is not null));
        }
        else if (progress.Phase == ConstructionPhase.Unplanned && _buildable)
        {
            // Before any order the line says whether BUILD would be accepted now (issue #80, UX-07), quoted as BUILD
            // plans it, so the card and the inspector's quote cannot disagree; SELECT TO BUILD only until the graph
            // is mounted and has a planner.
            quote = Quote(snapshot);
            var (icon, said, colour) = quote is null
                ? ((StageIcon?)null, "SELECT TO BUILD", ShellPalette.TextDim)
                : Verdict(BuildVerdict.Of(quote));
            _detail.Set(icon, said);
            verdictColour = colour;
        }
        else
        {
            _detail.Set(StageIcons.For(progress.Phase), Phase(progress, snapshot));
        }

        _detail.SetTint(verdictColour);

        TooltipText = progress is null
            ? Conditions.Explain(condition)
            : space.State == SpaceState.Preparing && snapshot.PreparationMaterial is { } material
                ? $"Its space is being prepared. {Labels.Plural(material)} are fitted as they arrive, and it can be built once the last is in."
                : quote?.Refusal is { } refusal ? $"Not built. BUILD is refused now: {refusal}"
                : Conditions.Explain(progress);

        // A room takes ordered work by its program and from no queue, so a count of queued tasks read 0 over a
        // room working through four orders. None is no reading: 0 ORDERED over a reactor making what four
        // orders need, or a factory on a job its own program chose, would say the opposite of what it does.
        var tasks = executor.Room is null ? Standing(executor)
            : RoomReport.OrderedFor(snapshot, executor) is > 0 and var ordered ? $"{ordered} ORDERED"
            : string.Empty;
        var lead = tasks.Length > 0 ? $"{tasks} · " : string.Empty;

        // The facility's own buffer has no card of its own — it is drawn here — so this line is
        // the only place on the graph that a facility starved of input can be seen filling or
        // emptying. A buffer the snapshot does not carry is reported as missing rather than as
        // empty: the two look identical on a meter and mean entirely different things.
        var buffer = snapshot.Storages.FirstOrDefault(s => s.Id == _buffer);
        _queue.Text = buffer is null
            ? $"{lead}BUFFER ABSENT"
            : $"{lead}BUF {Units.FormatPermille(buffer.FillPermille)}";

        // The same reading as the text beside it, down the card's right edge, so a buffer filling
        // toward full is visible across a graph of cards without any of them being read.
        _hold.Set(buffer is null ? 0f : ShellMath.Fill(buffer.FillPermille, StorageArchetype.FullHold));

        // A changeover fills the same bar as it counts down, since nothing else can be running while
        // it does; the status above says which of the two the bar is measuring. Zero total is a
        // facility between runs, and its meter is cleared rather than set to an unlabelled 0%.
        if (condition.Standing == ExecutorStanding.ChangingOver)
        {
            _run.Set(ShellMath.Fill(
                condition.ChangeoverTicksTotal - condition.ChangeoverTicksRemaining,
                condition.ChangeoverTicksTotal));
        }
        else if (executor.RunTicksTotal > 0)
        {
            _run.Set(ShellMath.Fill(executor.RunTicksTotal - executor.RunTicksRemaining, executor.RunTicksTotal));
        }
        else
        {
            _run.Clear();
        }
    }

    /// <summary>
    /// The headline's words beside its stage icon (the base graph icons spec, Decision 2). A room's
    /// wait sentence (<c>NEEDS 800 kg BASIC METALS · NOBODY IS MAKING IT</c>) was cut to an ellipsis at
    /// body size on every card; the icon now says what kind of wait it is, so the words keep only the
    /// reading: what is missing as its item's icon and amount, Scrap a cancel left the same way, and a
    /// short word where the wait has no amount. A reactor that several sources would serve has none
    /// either: the first one's icon and amount alone sent the player to mine while the extractor was already
    /// bringing void dust. The whole sentence stays in the tooltip
    /// (<see cref="Conditions.Explain(ExecutorCondition)"/>) and in the inspector.
    /// <para>
    /// Whether anyone is making what is missing is not shown here: that reading is private to
    /// <c>WaitText</c>, and issue #94 makes it public and gives it a mark of its own.
    /// </para>
    /// </summary>
    private static (string Text, ItemId? Item) Headline(
        RoomState? room, MissionState? mission, string standing, ItemId? scrap)
    {
        if (room is null || mission is not null)
        {
            return (standing, null);
        }

        return room switch
        {
            { Wait: RoomWait.MissingMaterial, AnyOf.Count: > 1 } => ("RAW MATERIAL", null),
            { Wait: RoomWait.MissingMaterial, Missing: { } missing } =>
                (Labels.ShortQuantity(missing.Item, missing.Quantity), missing.Item),
            { Wait: RoomWait.GoodsLeaving, PendingScrap: > 0 } when scrap is { } scrapItem =>
                (Labels.ShortQuantity(scrapItem, room.PendingScrap), scrapItem),
            { Wait: RoomWait.WaitingForDelivery } => ("DELIVERY", null),
            { Wait: RoomWait.GoodsLeaving } => ("LEAVING", null),
            _ => (standing, null),
        };
    }

    /// <summary>
    /// A space being prepared, as <c>4/6</c> beside the material's icon, or <c>PREPARING 4/6</c> where
    /// the snapshot names no material to draw (<paramref name="iconShown"/> false): bulkheads fitted of the price fixed when it
    /// started, in whole units. Fitted is rounded down, by integer division, because the space is
    /// ready only at the whole price, and a count rounded up would read 6/6 over a slot that still
    /// cannot be built in. This line and not the construction phase, which would say UNBUILT or
    /// SELECT TO BUILD of a slot whose hull is not yet there to build on.
    /// </summary>
    private static string Preparing(SpaceReading space, bool iconShown) =>
        $"{(iconShown ? string.Empty : "PREPARING ")}{space.Fitted / Units.MilliPerUnit}/{space.Price / Units.MilliPerUnit}";

    /// <summary>This slot's build quoted as the inspector quotes it, or null with no planner yet or nothing to build.</summary>
    private BuildQuote? Quote(WorldSnapshot snapshot) =>
        _construction is { } order && _planOrder(order.Request) is { } plan
            ? BuildQuote.For(plan, snapshot, ShellContent.Catalog)
            : null;

    /// <summary>
    /// A verdict as the card's phase line draws it, an icon where it names an item: READY TO BUILD in the working
    /// colour, SHORT, MINING ONLY or MINE OR WAIT beside the item in the waiting colour, CANNOT BUILD in the fault colour (the
    /// refusal itself is the card's tooltip, and the inspector's REFUSED row).
    /// </summary>
    private static (StageIcon? Icon, string Words, Color Colour) Verdict(BuildVerdict verdict) => verdict.Kind switch
    {
        BuildVerdictKind.Ready => (null, "READY TO BUILD", ShellPalette.StateOk),
        BuildVerdictKind.Short => (ItemIcon(verdict.Item), "SHORT", ShellPalette.StateWarn),
        BuildVerdictKind.NeedsMining => (ItemIcon(verdict.Item), "MINING ONLY", ShellPalette.StateWarn),
        BuildVerdictKind.MineOrWait => (ItemIcon(verdict.Item), "MINE OR WAIT", ShellPalette.StateWarn),
        _ => (new StageIcon("status", "blocked"), "CANNOT BUILD", ShellPalette.StateFault),
    };

    private static StageIcon? ItemIcon(ItemId? item) => item is { } shown ? new StageIcon("item", shown.Value) : null;

    /// <summary>
    /// Where an unbuilt slot's construction has got to, in one word. The same vocabulary the
    /// inspector uses for the same projection, and the same
    /// dash-and-root-cause shape every blocked reading on this card already takes — one condition
    /// named two different ways across two surfaces is how a player learns to distrust all of
    /// them.
    /// <para>
    /// <see cref="ConstructionPhase.Complete"/> is asked for here even though the caller only asks
    /// while <c>Built</c> is false, and it is not the same thing as built. The projection reports it
    /// for an unbuilt slot whose plan has no work left to show — the tick between the last task
    /// retiring and commissioning catching up, and permanently for a plan whose tasks have all aged
    /// out of the registry's window with the slot still standing. Folding it into the default would
    /// print <c>UNBUILT</c> over a slot whose unit has already arrived, which is the one thing this
    /// line exists to stop being said.
    /// </para>
    /// <para>
    /// <see cref="ConstructionPhase.Waiting"/>, the unit made and none in storage for the slot, reads the
    /// order list's own status for the order, word for word (<c>WAITING: NONE IN STORAGE · NOBODY IS
    /// MAKING IT</c>), so the card and the list say one thing (final fix wave, item 1). It read IN
    /// TRANSIT for ever when another order's delivery had taken the unit or the player had ejected it.
    /// </para>
    /// </summary>
    private static string Phase(ConstructionProgress progress, WorldSnapshot snapshot) => progress.Phase switch
    {
        ConstructionPhase.Unplanned => "UNBUILT",
        ConstructionPhase.Queued => "QUEUED",
        ConstructionPhase.ProducingUnit => "PRODUCING",
        ConstructionPhase.InTransit => "IN TRANSIT",
        ConstructionPhase.Blocked =>
            $"{Conditions.Verb(progress.BlockedReason)} — {Conditions.Describe(progress.BlockedReason)}",
        ConstructionPhase.Complete => "COMMISSIONING",
        ConstructionPhase.Waiting =>
            OrderList.For(snapshot, ShellContent.Catalog).FirstOrDefault(row => row.Id == progress.Order)?.Status ?? "WAITING",
        ConstructionPhase.Held => "HELD",

        // Every currently-declared ConstructionPhase member is named explicitly above; this is
        // defence against a value outside the enum's declared range only, so a future phase (the
        // design spec's own Open items anticipates one, for when equipment sockets land) trips a
        // compiler non-exhaustiveness warning here instead of silently rendering as UNBUILT.
        _ => "UNBUILT",
    };

    /// <summary>
    /// The facility kind as the GDD writes it: <c>MATTER REACTOR</c>, not <c>MATTERREACTOR</c>. The
    /// enum member is the name and the card is where it is read, so the word break belongs here
    /// rather than in a second table of labels that could drift from the enum.
    /// </summary>
    private static string Spaced(FacilityType type)
    {
        var name = type.ToString();
        var text = new System.Text.StringBuilder(name.Length + 4);

        foreach (var character in name)
        {
            if (char.IsUpper(character) && text.Length > 0)
            {
                text.Append(' ');
            }

            text.Append(char.ToUpperInvariant(character));
        }

        return text.ToString();
    }
}
