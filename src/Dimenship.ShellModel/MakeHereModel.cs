using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;

namespace Dimenship.ShellModel;

/// <summary>
/// A facility's MAKE form (<c>docs/superpowers/specs/2026-12-22-facility-queues-design.md</c>, Decisions 1
/// and 2): what the facility shown is asked to make and how much, the plan for it, and the one press that places
/// it, with no widget in sight.
/// <para>
/// <b>The order names this facility and this recipe</b>, so it makes the whole amount here whatever storage holds.
/// What it needs first is the player's to queue or a program's to make. There is no draft: the
/// plan is made again on every <see cref="Refresh"/>, against storage as it stands.
/// </para>
/// <para>
/// <b>The item and the quantity are kept per kind of facility</b>, so stepping from one factory to the next keeps
/// them and a reactor in between does not lose them. The view is freed whenever the side panel changes, so the
/// shell keeps the model and drops it with the world it speaks of.
/// </para>
/// <para>
/// The kernel is reached through two delegates: the engine's <c>PlanOrder</c>, which is pure, and <c>PlaceOrder</c>
/// through the shell's command path. Both are asked for at once, so there is no form that shows a plan and cannot
/// place it.
/// </para>
/// </summary>
public sealed class MakeHereModel : IParked
{
    public static ParkedLifetime Lifetime => ParkedLifetime.World;

    private readonly Func<WorldSnapshot, FacilityArchetypeId, IReadOnlyList<MakeTarget>> _targets;
    private readonly Func<OrderRequest, OrderPlan> _planner;
    private readonly Func<OrderPlan, CommandResult> _placer;
    private readonly Dictionary<FacilityType, (SchematicId Recipe, long Lots)> _asked = new();
    private IReadOnlyList<SchematicId> _unlocked = Array.Empty<SchematicId>();
    private FacilityType _kind;

