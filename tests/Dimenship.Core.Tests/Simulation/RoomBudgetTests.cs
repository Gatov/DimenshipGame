using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// <see cref="RoomBudget"/> on its own, over a world with no engine stepping it: admission, the
/// floors, bookable room, the shares and the run rule of
/// <c>docs/superpowers/specs/2026-12-16-co-input-room-design.md</c> (Decisions 1 to 4), each one a
/// reading of the one sum <c>L = Σ_X Vol(max(Stock + Aboard + Pending, Floor))</c>. The engine
/// does not ask any of this yet; these pin the arithmetic the spec's liveness argument rests on, so
/// a rule that drifts from it fails here before a vessel deadlocks.
/// <para>
/// Every made-up item fills a full-hold buffer at 1,000, so one of it is a thousandth of the
/// buffer's volume and every sum below can be read in units.
/// </para>
/// </summary>
public class RoomBudgetTests
{
    private static readonly StorageId Hold = WorldBuilder.Hold;
    private static readonly StorageId Buffer = new("buffer");
    private static readonly ExecutorId Maker = new("maker");
    private static readonly ExecutorId Feed = new("feed");

    private static readonly ItemId A = new("a");
    private static readonly ItemId B = new("b");
    private static readonly ItemId C = new("c");
    private static readonly ItemId D = new("d");
    private static readonly ItemId E = new("e");
    private static readonly ItemId Q = new("q");
    private static readonly ItemId R = new("r");
    private static readonly ItemId U = new("u");
    private static readonly ItemId W = new("w");
    private static readonly ItemId X = new("x");
    private static readonly ItemId Y = new("y");
    private static readonly ItemId Z = new("z");

    /// <summary>A 200 → X 10.</summary>
    private static readonly SchematicId MakeX = new("make_x");

    /// <summary>B 200 → Y 10.</summary>
    private static readonly SchematicId MakeY = new("make_y");

    /// <summary>C 700 → Z 10: a kit too big to fit beside the first two.</summary>
    private static readonly SchematicId MakeZ = new("make_z");

    /// <summary>D 10 → W 50: a tiny kit with a bulky output.</summary>
    private static readonly SchematicId MakeW = new("make_w");

    /// <summary>A 300 → Y 10: a second schematic taking more of the same input.</summary>
    private static readonly SchematicId MoreX = new("more_x");

    /// <summary>A 200 + B 200 → Q 10: a run with a co-input.</summary>
    private static readonly SchematicId Pair = new("pair");

    /// <summary>E 100 → R 50: what an idle facility is set up for.</summary>
    private static readonly SchematicId Other = new("other");

    private const long Unit = StorageArchetype.FullVolume / 1_000;

    /// <summary>
    /// Every item at 1,000 a full buffer, the schematics above, a hold, the buffer and a feed into
    /// it. No facility yet: each test says what works out of the buffer and what it has queued.
    /// </summary>
    private static WorldBuilder Vessel(long qOutput = 10)
    {
        var world = new WorldBuilder();
        foreach (var item in new[] { A, B, C, D, E, Q, R, U, W, X, Y, Z })
        {
            world.Item(item, holdCapacity: 1_000);
        }

        return world
            .Storage(Hold)
            .Storage(Buffer)
            .Transport(Feed, Hold, Buffer, 1_000, lengthTicks: 3)
            .Schematic(MakeX, new ItemAmount(X, 10), FacilityType.Factory, inputs: new ItemAmount(A, 200))
            .Schematic(MakeY, new ItemAmount(Y, 10), FacilityType.Factory, inputs: new ItemAmount(B, 200))
            .Schematic(MakeZ, new ItemAmount(Z, 10), FacilityType.Factory, inputs: new ItemAmount(C, 700))
            .Schematic(MakeW, new ItemAmount(W, 50), FacilityType.Factory, inputs: new ItemAmount(D, 10))
            .Schematic(MoreX, new ItemAmount(Y, 10), FacilityType.Factory, inputs: new ItemAmount(A, 300))
            .Schematic(Pair, new ItemAmount(Q, qOutput), FacilityType.Factory,
                inputs: new[] { new ItemAmount(A, 200), new ItemAmount(B, 200) })
            .Schematic(Other, new ItemAmount(R, 50), FacilityType.Factory, inputs: new ItemAmount(E, 100));
    }

