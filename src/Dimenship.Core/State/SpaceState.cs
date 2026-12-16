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
    public SpaceState State { get; set; } = SpaceState.Ready;

    /// <summary>The preparation's fixed price, in milli-units. Zero until it starts.</summary>
    public long Price { get; set; }

    /// <summary>How much of <see cref="Price"/> has been fitted, in milli-units.</summary>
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
    public required ItemId Material { get; init; }

    /// <summary>Prices in whole units of <see cref="Material"/>, indexed by <see cref="Started"/>.</summary>
    public required IReadOnlyList<long> Prices { get; init; }

    /// <summary>Lines preparation never builds, whatever slot it is for.</summary>
    public required IReadOnlyList<ExecutorId> LinesLeftUnbuilt { get; init; }

    /// <summary>How many spaces have been started, whichever they were. Never decreases.</summary>
    public int Started { get; set; }
}
