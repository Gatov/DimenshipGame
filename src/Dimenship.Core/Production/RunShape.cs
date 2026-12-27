using Dimenship.Core.Simulation;

namespace Dimenship.Core.Production;

/// <summary>
/// A machine's run (batch size spec, Decision 1): how long it takes and how much energy the machine delivers in it. The two are
/// one value because neither says anything alone, and a machine has both or, like a mission dock, neither.
/// </summary>
public readonly record struct MachineRun(long Ticks, long Energy)
{
    /// <summary>A recipe on this machine.</summary>
    public RunShape Of(SchematicDefinition recipe) => new(recipe.Energy.Value, Ticks, Energy);
}

/// <summary>
/// One recipe on one machine: how much a run of it makes at most, how long a run takes, what it has drawn by a tick, and how
/// much of a job one load brings (batch size spec, Decisions 3, 5 and 6). Amounts are in <b>lots</b>, the least of a product
/// that is made at once, which is what a recipe is written for.
/// <para>
/// The most a run makes is worked out from energy: what the machine delivers in a run over what a lot takes. A number written
/// on each recipe was rejected, because any number could be written and none would have a reason to show the player, and an
/// upgrade of the machine would have to know every recipe. A second limit by volume was rejected too: storage already limits a
/// load, and two limits of one kind leave no single answer to why a run is no bigger.
/// </para>
/// <para>
/// This is the only place that divides that energy. A screen or a planner that did its own division would promise 16 where the
/// kernel makes 15, and nothing would fail.
/// </para>
/// </summary>
/// <param name="LotEnergy">What one lot takes. 0 for a refit that only takes parts out, which nothing may divide by.</param>
/// <param name="RunTicks">How long the machine's run takes, however little it makes.</param>
/// <param name="RunEnergy">What the machine delivers in a run.</param>
public readonly record struct RunShape(long LotEnergy, long RunTicks, long RunEnergy)
{
    /// <summary>The most lots one run makes: at least one, so a thing that takes more than a run delivers is still made.</summary>
    public int FullRun => LotEnergy <= 0 ? 1 : (int)Math.Clamp(RunEnergy / LotEnergy, 1, int.MaxValue);

    /// <summary>The lots of the next run of a job or a load with <paramref name="left"/> to make. The short run comes last.</summary>
    public int NextRun(long left) => (int)Math.Min(FullRun, left);

    private long EnergyOf(int lots) => lots * LotEnergy;

    /// <summary>
    /// How long a run takes: the machine's own time, and longer only for one thing that needs more energy than a run delivers.
    /// </summary>
    public long TicksOf(int lots) =>
        EnergyOf(lots) <= RunEnergy ? RunTicks : IntMath.CeilDiv(EnergyOf(lots) * RunTicks, RunEnergy);

    /// <summary>
    /// What a run has drawn once <paramref name="ticksDone"/> of its ticks are done. A total and not a tick's share, so the
    /// remainder settles itself: at the last tick it is the run's energy exactly, however the ticks divide it.
    /// </summary>
    public long ChargedBy(int lots, long ticksDone) => EnergyOf(lots) * ticksDone / TicksOf(lots);

    /// <summary>The ticks of work of a whole job, run after run, the short one included.</summary>
    public long TicksFor(long lots)
    {
        var (full, last) = Runs(lots);
        return full * TicksOf(FullRun) + (last > 0 ? TicksOf(last) : 0);
    }

    /// <summary>How a job divides: its full runs, and the lots of the short one after them, 0 for none.</summary>
    public (long Full, int Short) Runs(long lots) => (lots / FullRun, (int)(lots % FullRun));

    /// <summary>
    /// How much of a job a load brings (Decision 6): all of it when there is material for
    /// <paramref name="covered"/> lots, and otherwise only whole runs. What does not fit is cut by the same rule. So a facility asked for 16 with material for 10 brings
    /// nothing and waits: a run shorter than was asked for would waste its time on a choice no line of the program made.
    /// </summary>
    public int Load(int asked, long covered) => covered >= asked ? asked : (int)(covered / FullRun * FullRun);
}