    /// <summary>The four schematics queued in order on one unconfigured maker: room for the first two kits only.</summary>
    private static Collaborators FourQueued() =>
        Collaborators.Over(Vessel()
            .Producer(Maker, FacilityType.Factory, null, storage: Buffer)
            .Task(MakeX, 1, Maker)
            .Task(MakeY, 1, Maker)
            .Task(MakeZ, 1, Maker)
            .Task(MakeW, 1, Maker));

    /// <summary>One run of the pair queued on a maker set up for it.</summary>
    private static Collaborators PairQueued() =>
        Collaborators.Over(Vessel()
            .Producer(Maker, FacilityType.Factory, Pair, storage: Buffer)
            .Task(Pair, 1, Maker));

    [Test]
    public void Admission_IsTheLongestPrefixWhoseKitsFit_InTaskIdOrder()
    {
        // The first two kits and outputs take 420 units; the third's 700 of C would take the
        // buffer to 1,130. The fourth's ten units of D would fit, and is still not admitted: the
        // prefix ends at the first task that does not fit, so no later order jumps an older one.
        var world = FourQueued();
        var queued = Queue(world, Maker);

        var admitted = world.Budget.Admit(Buffer);

        Assert.That(admitted.Tasks, Is.EqualTo(new[] { queued[0], queued[1] }));
        Assert.That(admitted.NeedIn, Is.EqualTo(new[] { new ItemAmount(A, 200), new ItemAmount(B, 200) }));
        Assert.That(admitted.NeedOut, Is.EqualTo(new[] { new ItemAmount(X, 10), new ItemAmount(Y, 10) }));
        Assert.That(world.Budget.KitHolds(Buffer, admitted), Is.True);
    }

    [Test]
    public void AHeldTask_StaysInThePrefix()
    {
        // Dropping a held task and re-admitting it on release is what could shrink the prefix and
        // strand a later plan's half-delivered kit (spec Decision 2, rule 3).
        var world = FourQueued();
        var queued = Queue(world, Maker);
        world.State.Tasks.Task(queued[0])!.Held = true;

        Assert.That(world.Budget.Admit(Buffer).Tasks, Is.EqualTo(new[] { queued[0], queued[1] }));
    }

    [Test]
    public void NeedIn_IsTheMostOneRunOfAnyAdmittedSchematicTakes_NotTheSum()
    {
        // One run at a time: the buffer keeps room for the larger of the two kits of A, never both.
        var world = Collaborators.Over(Vessel()
            .Producer(Maker, FacilityType.Factory, null, storage: Buffer)
            .Task(MakeX, 1, Maker)
            .Task(MoreX, 1, Maker));

        var admitted = world.Budget.Admit(Buffer);

        Assert.That(admitted.Tasks, Has.Count.EqualTo(2));
        Assert.That(admitted.NeedIn, Is.EqualTo(new[] { new ItemAmount(A, 300) }));
        Assert.That(admitted.Floor(A), Is.EqualTo(300));
    }

    [Test]
    public void NeedOut_IsEmpty_WithNothingQueued_HoweverTheFacilitiesAreSetUp()
    {
        // Two built makers set up for X and an unbuilt slot set up for Y share the buffer, and none
        // has anything queued. A facility's configured schematic keeps no floor: an output floor
        // comes only from an admitted task, so a facility set up for work nobody has ordered holds
        // no room against the work that is ordered (the reactor unit's floor that kept the factory
        // unit's kit out of Factory Alpha's buffer for good).
        var twin = new ExecutorId("twin");
        var slot = new ExecutorId("slot");
        var world = Collaborators.Over(Vessel()
            .Producer(Maker, FacilityType.Factory, MakeX, storage: Buffer)
            .Producer(twin, FacilityType.Factory, MakeX, storage: Buffer)
            .Producer(slot, FacilityType.Factory, MakeY, storage: Buffer, builtAtStart: false));

        var admitted = world.Budget.Admit(Buffer);

        Assert.That(admitted.Tasks, Is.Empty);
        Assert.That(admitted.NeedIn, Is.Empty);
        Assert.That(admitted.NeedOut, Is.Empty);
    }

