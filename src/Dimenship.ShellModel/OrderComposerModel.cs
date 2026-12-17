using Dimenship.Core.Orders;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.ShellModel;

/// <summary>
/// The Operations composer for the room programs (room programs spec, Decision 3; plan Task 10): what
/// to order, how much, and which room runs each job, with no widget in sight. It stands beside
/// <see cref="ComposerModel"/>, which the Godot shell still binds until Task 11 switches the screen and
/// Task 12 deletes the plan composer with the plans.
/// <para>
/// <b>It loses undo, locks, line picks and step edits.</b> Before approval the player changes only the
/// quantity (<see cref="SetQuantity"/>) and a job's room (<see cref="SetRoom"/>); everything else is the
/// kernel's. So there is no draft to keep and nothing to adjust: the plan is made again from the request
/// on every <see cref="Refresh"/>, against storage as it stands, and the room picks are part of the
/// request (<see cref="OrderRequest.Rooms"/>), which is what keeps them through a refresh. A pick for a
/// recipe the plan no longer uses is ignored by the planner and kept here, so it comes back with its job
/// when the quantity does.
/// </para>
/// <para>
/// <b>Approving never edits an order already placed.</b> <see cref="Approve"/> places a new order once
/// and locks, as the plan composer's lock does and for its reason: every refresh after a placing makes a
/// fresh plan, and without the lock a second press would place the same order again. Only a real change
/// of what is asked (mode, target, quantity, room) unlocks.
/// </para>
/// <para>
/// The kernel is reached through two delegates the view binds: <see cref="Planner"/> (the engine's
/// <c>PlanOrder</c>, which is pure) and <see cref="Placer"/> (<c>PlaceOrder</c> through the shell's
/// command path). Unbound, the model plans nothing and places nothing. Park and restore across a view
/// change (UX-01) is left to Task 11, which knows what the new screen keeps; with no draft to lose, it is
/// the mode, the target, the quantity and the picks.
/// </para>
/// </summary>
public sealed class OrderComposerModel
{
    private readonly IReadOnlyList<BuildTarget> _buildTargets;
    private readonly Dictionary<SchematicId, ExecutorId> _rooms = new();
    private List<BuildTarget> _visibleBuildTargets;
    private List<ExecutorId> _visibleBuildIds;

    /// <summary>
    /// Starts optimistic, as the plan composer does: before the first snapshot nothing is known to be
    /// built, so every build target is provisionally visible. The first <see cref="Refresh"/> corrects it.
    /// </summary>
    public OrderComposerModel(IReadOnlyList<BuildTarget> buildTargets, IReadOnlyList<ProduceTarget> produceTargets)
    {
        _buildTargets = buildTargets;
        ProduceTargets = produceTargets;
        _visibleBuildTargets = buildTargets.ToList();
        _visibleBuildIds = buildTargets.Select(t => t.Facility).ToList();
    }

    /// <summary>Plans a request against the world as it stands; bound to the engine's <c>PlanOrder</c>.</summary>
    public Func<OrderRequest, OrderPlan>? Planner { get; set; }

    /// <summary>Places a plan as a new order; bound to <c>PlaceOrder</c> through the shell's command path.</summary>
    public Func<OrderPlan, CommandResult>? Placer { get; set; }

    public bool BuildMode { get; private set; } = true;

    public int BuildIndex { get; private set; }

    public int ProduceIndex { get; private set; }

    public long QuantityUnits { get; private set; } = 1;

    /// <summary>The plan for what is asked now, made again on every refresh; null before one or unbound.</summary>
    public OrderPlan? Plan { get; private set; }

    /// <summary>
    /// Why the kernel refused the last approval, in its words, until the player changes what is asked.
    /// Kept apart from the plan, which the next refresh makes again and which may plan clean where the
    /// placing found something the planner does not check.
    /// </summary>
    public string? Refused { get; private set; }

    /// <summary>Set the moment an order is placed, cleared by a real change of what is asked; never by a refresh.</summary>
    public bool ApproveLocked { get; private set; }

    /// <summary>The player's room picks, by recipe, as the request carries them.</summary>
    public IReadOnlyDictionary<SchematicId, ExecutorId> Rooms => _rooms;

    public IReadOnlyList<BuildTarget> VisibleBuildTargets => _visibleBuildTargets;

    public IReadOnlyList<ProduceTarget> ProduceTargets { get; }

    /// <summary>The selected build target, clamped against the visible list as the plan composer's is.</summary>
    public BuildTarget? SelectedBuildTarget =>
        _visibleBuildTargets.Count == 0
            ? null
            : _visibleBuildTargets[Math.Clamp(BuildIndex, 0, _visibleBuildTargets.Count - 1)];

    /// <summary>The selected produce target, clamped the same way.</summary>
    public ProduceTarget? SelectedProduceTarget =>
        ProduceTargets.Count == 0
            ? null
            : ProduceTargets[Math.Clamp(ProduceIndex, 0, ProduceTargets.Count - 1)];

    /// <summary>
    /// What is asked: a build target's one unit into its own buffer with the slot as its assembly
    /// target, or a produce target at the quantity, to its destination and on its recipe if it names one,
    /// with the player's room picks either way. Null with nothing to ask for.
    /// </summary>
    public OrderRequest? Request
    {
        get
        {
            var rooms = _rooms.Count == 0 ? null : new Dictionary<SchematicId, ExecutorId>(_rooms);
            if (BuildMode)
            {
                return SelectedBuildTarget is { } build ? build.Order.Request with { Rooms = rooms } : null;
            }

            return SelectedProduceTarget is { } target
                ? new OrderRequest(
                    new ItemAmount(target.Item, QuantityUnits * Units.MilliPerUnit), target.Destination, null, target.Recipe, rooms)
                : null;
        }
    }

