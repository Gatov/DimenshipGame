using System;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel;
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

    /// <summary>
    /// The order BUILD would place for this slot, null for one that cannot be built, whose archetype names no
    /// construction unit. Read once, because it is content and a slot's archetype never changes.
    /// </summary>
    private readonly ConstructionOrder? _construction;

    /// <summary>
    /// Plans an order as BUILD would (<see cref="ShellContext.PlanOrder"/>). The card quotes its own build with it
    /// while it is unordered, so the player sees which slots can be built now without selecting each
    /// (<see cref="BuildVerdict"/>, issue #80).
    /// </summary>
    private readonly Func<OrderRequest, OrderPlan> _planOrder;

    private readonly ContentCatalog _catalog;

    private IconRow _detail = null!;
    private RecipeRow _recipe = null!;
    private Label _queue = null!;
    private BusyChartView _work = null!;
    private CardMeter _run = null!;
    private CardGauge _hold = null!;
    private ProgramButton _program = null!;

    public ExecutorCard(
        ExecutorState executor, string badge, ContentCatalog catalog, Func<OrderRequest, OrderPlan> planOrder)
        : base(
            new GraphSelection(GraphNodeKind.Executor, executor.Id.Value),
            executor.Label,
            badge,
            // The icon name is the facility kind, lowercased: one file per kind, and a kind added
            // to the enum without an icon beside it renders an empty slot rather than the wrong one.
            executor.Type.ToString().ToLowerInvariant())
    {
        _id = executor.Id;
        _planOrder = planOrder;
        _catalog = catalog;
        _construction = ConstructionOrder.For(_catalog, executor);
    }

    /// <summary>
    /// How wide a facility's chart of its work is: two units a bar, of a card 220 wide. Fixed, so the charts stand in a
    /// column down the graph and none is rescaled as its row's words change.
    /// </summary>
    private const int WorkChartWidth = 120;

    /// <summary>
    /// No space between two of its bars. A bar is two units wide, which is two pixels at rest and little over one at the
    /// demo's zoom, and any gap then takes every other pixel: a barcode at half the colour. Touching, the
    /// bars are one outline of the work.
    /// </summary>
    private const float WorkChartGap = 0f;

    /// <summary>The craft as a pad's card draws it (<c>assets/missions/glyphs</c>).</summary>
    private const string CraftGlyph = "craft_small";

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
        _recipe = new RecipeRow(_catalog);
        column.AddChild(_recipe);

        // The reading row: its words, and at its right end the chart of the facility's work, which keeps its width whatever
        // the words are (WorkRow). The chart asks for no height, so the row is as tall as its words and the card as tall as it was.
        var reading = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        reading.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        column.AddChild(reading);
        _queue = Row(reading, ShellPalette.TextFaint, reading: true);
        _queue.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _work = new BusyChartView(width: WorkChartWidth, gap: WorkChartGap) { Visible = false };
        reading.AddChild(_work);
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
        var executor = snapshot.Executor(_id);
        if (executor is null)
        {
            Status(string.Empty, "ABSENT", ShellPalette.StateFault);

            // Emptied rather than left alone: a gauge still showing the last reading of a facility
            // that is gone is the one failure a card this small cannot afford.
            _hold.Set(0f);
            _work.Visible = false;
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
        // down, and a facility short of input is amber, not the fault colour.
        // With the catalog, so a room on its program reads its wait in the inspector's own words.
        var condition = ExecutorCondition.For(snapshot, _catalog, _id);
        var mission = executor.Built && executor.Type == FacilityType.MissionDock
            ? PadMissions.For(snapshot, _id).UnderWay
            : null;

        // A built pad's icon is its craft, lit while it stands on the pad and faint while it is away, by the rule that words
        // the headline beside it. A pad not built yet has no craft, and keeps the pad's own icon.
        if (executor.Type == FacilityType.MissionDock)
        {
            Mark(
                executor.Built ? CraftGlyph : null,
                !executor.Built ? ShellPalette.TextDim : StandingWords.CraftIsHome(mission) ? ShellPalette.Projection : ShellPalette.TextFaint);
        }

        // No caption: the standing is the card's headline and says what it is on its own. The stage
        // icon says the rest, so the words are only what an icon cannot (Headline).
        var (text, tone) = StandingWords.Standing(condition, mission);
        var color = Conditions.Colour(tone);
        var (words, item) = Headline(executor.Room, mission, text, snapshot.Scrap);
        Status(string.Empty, words, color, StageIcons.For(condition, mission, executor.Room), item);

        // A slot nothing has commissioned spends this line on where its construction stands (Unbuilt)
        // instead of on what it is configured for, because it is configured for nothing and an unbuilt dock
        // reading LAUNCH PAD · UNCONFIGURED is equally true of a working idle one. The word is
        // what makes the state legible with the colour taken away — the dimming and the dashed
        // outline beside it are a silhouette and a mark, and neither of them is a sentence.
        //
        // A built pad with a craft out spends the line on the mission instead, in the words its
        // inspector controls use, as many as fit (Labels.CardLine): LAUNCH PAD · UNCONFIGURED is true of a pad whose craft is at
        // the site, and says nothing about the one thing the pad is doing.
        //
        // A built facility set up for a recipe draws it in icons (RecipeRow): the words were cut on
        // every card. One set up for nothing keeps its words, since there is nothing to draw, and a
        // pad's line never had a recipe to show.
        var recipe = executor.Built && mission is null && (condition.Setup ?? condition.SwitchingTo) is not null;
        _recipe.Visible = recipe;
        _detail.Visible = !recipe;
        if (executor.Built)
        {
            if (recipe)
            {
                _recipe.Set(condition.Setup, condition.SwitchingTo);
            }
            else
            {
                _detail.Set(
                    (StageIcon?)null,
                    mission is not null
                        ? Labels.CardLine(mission, snapshot.Tick)
                        : $"{CatalogWords.FacilityKind(executor.Type)} · {StandingWords.Setup(condition, new CatalogWords(_catalog))}");
            }

            _detail.Tint(ShellPalette.TextDim);
            TooltipText = StandingWords.Explain(condition, WaitText.WayOut(snapshot, _catalog, executor.Id));
        }
        else
        {
            var (icon, said, colour, tip) = Unbuilt(snapshot, space);
            _detail.Set(icon, said);
            _detail.Tint(colour);
            TooltipText = tip;
        }

        // What the row reads, and whether it has a chart beside it, is the model's to say (WorkRow): a room's orders, or for a
        // card with no chart its buffer, which is drawn on this card and on no other. A room takes queued work by its program
        // and from no queue, so the count is of its orders and never of queued tasks.
        var row = WorkRow.Of(snapshot, executor, Standing(executor));
        _queue.Text = row.Words;
        _work.Visible = row.Bars is not null;
        if (row.Bars is { } bars)
        {
            _work.Show(bars, WorkRow.FullChart);
        }

        var buffer = snapshot.Storage(executor.LocalStorage);

        // The buffer's fill down the card's right edge, so one filling toward full is seen across a graph of cards
        // without any of them being read. On a card with a chart it is the only place the card shows it: the percent
        // gave its room to the chart (WorkRow), and the inspector has the number.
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
    /// short word where the wait has one (<see cref="StageIcons.ShortWord"/>). A room its program leaves standing says what
    /// to do about it, FIX PROGRAM, because which line is missing is too long for the card. A reactor that several sources would serve has none
    /// either: the first one's icon and amount alone sent the player to mine while the extractor was already
    /// bringing void dust. The whole sentence stays in the tooltip
    /// (<see cref="StandingWords.Explain(ExecutorCondition, string?)"/>) and in the inspector.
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
            _ => (StageIcons.ShortWord(room.Wait) ?? standing, null),
        };
    }

    /// <summary>
    /// An unbuilt slot's phase line and the card's tooltip, which say one thing in two lengths.
    /// <para>
    /// A space being prepared reads <c>4/6</c> beside the material's icon, or <c>PREPARING 4/6</c> where the
    /// snapshot names no material to draw: bulkheads fitted of the price fixed when it started, in whole units.
    /// Fitted is rounded down, by integer division, because the space is ready only at the whole price, and a
    /// count rounded up would read 6/6 over a slot that still cannot be built in. This line and not the
    /// construction phase, which would say UNBUILT of a slot whose hull is not yet there to build on.
    /// </para>
    /// <para>
    /// Before any order, UNBUILT would stand directly under a headline already reading Not built. That one case
    /// says whether BUILD would be accepted now instead (issue #80, UX-07), quoted as BUILD plans it, so the card
    /// and the inspector's quote cannot disagree. Every phase after it names itself (<see cref="Phase"/>).
    /// </para>
    /// </summary>
    private (StageIcon? Icon, string Words, Color Colour, string Tip) Unbuilt(WorldSnapshot snapshot, SpaceReading space)
    {
        // It throws only for a slot the snapshot does not carry, and Refresh has already returned for that case.
        var progress = ConstructionProgress.For(snapshot, _id);
        var tip = StandingWords.Explain(progress);

        if (space.State == SpaceState.Preparing)
        {
            var fitted = $"{space.Fitted / Units.MilliPerUnit}/{space.Price / Units.MilliPerUnit}";
            return snapshot.PreparationMaterial is { } material
                ? (ItemIcon(material), fitted, ShellPalette.TextDim,
                    $"Its space is being prepared. {Labels.Plural(material)} are fitted as they arrive, and it can be built once the last is in.")
                : (null, $"PREPARING {fitted}", ShellPalette.TextDim, tip);
        }

        if (progress.Phase == ConstructionPhase.Unplanned && _construction is { } build)
        {
            var quote = BuildQuote.For(_planOrder(build.Request), snapshot, _catalog);
            var (icon, words, colour) = Verdict(BuildVerdict.Of(quote));
            return (icon, words, colour, quote.Refusal is { } refusal ? $"Not built. BUILD is refused now: {refusal}" : tip);
        }

        return (StageIcons.For(progress.Phase), Phase(progress, snapshot), ShellPalette.TextDim, tip);
    }

    /// <summary>
    /// A verdict as the card's phase line draws it, an icon where it names an item: READY TO BUILD in the working
    /// colour, SHORT beside an item nobody is making in the waiting colour, CANNOT BUILD in the fault colour (the
    /// refusal itself is the card's tooltip, and the inspector's REFUSED row).
    /// </summary>
    private static (StageIcon? Icon, string Words, Color Colour) Verdict(BuildVerdict verdict) => verdict.Kind switch
    {
        BuildVerdictKind.Ready => (null, "READY TO BUILD", ShellPalette.StateOk),
        BuildVerdictKind.Short => (ItemIcon(verdict.Item), "SHORT", ShellPalette.StateWarn),
        _ => (new StageIcon("status", "blocked"), "CANNOT BUILD", ShellPalette.StateFault),
    };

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
    private string Phase(ConstructionProgress progress, WorldSnapshot snapshot) => progress.Phase switch
    {
        ConstructionPhase.Unplanned => "UNBUILT",
        ConstructionPhase.Queued => "QUEUED",
        ConstructionPhase.ProducingUnit => "PRODUCING",
        ConstructionPhase.InTransit => "IN TRANSIT",
        ConstructionPhase.Blocked =>
            $"{StandingWords.Verb(progress.BlockedReason)} — {StandingWords.Describe(progress.BlockedReason)}",
        ConstructionPhase.Complete => "COMMISSIONING",
        ConstructionPhase.Waiting =>
            OrderList.For(snapshot, _catalog).FirstOrDefault(row => row.Id == progress.Order)?.Status ?? "WAITING",
        ConstructionPhase.Held => "HELD",

        // Every currently-declared ConstructionPhase member is named explicitly above; this is
        // defence against a value outside the enum's declared range only, so a future phase (the
        // design spec's own Open items anticipates one, for when equipment sockets land) trips a
        // compiler non-exhaustiveness warning here instead of silently rendering as UNBUILT.
        _ => "UNBUILT",
    };
}