    [Test]
    public void NeedOut_CountsEveryAdmittedOutput_NotOnlyTheBulkiest()
    {
        // A maker set up for X with Y, W and X queued: one output of an item cannot stand in for the
        // room another needs, so each item has its floor, in the order the admitted tasks name them.
        var world = Collaborators.Over(Vessel()
            .Producer(Maker, FacilityType.Factory, MakeX, storage: Buffer)
            .Task(MakeY, 1, Maker)
            .Task(MakeW, 1, Maker)
            .Task(MakeX, 1, Maker));

        var admitted = world.Budget.Admit(Buffer);

        Assert.That(admitted.Tasks, Has.Count.EqualTo(3));
        Assert.That(admitted.NeedOut,
            Is.EqualTo(new[] { new ItemAmount(Y, 10), new ItemAmount(W, 50), new ItemAmount(X, 10) }));
    }

    [Test]
    public void ATaskWithNothingLeftToDeposit_StaysInThePrefix_AndKeepsNoOutputRoom()
    {
        // A cut leaves the task a switch-over is loading toward unfinished, with every run done and
        // none in progress, until the countdown ends (D1, Decision 4). It keeps its place, as every
        // unfinished task does, and no room for an output that will never come: that floor, once the
        // cut plan's holding of the output went free, stopped being met by it and the sum rose for
        // the switch-over's length (fix round 1).
        var world = Collaborators.Over(Vessel()
            .Producer(Maker, FacilityType.Factory, null, storage: Buffer)
            .Task(MakeY, 1, Maker)
            .Task(MakeX, 1, Maker));
        var queued = Queue(world, Maker);
        world.State.Tasks.Task(queued[1])!.Replace(world.State.Tasks.Task(queued[1])!.Script with
        {
            Action = new Produce(MakeX, 0),
        });

        var admitted = world.Budget.Admit(Buffer);

        Assert.That(admitted.Tasks, Is.EqualTo(new[] { queued[0], queued[1] }));
        Assert.That(admitted.NeedIn, Is.EqualTo(new[] { new ItemAmount(B, 200) }));
        Assert.That(admitted.NeedOut, Is.EqualTo(new[] { new ItemAmount(Y, 10) }));
    }

    [Test]
    public void AnInputOnlyUnadmittedWorkTakes_IsNotBookable()
    {
        // C and D are taken only by the third and fourth tasks, which wait for admission. Arriving
        // early they would fill the room those tasks' own floors will need, so they wait at their
        // source (spec Decision 2, rule 1). A, an admitted input, books up to its share: the room
        // after the two output floors, 980 units, split evenly between A's kit and B's.
        var world = FourQueued();
        var admitted = world.Budget.Admit(Buffer);

        Assert.That(world.Budget.Bookable(Buffer, C, admitted), Is.Zero);
        Assert.That(world.Budget.Bookable(Buffer, D, admitted), Is.Zero);
        Assert.That(world.Budget.Bookable(Buffer, A, admitted), Is.EqualTo(490));
    }

    [Test]
    public void AnItemNoQueuedWorkTakes_IsBookableUpToTheRoom()
    {
        // A construction unit bound for its unbuilt slot: nothing queued takes it, and nothing
        // queued keeps a floor, so it books the whole buffer.
        var world = Collaborators.Over(Vessel()
            .Producer(Maker, FacilityType.Factory, MakeX, storage: Buffer, builtAtStart: false, constructionUnit: U));
        var admitted = world.Budget.Admit(Buffer);

        Assert.That(world.Budget.Bookable(Buffer, U, admitted), Is.EqualTo(1_000));

        world.Storage.Deposit(Buffer, U, 300);
        Aboard(world, U, 100);
        Assert.That(world.Budget.Bookable(Buffer, U, admitted), Is.EqualTo(600), "stock and cargo aboard both count");
    }