    /// <param name="targets">What a machine can be asked for in the world as a snapshot shows it.</param>
    /// <param name="planner">Plans a request against the world as it stands.</param>
    /// <param name="placer">Places a plan as a new order.</param>
    public MakeHereModel(
        Func<WorldSnapshot, FacilityArchetypeId, IReadOnlyList<MakeTarget>> targets,
        Func<OrderRequest, OrderPlan> planner,
        Func<OrderPlan, CommandResult> placer)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(planner);
        ArgumentNullException.ThrowIfNull(placer);
        _targets = targets;
        _planner = planner;
        _placer = placer;
    }

    /// <summary>The facility the form is for, or null before one was shown.</summary>
    public ExecutorId? Facility { get; private set; }

    /// <summary>What its kind can be asked for, empty for a kind that makes nothing to order.</summary>
    public IReadOnlyList<MakeTarget> Targets { get; private set; } = Array.Empty<MakeTarget>();

    /// <summary>
    /// The place in <see cref="Targets"/> of what is asked. What is kept is the recipe and not this place, because a
    /// recipe unlocked during play can go in above it, and the form would then ask for the one next to it.
    /// </summary>
    public int Index =>
        _asked.TryGetValue(_kind, out var kept) ? Math.Max(0, Targets.ToList().FindIndex(t => t.Recipe == kept.Recipe)) : 0;

    public MakeTarget? Target => Index < Targets.Count ? Targets[Index] : null;

    /// <summary>
    /// How much is asked, in milli-units, which is what is made: any amount that is no part of a piece. A run that is not
    /// full wastes the facility's time, and that is the player's choice, which <see cref="Runs"/> shows.
    /// </summary>
    public long Quantity => Target is { } target ? _asked[_kind].Lots * target.Lot : 0;

    /// <summary>What an arrow beside the amount moves it by: a full run, since between two of them nothing gets done sooner.</summary>
    public long Step => Target?.FullRun ?? 0;

    /// <summary>How what is asked divides into runs and how long they take (<see cref="RunWords.Of"/>), or null with nothing to ask for.</summary>
    public string? Runs => Target is { } target ? RunWords.Of(target.Good, target.Lot, target.Shape, _asked[_kind].Lots) : null;

    /// <summary>The most a run makes and why (<see cref="RunWords.Most"/>), or null with nothing to ask for.</summary>
    public string? Most => Target is { } target ? RunWords.Most(target.Good, target.Lot, target.Shape) : null;

    /// <summary>The plan for what is asked now, made again on every refresh; null before one.</summary>
    public OrderPlan? Plan { get; private set; }

    /// <summary>
    /// Why the kernel refused the last placing, in its words, until the player changes what is asked. Kept
    /// apart from the plan, which the next refresh makes again and which may plan clean where the placing
    /// found something the planner does not check.
    /// </summary>
    public string? Refused { get; private set; }

    /// <summary>
    /// True when the last press found the plan changed since it was shown, showed the new one and placed
    /// nothing; cleared by the next press or a change of what is asked.
    /// </summary>
    public bool Replanned { get; private set; }

    /// <summary>The two seconds after a placing in which the button takes no press, whatever is asked meanwhile.</summary>
    public QueuingHold Queuing { get; } = new();

    private OrderRequest? Request =>
        Facility is { } facility && Target is { } target
            ? new OrderRequest(
                new ItemAmount(target.Item, Quantity),
                Recipe: target.Recipe,
                Rooms: new Dictionary<SchematicId, ExecutorId> { [target.Recipe] = facility })
            : null;

    /// <summary>
    /// The facility the inspector shows. True when it is another than before, which ends <see cref="Queuing"/>:
    /// the button is then for a facility that was asked for nothing. The targets are read again for another facility
    /// and when a recipe was unlocked, and otherwise stay the same list, which is how the view knows to leave its
    /// picker alone.
    /// </summary>
    public bool Show(WorldSnapshot snapshot, ExecutorState facility)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(facility);
        var another = Facility != facility.Id;
        if (!another && _unlocked.SequenceEqual(snapshot.UnlockedRecipes))
        {
            return false;
        }

        Facility = facility.Id;
        _kind = facility.Type;
        _unlocked = snapshot.UnlockedRecipes;
        Targets = _targets(snapshot, facility.Archetype);
        if (Targets.Count > 0)
        {
            _asked.TryAdd(_kind, (Targets[0].Recipe, Targets[0].Shape.FullRun));
        }

        if (!another)
        {
            return false;
        }

        Plan = null;
        Queuing.End();
        Changed();
        return true;
    }

    /// <summary>Another target, at one full run: the quantity was of the last item, and 48 components are 48 bulkheads only by accident.</summary>
    public void Select(int index)
    {
        if (Targets.Count == 0)
        {
            return;
        }

        var target = Targets[Math.Clamp(index, 0, Targets.Count - 1)];
        _asked[_kind] = (target.Recipe, target.Shape.FullRun);
        Changed();
    }

    /// <summary>An amount in milli-units, rounded up to a whole piece, or to the least a recipe makes, and never below one.</summary>
    public void SetQuantity(long milliUnits)
    {
        if (Target is not { } target)
        {
            return;
        }

        _asked[_kind] = (target.Recipe, Math.Max(1, IntMath.CeilDiv(Math.Max(0, milliUnits), target.Lot)));
        Changed();
    }

    private void Changed()
    {
        Replanned = false;
        Refused = null;
    }

    /// <summary>Makes the plan again against the world as it stands.</summary>
    public void Refresh() => Plan = Request is { } request ? _planner(request) : null;

    /// <summary>
    /// Places the order, once a press. While <see cref="Queuing"/>, with no plan or with a refused one,
    /// nothing is sent and the answer is null. The request is planned again first: the plan shown is
    /// up to a snapshot old, and one that now differs in anything the player reads is shown instead
    /// (<see cref="Replanned"/>), so the player only ever places what they have seen.
    /// </summary>
    public CommandResult? Place()
    {
        Replanned = false;
        if (Queuing.Active || Plan is not { Refusal: null } shown || Request is not { } request)
        {
            return null;
        }

        var plan = _planner(request);
        if (!ReadsTheSame(shown, plan))
        {
            Plan = plan;
            Replanned = true;
            return null;
        }

        var result = _placer(plan);
        Refused = (result as CommandRefused)?.Reason;
        if (result is CommandAccepted { Order: { } order })
        {
            Queuing.Start(order);
        }

        return result;
    }

    /// <summary>
    /// Whether two plans read the same to the player: the same job (recipe, amount, room), what it takes and where that
    /// comes from, overfill warning and refusal.
    /// The estimate is left out: it moves with every tick a room works, and the form does not show it.
    /// </summary>
    private static bool ReadsTheSame(OrderPlan shown, OrderPlan fresh) =>
        shown.Refusal == fresh.Refusal
        && shown.WillOverfillStorage == fresh.WillOverfillStorage
        && (shown.Job?.Schematic, shown.Job?.Lots, shown.Job?.Room) == (fresh.Job?.Schematic, fresh.Job?.Lots, fresh.Job?.Room)
        && shown.Takes.SequenceEqual(fresh.Takes);
}
