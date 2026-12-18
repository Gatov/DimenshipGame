using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.ShellModel;

/// <summary>
/// The Operations composer as the player left it: the mode, the slot or the produce target, the
/// quantity, the room picks and whether the last order was placed. Written by
/// <see cref="OrderComposerModel.ToState"/> when the view unmounts and read back by
/// <see cref="OrderComposerModel.FromState"/> when it mounts, because the zone frees the panel on every
/// view change, and an order being written that lived only in the panel was thrown away by a glance at
/// the vessel (UX-01).
/// <para>
/// No plan is kept: the plan is made again from what is asked on the first refresh after the mount,
/// against the world as it is then, so nothing stale is shown as current. The build target is kept by
/// facility, not by list index, because the list of unbuilt slots shrinks as they commission. The lock
/// is kept because a remount that offered the order just placed would let one press place it twice.
/// </para>
/// </summary>
public sealed record OrderComposerState(
    bool BuildMode,
    ExecutorId? BuildFacility,
    int ProduceIndex,
    long QuantityUnits,
    IReadOnlyDictionary<SchematicId, ExecutorId> Rooms,
    bool ApproveLocked);

/// <summary>
/// The Operations composer for the room programs (room programs spec, Decision 3): what to order, how
/// much, and which room runs each job, with no widget in sight. It replaced the plan composer, its
/// draft and its step editor, when the screens switched to orders (plan Task 11).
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
/// change (UX-01) is <see cref="ToState"/> and <see cref="FromState"/>: with no draft to lose, it is the
/// mode, the target, the quantity, the picks and the lock.
/// </para>
/// <para>
/// <b>APPROVE places what the world allows now.</b> The plan shown is the last refresh's, up to a
/// snapshot old, and a press between snapshots (paused, or the tick a room called the metal the plan
/// counted on) placed a plan the world had already moved past. <see cref="Approve"/> plans again first,
/// and when the new plan differs from the one shown in anything the player reads, it shows the new one
/// and places nothing on that press (<see cref="Replanned"/>); the player approves what they have seen.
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

    /// <summary>
    /// True when the last press of APPROVE found the plan changed since it was shown, showed the new one,
    /// and placed nothing; cleared by the next press or a change of what is asked.
    /// </summary>
    public bool Replanned { get; private set; }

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
        Replanned = false;
        Refused = null;
    }

    /// <summary>
    /// The rooms a job of <paramref name="recipe"/> may be given before approval: the built rooms of its
    /// kind, in declaration order. A room no line reaches is still offered, and the kernel refuses the
    /// pick with its reason, because a second copy of the planner's room rules here would one day offer
    /// a room the kernel refuses or hide one it takes.
    /// </summary>
    public static IReadOnlyList<ExecutorState> RoomsFor(SchematicDefinition recipe, WorldSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(snapshot);
        return snapshot.Executors
            .Where(e => e is { Built: true, Room: not null } && e.Type == recipe.RequiredFacilityType)
            .ToList();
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
    /// or unbound, nothing is sent and the answer is null. The request is planned again first; a plan
    /// that differs from the one shown is shown instead (<see cref="Replanned"/>) and nothing is sent.
    /// Placed, the composer locks; refused, it keeps the kernel's words in <see cref="Refused"/>. Returns
    /// what the kernel answered.
    /// </summary>
    public CommandResult? Approve()
    {
        Replanned = false;
        if (ApproveLocked || Plan is not { Refusal: null } shown || Placer is not { } place
            || Planner is not { } planner || Request is not { } request)
        {
            return null;
        }

        var plan = planner(request);
        if (!ReadsTheSame(shown, plan))
        {
            Plan = plan;
            Replanned = true;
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
    /// Whether two plans read the same to the player: the same jobs (recipe, runs, room), shortages, raw
    /// materials and where they come from, stock used and who else counts on it, overfill warning and refusal. The estimate is left out: it moves
    /// with every tick a room works, and the composer does not show it.
    /// </summary>
    private static bool ReadsTheSame(OrderPlan shown, OrderPlan fresh) =>
        shown.Refusal == fresh.Refusal
        && shown.WillOverfillStorage == fresh.WillOverfillStorage
        && shown.Jobs.Select(j => (j.Schematic, j.Runs, j.Room)).SequenceEqual(fresh.Jobs.Select(j => (j.Schematic, j.Runs, j.Room)))
        && shown.Shortages.SequenceEqual(fresh.Shortages)
        && shown.Raws.SequenceEqual(fresh.Raws)
        && shown.Uses.Count == fresh.Uses.Count
        && shown.Uses.Zip(fresh.Uses).All(pair =>
            pair.First.Item == pair.Second.Item && pair.First.Quantity == pair.Second.Quantity
            && pair.First.AlsoCountedOnBy.SequenceEqual(pair.Second.AlsoCountedOnBy));

    // ---- Park and restore (UX-01) ---------------------------------------------------------------

    /// <summary>The composer as it stands, for the next mount.</summary>
    public OrderComposerState ToState() =>
        new(BuildMode, SelectedBuildTarget?.Facility, ProduceIndex, QuantityUnits,
            new Dictionary<SchematicId, ExecutorId>(_rooms), ApproveLocked);

    /// <summary>
    /// Puts back what <see cref="ToState"/> kept. The build target is found again by facility and left
    /// where it is when the slot is no longer listed. The plan is not kept: the view's first refresh
    /// makes it again against the world as it is then.
    /// </summary>
    public void FromState(OrderComposerState kept)
    {
        ArgumentNullException.ThrowIfNull(kept);
        BuildMode = kept.BuildMode;
        if (kept.BuildFacility is { } facility
            && _visibleBuildTargets.FindIndex(t => t.Facility == facility) is var index and >= 0)
        {
            BuildIndex = index;
        }

        if (ProduceTargets.Count > 0)
        {
            ProduceIndex = Math.Clamp(kept.ProduceIndex, 0, ProduceTargets.Count - 1);
        }

        QuantityUnits = Math.Max(1, kept.QuantityUnits);
        _rooms.Clear();
        foreach (var (recipe, room) in kept.Rooms)
        {
            _rooms[recipe] = room;
        }

        ApproveLocked = kept.ApproveLocked;
        Replanned = false;
        Refused = null;
        Plan = null;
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