    [Test]
    public void FreeStockClaimedByAPlan_RaisesNothing_BesideWorkQueuedByHand()
    {
        // The pair is queued by hand, so its kit is met from free stock. 300 A lies free beside it.
        // When a plan's claim takes that A (AllocateFree), the stock is the plan's and the pair can
        // no longer spend it; counted as the plan's alone, the pair's kit would need its 200 A
        // again and the sum would rise by it, which no booking checked. Work queued by hand counts
        // every plan's stock above that plan's floor towards its own floor, so a reallocation moves
        // stock between two things the sum already counts alike.
        var world = PairQueued();
        world.Storage.Deposit(Buffer, A, 300);
        var admitted = world.Budget.Admit(Buffer);
        var before = world.Budget.Bookable(Buffer, U, admitted);

        world.State.Claims.Change(new PlanId(9), Buffer, A, 300);

        Assert.That(world.Budget.Bookable(Buffer, U, world.Budget.Admit(Buffer)), Is.EqualTo(before));
        Assert.That(world.Budget.KitHolds(Buffer, admitted), Is.True);
    }

    [Test]
    public void ABooking_NeverTakesAnUnfilledKitsRoom()
    {
        // The pair's kit of A is in, B's is not. A delivery of something no queued work takes (an
        // admitted input of a two-input buffer is held tighter still, by its share) fills the
        // buffer to everything above B's missing kit and the pair's output floor, and no further:
        // 1,000 − 200 A − 200 B − 10 Q = 590.
        var world = PairQueued();
        world.Storage.Deposit(Buffer, A, 200);
        var admitted = world.Budget.Admit(Buffer);

        Assert.That(world.Budget.Bookable(Buffer, U, admitted), Is.EqualTo(590));

        Aboard(world, U, 590);
        Assert.That(world.Budget.KitHolds(Buffer, admitted), Is.True);
        Assert.That(world.Budget.Bookable(Buffer, U, admitted), Is.Zero, "and no further");
        Assert.That(world.Budget.Bookable(Buffer, B, admitted), Is.EqualTo(200), "B's kit is still there to book");
    }

    [Test]
    public void ABookingWithinItsKit_IsAllowed_WhenTheBufferIsAtTheEdge()
    {
        // The buffer is exactly at the edge: A's kit, B's missing kit, the output floor and stranded
        // U add up to the whole of it. B tops its floor up and raises the sum by nothing.
        var world = PairQueued();
        world.Storage.Deposit(Buffer, A, 200);
        world.Storage.Deposit(Buffer, U, 590);
        var admitted = world.Budget.Admit(Buffer);
        Assert.That(admitted.Tasks, Has.Count.EqualTo(1), "fixture: the pair is admitted");

        Assert.That(world.Budget.Bookable(Buffer, B, admitted), Is.EqualTo(200));
        Assert.That(world.Budget.Bookable(Buffer, A, admitted), Is.Zero, "A's kit is full, and nothing is above it");
        Assert.That(world.Budget.Bookable(Buffer, U, admitted), Is.Zero);

        Aboard(world, B, 200);
        Assert.That(world.Budget.KitHolds(Buffer, admitted), Is.True);
    }

    [Test]
    public void ABookingWithinAKit_IsAllowed_BesideAnIdleFacilitysSetUp_AtTheAdmissionEdge()
    {
        // The case the plan review found. The first version of spec Decisions 2 and 3 held back, for
        // an idle facility, the bulkiest output it might start next; booking counted that reserve and
        // admission did not, and B was refused at the admission edge for good. The revised floors
        // count no reserve for a facility's set-up at all, so the maker set up for R holds nothing,
        // and A fills the buffer to the edge of the pair's own floors: 750 A, B's 200 and Q's 50.
        // B's kit tops its floor up and is always bookable.
        var world = Collaborators.Over(Vessel(qOutput: 50)
            .Producer(Maker, FacilityType.Factory, Other, storage: Buffer)
            .Task(Pair, 1, Maker));
        world.Storage.Deposit(Buffer, A, 750);
        var admitted = world.Budget.Admit(Buffer);

        Assert.That(admitted.Tasks, Has.Count.EqualTo(1), "fixture: the pair is admitted");
        Assert.That(admitted.NeedOut, Is.EqualTo(new[] { new ItemAmount(Q, 50) }),
            "the idle maker's set-up keeps no floor; the pair's output does");
        Assert.That(world.Budget.KitHolds(Buffer, admitted), Is.True);

        world.Storage.Deposit(Buffer, A, 1);
        Assert.That(world.Budget.Admit(Buffer).Tasks, Is.Empty, "one more A must be past the admission edge");
        world.Storage.Withdraw(Buffer, A, 1);

        Assert.That(world.Budget.Bookable(Buffer, B, admitted), Is.GreaterThanOrEqualTo(200));

        Aboard(world, B, 200);
        Assert.That(world.Budget.KitHolds(Buffer, admitted), Is.True);
        Assert.That(world.Budget.Admit(Buffer).Tasks, Is.EqualTo(admitted.Tasks), "booking the kit keeps the pair admitted");
    }

