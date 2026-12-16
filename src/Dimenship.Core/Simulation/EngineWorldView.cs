using Dimenship.Core.Content;
using Dimenship.Core.Planning;
using Dimenship.Core.Production;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// The live world as the planner sees it: built facilities and lines with their load, the free
/// stock in the main hold, the unlock set and item acceptance. Split out of the engine (R2.2),
/// which still implements <see cref="IWorldView"/> by forwarding here, so every caller that drafts
/// against an engine is unchanged.
/// <para>
/// It reads the state, the catalog and the engine's stateless collaborators and nothing else. The
/// planner is pure over this seam; a view that could reach the engine's per-tick scratch could make
/// a draft depend on when in a tick it was asked for.
/// </para>
/// <para>
/// <paramref name="cut"/> is a cut not yet applied (<see cref="AfterCut"/>): the tasks it names are
/// read as they will be cut, a production task at its cut run count and a transfer at its cut
/// quantity. That is what lets an amend plan against the load the world will have once its old
/// work is cut back, without cutting it first and undoing the cut on a refusal. A cut transfer
/// changes nothing a line's load reads, because that counts unfinished transfers and a cut finishes
/// none; it changes what a hangar still has bound for it (<see cref="HangarHasRoom"/>), which is
/// why an amended bot order is not told its own old delivery has taken its room.
/// </para>
/// </summary>
internal sealed class EngineWorldView(
    ContentCatalog catalog,
    WorldState state,
    Resolver resolve,
    StorageMath storages,
    RoomBudget budget,
    ItemAcceptance acceptance,
    IReadOnlyDictionary<TaskId, TaskAction>? cut = null)
    : IWorldView
{
    /// <summary>This view as it will read once <paramref name="cuts"/> is applied.</summary>
    public EngineWorldView AfterCut(IReadOnlyDictionary<TaskId, TaskAction> cuts) =>
        new(catalog, state, resolve, storages, budget, acceptance, cuts);

    public SchematicCatalog Schematics => catalog.Schematics;

    public bool Accepts(StorageId storage, ItemId item) => acceptance.Accepts(storage, item);

    public bool IsBot(ItemId item) => acceptance.IsBot(item);

    public bool IsHangar(StorageId storage) => acceptance.IsHangar(storage);

    /// <inheritdoc />
    /// <remarks>
    /// What is bound for the hangar is read off the task registry and not off the plans: every
    /// unfinished transfer into it, at what it has still to deliver. That is a plan's delivery not
    /// yet made, and also cargo a cancel left aboard a line (a cut transfer keeps what it loaded,
    /// and its plan is no longer active), which lands all the same. A standing transfer has no
    /// quantity, so only its cargo aboard is counted. The stock and the returning expeditions are
    /// <see cref="RoomBudget.FitsBesideReservations"/>'s, the one sum a launch is measured by too.
    /// It is asked <b>without</b> the cargo aboard (co-input plan, Calls 9): every unfinished
    /// transfer's undelivered remainder already includes what is aboard, and counting it twice would
    /// refuse a bot that fits. Each item's amounts are summed before they are measured, and floored
    /// once with the stock, so several deliveries of one bot are not each rounded down into room the
    /// hangar does not have.
    /// </remarks>
    public bool HangarHasRoom(StorageId hangar, ItemAmount bots)
    {
        var arriving = new List<ItemAmount> { bots };
        foreach (var task in state.Tasks.All)
        {
            if (task.IsFinished || task.Script.Action is not Transfer { To: var to } transfer || to != hangar)
            {
                continue;
            }

            var delivering = cut?.GetValueOrDefault(task.Id) as Transfer ?? transfer;
            var owed = (delivering.Quantity ?? task.LoadedQuantity) - task.MovedQuantity;
            if (owed <= 0)
            {
                continue;
            }

            var at = arriving.FindIndex(a => a.Item == delivering.Item);
            if (at < 0)
            {
                arriving.Add(new ItemAmount(delivering.Item, owed));
            }
            else
            {
                arriving[at] = arriving[at] with { Quantity = arriving[at].Quantity + owed };
            }
        }

        return budget.FitsBesideReservations(hangar, arriving, countAboard: false);
    }

    public StorageId Hold => state.Vessel.Hold;

    /// <summary>
    /// The unlock set is the world's, not the catalog's: it changes during play and differs
    /// between two players running the same build, which is the question that sorts campaign
    /// progress from rulebook.
    /// </summary>
    public bool IsUnlocked(SchematicId schematic) =>
        state.Progress.UnlockedSchematics.Contains(schematic);

    public IReadOnlyList<PlannerFacility> Facilities
    {
        get
        {
            var facilities = new List<PlannerFacility>(state.Vessel.Facilities.Count);
            foreach (var executor in state.Vessel.Facilities)
            {
                if (!executor.Built)
                {
                    continue;
                }

                // A passive source is listed, flagged, rather than left out: the planner never
                // chooses one, and a draft that names one is told it is not commandable instead of
                // being told it is unbuilt, which was true of nothing (#65 item 7).
                var archetype = resolve.Archetype(executor);

                var rate = resolve.WorkRate(executor);
                var queued = 0L;
                var occupied = false;
                var setups = new List<SchematicId>();
                if (executor.Configured is { } configured)
                {
                    setups.Add(configured);
                }

                if (executor.SwitchTarget is { } target && state.Tasks.Task(target) is { } loading
                    && !setups.Contains(loading.Produce.Schematic))
                {
                    setups.Add(loading.Produce.Schematic);
                }

                foreach (var task in resolve.Queued(executor))
                {
                    if (task.IsFinished)
                    {
                        continue;
                    }

                    var produce = cut?.GetValueOrDefault(task.Id) as Produce ?? task.Produce;
                    if (!setups.Contains(produce.Schematic))
                    {
                        setups.Add(produce.Schematic);
                    }

                    // A standing order has no remaining run count to add up. Expressing it as one
                    // would mean choosing a large number, which is the placeholder this replaced.
                    if (produce.Runs is { } requested)
                    {
                        var effort = catalog.Schematics.Get(produce.Schematic).EffortPerRun.Value;
                        queued += (requested - task.CompletedRuns) * IntMath.CeilDiv(effort, rate);
                    }
                    else
                    {
                        occupied = true;
                    }
                }

                facilities.Add(new PlannerFacility(
                    executor.Id,
                    archetype.Type,
                    executor.LocalStorage,
                    queued,
                    occupied,
                    rate,
                    archetype.Commandable,
                    setups,
                    resolve.SwitchOverTicks(executor)));
            }

            return facilities;
        }
    }

    public IReadOnlyList<PlannerTransport> TransportLines
    {
        get
        {
            var lines = new List<PlannerTransport>(state.Vessel.Transports.Count);
            foreach (var hauler in state.Vessel.Transports)
            {
                if (!hauler.Built)
                {
                    continue;
                }

                var queued = 0L;
                foreach (var task in resolve.Queued(hauler))
                {
                    if (!task.IsFinished)
                    {
                        queued++;
                    }
                }

                lines.Add(new PlannerTransport(
                    hauler.Id,
                    hauler.From,
                    hauler.To,
                    queued,
                    resolve.Throughput(hauler),
                    hauler.LengthTicks));
            }

            return lines;
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// Free stock: what is in the hold less what is held there for committed plans (K6b). Stock
    /// held for another plan is stock this plan cannot take, so counting it would plan a haul that
    /// waits on <see cref="PostponeReason.MaterialClaimed"/> for good, which is the race the claims
    /// exist to end.
    /// </remarks>
    public long InHold(ItemId item) => storages.Free(state.Vessel.Hold, item);

    /// <inheritdoc />
    /// <remarks>
    /// The miners are found by rule, never named: every bot some site with a yield requires. Stock
    /// is read physically present (<see cref="StorageMath.TotalOf"/>), whoever holds it, since a
    /// bot held for the plan that made it is still a bot aboard. A production task is read as it
    /// will be cut (<see cref="AfterCut"/>), so an amend that cuts the last miner's runs plans as a
    /// vessel without one. A belt is read whether its line is built or not: cargo aboard always
    /// arrives.
    /// <para>
    /// Story locks are not read (<see cref="StoryLock.ClosedBy"/>). That is harmless on shipped
    /// content, where the one story-locked site yields nothing and so names no miner. If a yielding
    /// site were story-locked and its bot the vessel's only miner, this would answer true while no
    /// launch could reach the yield, and the planner would plan on Matter Mix that cannot arrive
    /// instead of falling back to hydrogen; the fix then is to skip a site that
    /// <see cref="StoryLock.ClosedBy"/> names when collecting the miners.
    /// </para>
    /// </remarks>
    public bool CanMine
    {
        get
        {
            var miners = new HashSet<ItemId>();
            foreach (var site in catalog.Strata)
            {
                if (site.Yields.Count == 0)
                {
                    continue;
                }

                foreach (var required in site.Requires)
                {
                    if (acceptance.IsBot(required.Item))
                    {
                        miners.Add(required.Item);
                    }
                }
            }

            if (miners.Count == 0)
            {
                return false;
            }

            foreach (var miner in miners)
            {
                if (storages.TotalOf(miner) > 0)
                {
                    return true;
                }
            }

            foreach (var line in state.Vessel.Transports)
            {
                foreach (var slot in line.Belt)
                {
                    if (slot is { } cargo && miners.Contains(cargo.Item))
                    {
                        return true;
                    }
                }
            }

            foreach (var mission in state.Missions.Missions)
            {
                if (mission.IsUnderWay && mission.Manifest.Any(a => miners.Contains(a.Item)))
                {
                    return true;
                }
            }

            foreach (var task in state.Tasks.All)
            {
                if (task.IsFinished || !task.IsProduce)
                {
                    continue;
                }

                var produce = cut?.GetValueOrDefault(task.Id) as Produce ?? task.Produce;
                if ((produce.Runs is null || produce.Runs > task.CompletedRuns)
                    && miners.Contains(catalog.Schematics.Get(produce.Schematic).Output.Item))
                {
                    return true;
                }
            }

            return false;
        }
    }
}

/// <summary>
/// A world as an amend plans against it: the inner view, except that the stock the amended plan
/// holds in the main hold counts as supply. That stock is the plan's own, and a replan that ignored
/// it would order production for material it is about to keep. A decorator over any view rather
/// than a second copy of the engine's, so the two cannot drift apart on anything but supply.
/// </summary>
internal sealed class AmendView(IWorldView inner, ClaimLedger claims, PlanId plan) : IWorldView
{
    public SchematicCatalog Schematics => inner.Schematics;

    public StorageId Hold => inner.Hold;

    public IReadOnlyList<PlannerFacility> Facilities => inner.Facilities;

    public IReadOnlyList<PlannerTransport> TransportLines => inner.TransportLines;

    public long InHold(ItemId item) => inner.InHold(item) + claims.Held(plan, inner.Hold, item);

    public bool CanMine => inner.CanMine;

    public bool IsUnlocked(SchematicId schematic) => inner.IsUnlocked(schematic);

    public bool Accepts(StorageId storage, ItemId item) => inner.Accepts(storage, item);

    public bool IsBot(ItemId item) => inner.IsBot(item);

    public bool IsHangar(StorageId storage) => inner.IsHangar(storage);

    public bool HangarHasRoom(StorageId hangar, ItemAmount bots) => inner.HangarHasRoom(hangar, bots);
}
