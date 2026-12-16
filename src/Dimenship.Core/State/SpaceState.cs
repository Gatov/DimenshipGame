using Dimenship.Core.Simulation;

namespace Dimenship.Core.State;

/// <summary>
/// Whether the hull around a facility's slot can take a facility yet, which is a question beside
/// <see cref="FacilityInstance.Built"/> and not a value of it. <c>Built</c> keeps its meaning (a
/// machine stands here and works), so every check that reads it stays right; this answers whether
/// one may be stood here at all.
/// <para>
/// Declaration order is saved and ranked once saves carry it, so a new state is appended and never
/// inserted. <see cref="Ready"/> is first and is the default, so a vessel nobody called unfinished
/// is made entirely of it and behaves as it did before this existed.
/// </para>
/// </summary>
public enum SpaceState
{
    /// <summary>Hull that can take a facility. The only state in every scenario but the unfinished one.</summary>
    Ready,

    /// <summary>Bare hull: a construction unit that reaches it waits in the buffer and builds nothing.</summary>
    Bare,

    /// <summary>Bare hull whose price is fixed and whose bulkheads are arriving.</summary>
    Preparing,
}

/// <summary>
/// One slot's space: its state, and while it is being prepared the price fixed when it started and
/// how much of it has been fitted.
/// <para>
/// State, not content, because a price fixed at the moment preparation starts depends on how many
/// spaces had already been started, which only the running world knows; deriving it again later
/// would let the same slot cost something else after a load. Price and fitted are milli-units of the
/// preparation material, like every quantity in the kernel.
/// </para>
/// <para>
/// <see cref="SupplyLine"/> is structural, so it is authored on the scenario, copied here by the
/// seeder and never rediscovered by name: the engine is built from <c>(catalog, state)</c> alone and
/// a line read from content at the moment of use would be a second source a save could disagree
/// with. It is null on a space that was never bare.
/// </para>
/// </summary>
public sealed class FacilitySpace
{
    /// <summary>
    /// Where the slot is in being made fit for a facility, and the one fact commissioning reads.
    /// Held rather than inferred from <see cref="Price"/> and <see cref="Fitted"/>, because those
    /// are zero both before a start and on a space that was never bare, so a rule that guessed the
    /// state from them would let a bare slot pass for a finished one.
    /// </summary>
    public SpaceState State { get; set; } = SpaceState.Ready;

    /// <summary>
    /// The preparation's price, in milli-units of <see cref="VesselPreparation.Material"/>, fixed when
    /// it starts and never recomputed. Fixing it once is what stops a later start from re-pricing a
    /// space already under way, and what lets a load return the same price the player saw. Zero
    /// until it starts.
    /// </summary>
    public long Price { get; set; }

    /// <summary>
    /// How much of <see cref="Price"/> has been fitted, in milli-units. Counted as bulkheads arrive
    /// and not as they are ordered, so a price paid for in stock that never reached the slot cannot
    /// ready a space that has not got it.
    /// </summary>
    public long Fitted { get; set; }

    /// <summary>The line that brings this slot's material, which starting preparation builds.</summary>
    public ExecutorId? SupplyLine { get; init; }
}

/// <summary>
/// What the vessel's preparation of bare slots runs on: the material it is paid in, the price list,
/// the lines that stay unbuilt, and how many spaces have been started so far. Null on every vessel
/// without a bare slot.
/// <para>
/// The prices are copied from the scenario and not read back from it, because they are indexed by
/// <see cref="Started"/>, which is counted from starts and not from completions: several spaces may
/// be prepared at once without all taking the cheapest price. A list consulted live from content
/// would let an edited layout re-price a campaign already under way.
/// </para>
/// </summary>
public sealed class VesselPreparation
{
    /// <summary>
    /// The item a space is paid for in. Named once for the whole vessel and not per slot, so every
    /// preparation costs the same kind of thing and one price list can rank them.
    /// </summary>
    public required ItemId Material { get; init; }

    /// <summary>
    /// Prices in milli-units of <see cref="Material"/>, indexed by <see cref="Started"/>, as every
    /// quantity in the kernel is: a price in whole units would be compared against stock in
    /// milli-units and be off by a thousand.
    /// </summary>
    public required IReadOnlyList<long> Prices { get; init; }

    /// <summary>Lines preparation never builds, whatever slot it is for.</summary>
    public required IReadOnlyList<ExecutorId> LinesLeftUnbuilt { get; init; }

    /// <summary>How many spaces have been started, whichever they were. Never decreases.</summary>
    public int Started { get; set; }
}