    [Test]
    public void TheAdmittedPrefix_KeepsEveryUnfinishedTask_AcrossARunsStartAndCompletion()
    {
        // Factory Alpha, idle and set up for pressing, with one run each of forming, pressing and
        // finishing queued by hand. Stocked with 21,900 kg of Basic Metals and one run's Components,
        // and no Hardened Blanks at all, the sum is exactly full: 876 + 32 (the Hardened Blanks' floor,
        // their whole kit still to come) + 20 (the Components' floor is the bulkheads' kit and the
        // pressing's output) + 32 (Plate Blanks) + 40 (Bulkheads) = 1,000 permille, and all three
        // are admitted at the edge. Every step below is a change the engine makes; after each, the
        // prefix keeps every task still unfinished, the kit still fits, and every admitted input's
        // shortfall (the finishing's 800 kg of Hardened Blanks) is still bookable.
        //
        // The completion is the step the first version of spec Decision 3 failed. The pressing's
        // start frees 3.2 permille of metal, so the sum reads about 997 at its completion; an idle
        // facility that reserved its bulkiest output again (+40) would ask for about 1,037, room the
        // buffer does not have, and the Hardened Blanks' booking would be refused below their kit.
        var state = Shipped.State();
        var engine = new SimulationEngine(Shipped.Catalog, state);
        var form = QueueByHand(engine, FormBlanks);
        var press = QueueByHand(engine, DefaultVessel.PressComponents);
        var finish = QueueByHand(engine, AssembleBulkheads);

        var world = Collaborators.Over(Shipped.Catalog, state);
        var buffer = state.Vessel.Storages.Single(s => s.Id == DefaultVessel.FactoryABuffer);
        var factory = state.Vessel.Facilities.Single(f => f.Id == DefaultVessel.FactoryA);
        world.Storage.Deposit(buffer.Id, DefaultVessel.BasicMetals, 21_900_000);
        world.Storage.Deposit(buffer.Id, DefaultVessel.Component, 4_000);

        var admitted = world.Budget.Admit(buffer.Id);
        Assert.That(admitted.Tasks, Is.EqualTo(new[] { form.Id, press.Id, finish.Id }), "fixture: all three admitted");
        Assert.That(world.Storage.FillPermille(buffer.Id), Is.EqualTo(880), "fixture: what is physically in");

        void StillAdmitted(string step)
        {
            var now = world.Budget.Admit(buffer.Id);
            foreach (var id in admitted.Tasks)
            {
                if (!state.Tasks.Task(id)!.IsFinished)
                {
                    Assert.That(now.Tasks, Does.Contain(id), $"{step}: task {id} left the prefix unfinished");
                }
            }

            Assert.That(world.Budget.KitHolds(buffer.Id, now), Is.True, $"{step}: the kit invariant broke");

            // An admitted kit's missing inputs are always bookable (spec Decision 2, rule 1).
            foreach (var need in now.NeedIn)
            {
                var shortfall = need.Quantity - world.Storage.Available(buffer.Id, need.Item)
                    - world.Storage.Aboard(buffer.Id, need.Item);
                if (shortfall > 0)
                {
                    Assert.That(world.Budget.Bookable(buffer.Id, need.Item, now), Is.GreaterThanOrEqualTo(shortfall),
                        $"{step}: {need.Item}'s missing kit is not bookable");
                }
            }
        }

        StillAdmitted("the fixture");

        // The pressing starts: its metals are withdrawn and its Components are pending.
        Assert.That(world.Budget.RunFits(buffer, press, admitted), Is.True, "fixture: the engine would start it");
        world.Storage.Withdraw(buffer.Id, DefaultVessel.BasicMetals, 80_000);
        factory.Current = press.Id;
        press.RunActive = true;
        press.State = TaskState.Running;
        StillAdmitted("the pressing started");

        // It completes: the Components land, the task finishes, and the factory is idle.
        world.Storage.Deposit(buffer.Id, DefaultVessel.Component, 16_000);
        press.RunActive = false;
        press.CompletedRuns = 1;
        press.State = TaskState.Complete;
        factory.Current = null;
        factory.Queue.Remove(press.Id);
        StillAdmitted("the pressing completed");

        // A switch-over toward the finishing ends: the factory is set up for bulkheads.
        factory.Configured = AssembleBulkheads;
        StillAdmitted("the factory switched to bulkheads");

        finish.Held = true;
        StillAdmitted("the finishing was held");
        finish.Held = false;
        StillAdmitted("the finishing was released");

        // A cancel cuts the forming back to the work it started, nothing, and it finishes.
        form.Replace(new TaskScript(Array.Empty<Condition>(), new Produce(FormBlanks, 0)));
        form.State = TaskState.Complete;
        factory.Queue.Remove(form.Id);
        StillAdmitted("the forming was cancelled");

        Assert.That(world.Budget.Admit(buffer.Id).Tasks, Is.EqualTo(new[] { finish.Id }));
    }

