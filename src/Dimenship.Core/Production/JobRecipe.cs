using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Production;

/// <summary>
/// What a facility's job takes, makes and costs, whatever the job is (bot equipment spec, Decisions 8 and 9): the catalog's
/// own recipe for a <see cref="Produce"/>, and one worked out from the frame and the fittings for a new bot and for a refit.
/// <para>
/// One function, so that booking, calling, running, scrapping and showing a job are one path for all three. A reader that
/// looked the recipe up in the catalog itself would throw on the first bot, or leave it out of a sum without a word.
/// Nothing worked out here is stored: a retuned fitting reaches an order already placed.
/// </para>
/// <para>
/// <b>What a facility is set up for is an id and no recipe.</b> Two bots of one frame share a setup and take different
/// material, so a reader holding only a <see cref="SchematicId"/> may ask what it is called (<see cref="Label"/>) or whose
/// frame it is (<see cref="FrameOf"/>). What the job takes is asked of the job.
/// </para>
/// </summary>
public static class JobRecipe
{
    /// <summary>
    /// Which facilities build and refit bots. Said here alone, so the planner, the save and a worked-out recipe cannot send
    /// one to a facility another of them refuses.
    /// </summary>
    internal const FacilityType MadeIn = FacilityType.Factory;

    /// <summary>No catalog id can hold a colon (<see cref="ContentCatalog.IdPattern"/>), so no recipe can be taken for a frame's setup.</summary>
    private const string FramePrefix = "frame:";

    /// <summary>The recipe of a job. Throws for a haul, which makes nothing, and for a part the catalog does not have.</summary>
    public static SchematicDefinition Of(ContentCatalog catalog, TaskAction job) => job switch
    {
        Produce produce => catalog.Schematics.Get(produce.Schematic),
        Assemble { Design.Build: var build } => WorkedOut(catalog, build.Frame, FrameOf(catalog, build.Frame), Fitted(build)),
        Refit refit => WorkedOut(catalog, refit.To.Frame, null, GoingIn(refit)),
        _ => throw NoJob(job),
    };

    /// <summary>
    /// What the run in hand puts down: its lots of the job's output. A reader that took the recipe's own output for it would
    /// see one lot arrive where sixteen do.
    /// </summary>
    internal static ItemAmount Made(ContentCatalog catalog, TaskInstance run)
    {
        var lot = Of(catalog, run.Job).Output;
        return lot with { Quantity = run.RunLots * lot.Quantity };
    }

    /// <summary>
    /// The frame a refit takes, one unit, or null for any other job. It is no input of the worked-out recipe: inputs are
    /// handed out from the main storage, where no bot is kept, so as an input it would be lacked for good.
    /// </summary>
    public static ItemId? Bot(TaskAction job) => job is Refit refit ? refit.To.Frame : null;

    /// <summary>What a factory is set up for while it builds or refits bots of a frame.</summary>
    public static SchematicId SetupOf(ItemId frame) => new(FramePrefix + frame.Value);

    /// <summary>What a facility is set up for to do a job.</summary>
    internal static SchematicId SetupOf(TaskAction job) => job switch
    {
        Produce produce => produce.Schematic,
        Assemble assemble => SetupOf(assemble.Design.Build.Frame),
        Refit refit => SetupOf(refit.To.Frame),
        _ => throw NoJob(job),
    };

    /// <summary>The frame a setup is for, or null for a recipe's.</summary>
    public static ItemId? FrameOf(SchematicId setup) =>
        setup.Value.StartsWith(FramePrefix, StringComparison.Ordinal) ? new ItemId(setup.Value[FramePrefix.Length..]) : null;

    /// <summary>
    /// A setup in the player's words: a recipe's (<see cref="RecipeWords"/>), or the frame's label. An id the catalog lost is
    /// save drift the loader reports, so its id is a last resort here and not an error in a screen's render.
    /// </summary>
    public static string Label(ContentCatalog catalog, SchematicId id)
    {
        if (FrameOf(id) is { } frame)
        {
            return ItemLabel(frame);
        }

        return catalog.Schematics.TryGet(id, out var schematic) ? RecipeWords.Of(schematic, ItemLabel) : id.Value;

        string ItemLabel(ItemId item) => catalog.Item(item)?.Label ?? item.Value;
    }