    // ---- Choosing what to order ------------------------------------------------------------------
    // Each choice unlocks, because it is a real change of what is asked. None of them plans: the view
    // follows each with Refresh(snapshot). A new target forgets the room picks, which were for its jobs.

    /// <summary>Switches mode. False, and nothing changes, when already in it.</summary>
    public bool SetMode(bool build)
    {
        if (BuildMode == build)
        {
            return false;
        }

        BuildMode = build;
        Changed(forgetRooms: true);
        return true;
    }

    public void SelectBuildTarget(int index)
    {
        BuildIndex = index;
        Changed(forgetRooms: true);
    }

    public void SelectProduceTarget(int index)
    {
        ProduceIndex = index;
        Changed(forgetRooms: true);
    }

    /// <summary>
    /// The inspector's request to build one slot: Build mode, on that slot if it is still listed.
    /// Returns whether the slot was found.
    /// </summary>
    public bool OpenBuild(ExecutorId facility)
    {
        var index = _visibleBuildTargets.FindIndex(t => t.Facility == facility);
        var moved = !BuildMode || (index >= 0 && index != BuildIndex);
        BuildMode = true;
        if (index >= 0)
        {
            BuildIndex = index;
        }

        Changed(forgetRooms: moved);
        return index >= 0;
    }

    /// <summary>A produce quantity in whole units, never below one. The room picks stay.</summary>
    public void SetQuantity(long units)
    {
        QuantityUnits = Math.Max(1, units);
        Changed(forgetRooms: false);
    }

    /// <summary>
    /// The room that runs <paramref name="recipe"/>'s job, which the kernel then checks at planning and at
    /// placing (built, able, the recipe its type's). The view offers only rooms of the job's type.
    /// </summary>
    public void SetRoom(SchematicId recipe, ExecutorId room)
    {
        _rooms[recipe] = room;
        Changed(forgetRooms: false);
    }

    private void Changed(bool forgetRooms)
    {
        if (forgetRooms)
        {
            _rooms.Clear();
        }

        ApproveLocked = false;
        Refused = null;
    }

    // ---- Keeping the plan current ----------------------------------------------------------------

    /// <summary>
    /// Brings the composer up to date with <paramref name="snapshot"/>: the visible build targets, then
    /// the plan made again from <see cref="Request"/>. Returns whether the visible build targets changed,
    /// so the view rebuilds its picker only then.
    /// </summary>
    public bool Refresh(WorldSnapshot? snapshot)
    {
        var targetsChanged = snapshot is not null && RefreshVisibleBuildTargets(snapshot);
        Plan = Planner is { } plan && Request is { } request ? plan(request) : null;
        return targetsChanged;
    }

    /// <summary>
    /// Which build targets are still unbuilt with a ready space, as the plan composer reads them. A slot
    /// that commissions under the selection moves it, and in Build mode that is a change of what is asked.
    /// </summary>
    private bool RefreshVisibleBuildTargets(WorldSnapshot snapshot)
    {
        var visible = _buildTargets.Where(t => StillUnbuilt(t.Facility, snapshot)).ToList();
        var ids = visible.Select(t => t.Facility).ToList();
        if (ids.SequenceEqual(_visibleBuildIds))
        {
            return false;
        }

        var selected = SelectedBuildTarget?.Facility;
        _visibleBuildTargets = visible;
        _visibleBuildIds = ids;
        BuildIndex = selected is { } id ? Math.Max(0, visible.FindIndex(t => t.Facility == id)) : 0;

        if (BuildMode && SelectedBuildTarget?.Facility != selected)
        {
            Changed(forgetRooms: true);
        }

        return true;
    }

    private static bool StillUnbuilt(ExecutorId facility, WorldSnapshot snapshot) =>
        snapshot.Executors.FirstOrDefault(e => e.Id == facility) is not { } row
        || (!row.Built && row.Space.State == SpaceState.Ready);

    // ---- Approve and discard ---------------------------------------------------------------------

    /// <summary>
    /// Places the plan as a new order, exactly once. Locked, with no plan, with a plan the planner refused,
    /// or unbound, nothing is sent and the answer is null. Placed, the composer locks; refused, it keeps
    /// the kernel's words in <see cref="Refused"/>. Returns what the kernel answered.
    /// </summary>
    public CommandResult? Approve()
    {
        if (ApproveLocked || Plan is not { Refusal: null } plan || Placer is not { } place)
        {
            return null;
        }

        var result = place(plan);
        if (result is CommandAccepted)
        {
            ApproveLocked = true;
            Refused = null;
        }
        else if (result is CommandRefused refused)
        {
            Refused = refused.Reason;
        }

        return result;
    }

    /// <summary>
    /// Forgets the plan and the picks and puts the composer back to its defaults, both modes at once. It
    /// does not lock: a discard starts an order, it does not place one.
    /// </summary>
    public void Discard()
    {
        Plan = null;
        BuildIndex = 0;
        ProduceIndex = 0;
        QuantityUnits = 1;
        Changed(forgetRooms: true);
    }
}