    [Test]
    public void AShare_IsNeverBelowAKit()
    {
        // On a prefix Admit derives the floors fit, so the proportion alone is at least the kit.
        var world = PairQueued();
        var admitted = world.Budget.Admit(Buffer);
        foreach (var input in admitted.NeedIn)
        {
            Assert.That(world.Budget.ShareVolume(Buffer, input.Item, admitted),
                Is.GreaterThanOrEqualTo(input.Quantity * Unit), $"{input.Item}'s share");
        }

        // An admission held for a tick can go stale, and one whose kits no longer fit the room
        // would split it below them: 500 units after a 500-unit output floor, split 1 : 9, would
        // give A 50 against a kit of 100. The share never refuses a kit, so it is the kit.
        var kit = new KitFloor(null, new[] { new ItemAmount(A, 100), new ItemAmount(B, 900) }, new[] { new ItemAmount(Q, 500) });
        var stale = new Admission(admitted.Tasks, new[] { kit }, kit.NeedIn, kit.NeedOut);
        Assert.That(world.Budget.ShareVolume(Buffer, A, stale), Is.EqualTo(100 * Unit));
        Assert.That(world.Budget.ShareVolume(Buffer, B, stale), Is.EqualTo(900 * Unit));
    }

    [Test]
    public void ASingleInputBuffer_HasNoShare()
    {
        // Two schematics taking one input between them have no partner to starve.
        var world = Collaborators.Over(Vessel()
            .Producer(Maker, FacilityType.Factory, null, storage: Buffer)
            .Task(MakeX, 1, Maker)
            .Task(MoreX, 1, Maker));
        var admitted = world.Budget.Admit(Buffer);

        Assert.That(world.Budget.ShareVolume(Buffer, A, admitted), Is.Null);
        Assert.That(world.Budget.Bookable(Buffer, A, admitted), Is.EqualTo(1_000 - 10 - 10),
            "A books everything above the two output floors, X's and Y's");

        var pair = PairQueued();
        Assert.That(pair.Budget.ShareVolume(Buffer, U, pair.Budget.Admit(Buffer)), Is.Null, "an item no admitted task takes has none either");
        Assert.That(pair.Budget.ShareVolume(Buffer, A, Admission.None), Is.Null, "nor does a buffer with nothing admitted");
    }

    [Test]
    public void FactoryAlphasHeadShares_SplitTheMetalsAndHardenedBlanks_AndNotTheComponentsItPresses()
    {
        // All three stages queued by hand: one owner, the head. Its floors take 156 permille (metals
        // 32, the forming's 800 kg, Hardened Blanks 32, Components 20 as both the bulkheads' kit and
        // the pressing's output, Plate Blanks 32, Bulkheads 40). Components are made here, so only the
        // metals and the Hardened Blanks, which arrive by line, are split: the room every other term
        // leaves, 1,000 − 156 + their own 64 = 908 permille, in proportion 32 : 32.
        var engine = Shipped.Engine();
        QueueByHand(engine, FormBlanks);
        QueueByHand(engine, DefaultVessel.PressComponents);
        QueueByHand(engine, AssembleBulkheads);
        var world = Collaborators.Over(Shipped.Catalog, engine.State);
        var buffer = DefaultVessel.FactoryABuffer;
        var admitted = world.Budget.Admit(buffer);
        Assert.That(admitted.Tasks, Has.Count.EqualTo(3), "fixture: all three admitted");

        Assert.That(world.Budget.ShareVolume(buffer, DefaultVessel.BasicMetals, admitted) / 1_000_000, Is.EqualTo(454));
        Assert.That(world.Budget.ShareVolume(buffer, HardenedBlank, admitted) / 1_000_000, Is.EqualTo(454));
        Assert.That(world.Budget.ShareVolume(buffer, DefaultVessel.Component, admitted), Is.Null);
    }