    /// <summary>
    /// How much of a job is made and asked for, in milli-units of its product. The player reads these and never lots, so every
    /// screen's row of a job starts here.
    /// </summary>
    public static (ItemId Product, long Made, long Asked) Progress(ContentCatalog catalog, TaskAction job, long made, long lots)
    {
        var lot = Of(catalog, job).Output;
        return (lot.Item, made * lot.Quantity, lots * lot.Quantity);
    }

    /// <summary>
    /// The fittings a refit puts in, in socket order. One already in its socket is not among them, unless it is broken there and is to be
    /// whole: that is another one of the same, made and paid for (drone swarm spec, Decision 7).
    /// </summary>
    public static IReadOnlyList<FittingId> GoingIn(Refit refit) => InOneOnly(refit.To, refit.From);

    /// <summary>The fittings a refit takes out, in socket order, a broken one that the same part replaces among them.</summary>
    public static IReadOnlyList<FittingId> ComingOut(Refit refit) => InOneOnly(refit.From, refit.To);

    /// <summary>
    /// The Scrap a refit leaves, as heavy as the material of the fittings it takes out (Decision 9). Nothing where those cost
    /// nothing, and on content that names no Scrap to turn them into: whoever says that Scrap is coming asks this, and not
    /// whether a part comes out.
    /// </summary>
    public static long ScrapOf(ContentCatalog catalog, Refit refit) => catalog.Scrap is null
        ? 0
        : ComingOut(refit).SelectMany(fitting => catalog.Fitting(fitting)!.Cost).Sum(cost => catalog.Item(cost.Item)!.WeightOf(cost.Quantity));

    private static IReadOnlyList<FittingId> InOneOnly(BotBuild build, BotBuild other) =>
        build.Sockets.Where(socket => !other.Sockets.Contains(socket)).Select(socket => socket.Fitting).OfType<FittingId>().ToList();

    private static IReadOnlyList<FittingId> Fitted(BotBuild build) =>
        build.Sockets.Select(socket => socket.Fitting).OfType<FittingId>().ToList();

    /// <summary>
    /// The recipe of one bot. <b>The order of its inputs is part of the determinism contract</b>, since a call makes its hauls
    /// in it: the frame's cost, then each fitting's in socket order, an item met again added where it first stood.
    /// <para>
    /// A refit that only takes parts out takes no energy, and a run of it still takes the factory's time (<see cref="RunShape"/>).
    /// </para>
    /// </summary>
    private static SchematicDefinition WorkedOut(
        ContentCatalog catalog, ItemId item, FrameDefinition? frame, IReadOnlyList<FittingId> fittings)
    {
        var inputs = new List<ItemAmount>();
        var energy = 0L;
        if (frame is not null)
        {
            Add(frame.Cost, frame.Energy);
        }

        foreach (var id in fittings)
        {
            var fitting = catalog.Fitting(id) ?? throw new KeyNotFoundException($"No fitting '{id}' in this catalog.");
            Add(fitting.Cost, fitting.Energy);
        }

        return new SchematicDefinition
        {
            Id = SetupOf(item),
            Output = new ItemAmount(item, Units.MilliPerUnit),
            Inputs = inputs,
            Energy = new EnergyAmount(energy),
            RequiredFacilityType = MadeIn,
        };

        void Add(IReadOnlyList<ItemAmount> cost, EnergyAmount drawn)
        {
            foreach (var amount in cost)
            {
                StorageMath.AddTo(inputs, amount.Item, amount.Quantity);
            }

            energy += drawn.Value;
        }
    }

    private static FrameDefinition FrameOf(ContentCatalog catalog, ItemId item) =>
        catalog.Item(item)?.Frame ?? throw new KeyNotFoundException($"No frame '{item}' in this catalog.");

    private static ArgumentException NoJob(TaskAction action) => new($"A {action.GetType().Name} is no facility's job.", nameof(action));
}