    [Test]
    public void RunFits_HoldsTheKitFloor()
    {
        // A 200 → X 10 with its kit exactly in, ten X from an earlier run still in the buffer, and
        // stranded U filling the rest to the edge. The run's metal is inside its kit, so withdrawing
        // it frees nothing the floor was not already holding, and its output would stand above X's
        // floor: it waits for the earlier X to leave. The physical check, which counts the
        // withdrawal as free room, would start it.
        var world = Collaborators.Over(Vessel()
            .Producer(Maker, FacilityType.Factory, MakeX, storage: Buffer)
            .Task(MakeX, 1, Maker));
        world.Storage.Deposit(Buffer, A, 200);
        world.Storage.Deposit(Buffer, X, 10);
        world.Storage.Deposit(Buffer, U, 790);
        var buffer = world.State.Vessel.Storages.Single(s => s.Id == Buffer);
        var task = world.State.Tasks.Task(Queue(world, Maker)[0])!;
        var admitted = world.Budget.Admit(Buffer);
        Assert.That(admitted.Admits(task.Id), Is.True, "fixture: admitted at the edge");

        world.Storage.Withdraw(Buffer, A, 200);
        var physically = world.Storage.Fits(Buffer, new[] { new ItemAmount(X, 10) });
        world.Storage.Deposit(Buffer, A, 200);
        Assert.That(physically, Is.True, "fixture: it would fit physically");
        Assert.That(world.Budget.RunFits(buffer, task, admitted), Is.False);
    }

    [Test]
    public void RunFits_IsTrue_ForAFedAdmittedRun_WhoseOutputItemIsNotAlreadyInTheBuffer()
    {
        // The same buffer at the admission edge with no X in it: the output lands inside its own
        // floor, the sum does not move, and the run needs no reserve but that floor.
        var world = Collaborators.Over(Vessel()
            .Producer(Maker, FacilityType.Factory, MakeX, storage: Buffer)
            .Task(MakeX, 1, Maker));
        world.Storage.Deposit(Buffer, A, 200);
        world.Storage.Deposit(Buffer, U, 790);
        var buffer = world.State.Vessel.Storages.Single(s => s.Id == Buffer);
        var task = world.State.Tasks.Task(Queue(world, Maker)[0])!;
        var admitted = world.Budget.Admit(Buffer);
        Assert.That(world.Budget.KitHolds(Buffer, admitted), Is.True);

        Assert.That(world.Budget.RunFits(buffer, task, admitted), Is.True);
    }

    [Test]
    public void RunFits_IsFalse_ForAnUnadmittedTask()
    {
        // The third task's kit does not fit; even fed, it may not start a run or be a switch-over's target.
        var world = FourQueued();
        var third = world.State.Tasks.Task(Queue(world, Maker)[2])!;
        world.Storage.Deposit(Buffer, C, 700);
        var buffer = world.State.Vessel.Storages.Single(s => s.Id == Buffer);

        Assert.That(world.Budget.RunFits(buffer, third, world.Budget.Admit(Buffer)), Is.False);
    }

    [Test]
    public void FitsBesideReservations_IsTheKitInvariant_WithTheAmountsAdded()
    {
        // A pad's hold has no floors, so it is the room an expedition away holds back and nothing
        // else, as a launch has always asked: 300 slag in, 500 rock coming home, room for 200 more.
        var rock = new ItemId("rock");
        var slag = new ItemId("slag");
        var bot = new ItemId("bot");
        var padHold = new StorageId("pad_hold");
        var hangar = new StorageId("hangar");
        var pad = new ExecutorId("pad");
        var belt = new StratumId("belt");
        var engine = new WorldBuilder()
            .Item(bot, holdCapacity: 1_000_000, bot: true)
            .Item(rock, holdCapacity: 1_000)
            .Item(slag, holdCapacity: 1_000)
            .Storage(Hold)
            .Storage(padHold, StorageArchetype.FullHold, new ItemAmount(slag, 300))
            .Storage(hangar, StorageArchetype.FullHold, new ItemAmount(bot, 1_000))
            .Transport(new ExecutorId("pad_supply"), Hold, padHold, 100, lengthTicks: 2)
            .Producer(pad, FacilityType.MissionDock, null, storage: padHold, craftHold: 1_000, hangar: hangar)
            .Stratum(belt, MissionKind.Mining, new[] { new ItemAmount(bot, 1_000) },
                new ItemAmount(rock, 500), transitTicks: 10, new SortiePlan(Load: 200, Ticks: 7))
            .Engine();
        Assert.That(engine.Execute(new LaunchExpedition(pad, belt)), Is.InstanceOf<CommandAccepted>(), "fixture: away");
        var world = Collaborators.Over(engine.Catalog, engine.State);

        Assert.That(world.Budget.Admit(padHold).NeedOut, Is.Empty, "a pad's hold keeps no floors");

        // 200 and 201 are what the launch's check beside the reservations answered before it read
        // the room budget (StorageMath.Fits, besideReservations), which this replaced.
        Assert.That(world.Budget.FitsBesideReservations(padHold, new[] { new ItemAmount(slag, 200) }, countAboard: false), Is.True);
        Assert.That(world.Budget.FitsBesideReservations(padHold, new[] { new ItemAmount(slag, 201) }, countAboard: false), Is.False);

        // Cargo aboard the supply line has booked its room: a launch counts it, and the order-time
        // question that has already counted it another way does not.
        engine.State.Vessel.Transports.Single().Belt[0] = new BeltSlot { Task = new TaskId(99), Item = slag, Quantity = 50 };
        Assert.That(world.Budget.FitsBesideReservations(padHold, new[] { new ItemAmount(slag, 150) }, countAboard: true), Is.True);
        Assert.That(world.Budget.FitsBesideReservations(padHold, new[] { new ItemAmount(slag, 151) }, countAboard: true), Is.False);
        Assert.That(world.Budget.FitsBesideReservations(padHold, new[] { new ItemAmount(slag, 200) }, countAboard: false), Is.True);

        // At a facility buffer the reserve it reads is the floors: the pair's missing kit of B is
        // room a launch-like arrival may not take.
        var factory = PairQueued();
        Assert.That(factory.Budget.FitsBesideReservations(Buffer, new[] { new ItemAmount(U, 590) }, countAboard: true), Is.True);
        Assert.That(factory.Budget.FitsBesideReservations(Buffer, new[] { new ItemAmount(U, 591) }, countAboard: true), Is.False);
    }

    private static readonly SchematicId FormBlanks = new("form_blanks");
    private static readonly SchematicId AssembleBulkheads = new("assemble_bulkheads");
    private static readonly ItemId HardenedBlank = new("hardened_blank");

    /// <summary>The task ids queued on a facility, in queue order.</summary>
    private static IReadOnlyList<TaskId> Queue(Collaborators world, ExecutorId facility) =>
        world.State.Vessel.Facilities.Single(f => f.Id == facility).Queue.ToList();

    /// <summary>Cargo written onto the feed's first empty slot, as a load would leave it.</summary>
    private static void Aboard(Collaborators world, ItemId item, long quantity)
    {
        var belt = world.State.Vessel.Transports.Single(t => t.Id == Feed).Belt;
        belt[belt.IndexOf(null)] = new BeltSlot { Task = new TaskId(999), Item = item, Quantity = quantity };
    }

    /// <summary>One run of a schematic queued on Factory Alpha by hand, as the player's QUEUE does.</summary>
    private static TaskInstance QueueByHand(SimulationEngine engine, SchematicId schematic)
    {
        var accepted = (CommandAccepted)engine.Execute(new QueueTask(
            new TaskScript(Array.Empty<Condition>(), new Produce(schematic, 1)), DefaultVessel.FactoryA));
        return engine.State.Tasks.Task(accepted.Tasks.Single())!;
    }
}
