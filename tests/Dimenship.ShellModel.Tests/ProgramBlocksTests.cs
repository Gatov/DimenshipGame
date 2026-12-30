using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Programs;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The blocks a program is built from and the controls each carries (facility programs spec, Decisions 6 and 9):
/// everything offered can run, and every control changes the text, since a control that changed nothing the
/// player reads would be one the vessel ignores.
/// </summary>
public class ProgramBlocksTests
{
    private static readonly ProgramFor[] Types =
        { FacilityType.Factory, FacilityType.MatterReactor, FacilityType.MissionDock, ProgramFor.OfPurpose(Runs.Mining) };

    private static RuleStep Action(IReadOnlyList<ProgramBlock> blocks) => blocks.First(b => b.Step is not (Branch or TargetStage)).Step;

    /// <summary>One control changed, on a factory's block unless a test says whose.</summary>
    private static RuleStep With(RuleStep step, int slot, string? value, long number, ProgramFor? type = null, TargetKind? within = null) =>
        ProgramBlocks.With(step, slot, value, number, type ?? FacilityType.Factory, new Vessel().Engine.Snapshot, Vessel.Catalog, within);

    private static IEnumerable<(ProgramFor Type, ProgramBlock Block)> Offered(WorldSnapshot snapshot) =>
        Types.SelectMany(t => ProgramBlocks.For(t, snapshot, Vessel.Catalog).Select(b => (t, b)));

    [Test]
    public void EveryBlockOffered_CanRun_WhereItFits()
    {
        var snapshot = new Vessel().Engine.Snapshot;
        foreach (var (type, block) in Offered(snapshot))
        {
            var blocks = ProgramBlocks.For(type, snapshot, Vessel.Catalog);
            var step = block.Step switch
            {
                Branch asks => asks with { Then = new[] { Action(blocks) } },
                TargetStage stage => new SetTarget(new TargetKindId("rock"), new[] { stage }),
                _ => block.Step,
            };
            var rules = new[] { new ProgramRule("Any rule", new[] { step }) };
            Assert.That(ProgramCheck.Faults(type, rules, Vessel.Catalog), Is.Empty, $"{type}: {block.Keyword} {block.Words}");
        }

        Assert.That(Types.Select(t => ProgramBlocks.For(t, snapshot, Vessel.Catalog).Count), Is.EqualTo(new[] { 14, 14, 5, 9 }));
    }

    [Test]
    public void EveryControl_ChangesWhatThePlayerReads()
    {
        var snapshot = new Vessel().Engine.Snapshot;
        foreach (var (type, block) in Offered(snapshot))
        {
            var step = block.Step;
            var slots = ProgramBlocks.Slots(step, type, snapshot, Vessel.Catalog);
            for (var i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                if (slot.Options.Count == 1)
                {
                    // A list of one has nothing else to pick: mining, as shipped, targets rock alone.
                    continue;
                }

                var changed = slot.Options.Count > 0
                    ? With(step, i, slot.Options.First(o => o.Id != slot.Value).Id, 0, type)
                    : With(step, i, null, slot.Number == slot.Max ? slot.Min : slot.Number + 1, type);
                Assert.That(RuleText.Words(changed, Vessel.Catalog), Is.Not.EqualTo(RuleText.Words(step, Vessel.Catalog)),
                    $"{type}: {block.Keyword} {block.Words}, {slot.Use}");
            }
        }
    }

    [Test]
    public void AnAmount_IsInWholeUnits_AndANumber_StaysInItsRange()
    {
        var snapshot = new Vessel().Engine.Snapshot;
        RuleStep step = new Branch(new StockIs(new("basic_metals"), Comparison.LessThan, 500_000), Array.Empty<RuleStep>(), null);
        var amount = ProgramBlocks.Slots(step, FacilityType.Factory, snapshot, Vessel.Catalog).Single(s => s.Use == SlotUse.Amount);
        Assert.That((amount.Number, amount.Unit, amount.Max), Is.EqualTo((500L, "kg", 1_000_000L)));
        Assert.That(RuleText.Words(With(step, 2, null, 750), Vessel.Catalog), Is.EqualTo("if storage has Basic Metals < 750 kg"));

        RuleStep job = new SetJob(new("component"), JobSize.FullRuns(5));
        Assert.That(RuleText.Words(With(job, 2, null, 5000), Vessel.Catalog), Is.EqualTo("job = Components, 99 full runs"));
        var ordered = With(new TakeOrderedWork(JobSize.All), 0, nameof(SizeKind.Exactly), 0);
        Assert.That(RuleText.Words(ordered, Vessel.Catalog), Is.EqualTo("job = next queued work, 1 full run"));
    }

    private static IReadOnlyList<BlockSlot> Slots(RuleStep step, FacilityType type) =>
        ProgramBlocks.Slots(step, type, new Vessel().Engine.Snapshot, Vessel.Catalog);

    private static RuleStep InUnit(SetJob job, SizeUnit unit, FacilityType type) => With(job, 3, unit.ToString(), 0, type);

    /// <summary>The size of a job line is a number and what it counts, and full runs say what they come to.</summary>
    [Test]
    public void AJobsSize_IsPickedInFullRuns_OrInTheProductsOwnUnit()
    {
        var parts = Slots(new SetJob(new("component"), new JobSize(SizeKind.UpToNeed, SizeUnit.FullRuns, 2)), FacilityType.Factory);
        Assert.That(parts.Select(s => s.Use), Is.EqualTo(new[] { SlotUse.Item, SlotUse.Size, SlotUse.Number, SlotUse.Unit }));
        Assert.That(parts[3].Options.Select(o => o.Label), Is.EqualTo(new[] { "full runs", "Components" }));
        Assert.That((parts[3].Trail, parts[3].Hint), Is.EqualTo((")", "2 full runs = 32")));

        var weighed = Slots(new SetJob(new("technical_materials"), new JobSize(SizeKind.Exactly, SizeUnit.Amount, 40_000)), FacilityType.MatterReactor);
        Assert.That((weighed[2].Number, weighed[2].Min, weighed[2].Max), Is.EqualTo((40L, 1L, 1_000_000L)));
        Assert.That((weighed[3].Value, weighed[3].Options[1].Label, weighed[3].Hint), Is.EqualTo((nameof(SizeUnit.Amount), "kg", "")));

        var either = Slots(new SetJob(new("basic_metals"), JobSize.FullRuns(1)), FacilityType.MatterReactor);
        Assert.That((either[3].Options[0].Label, either[3].Hint), Is.EqualTo(("full run", "")), "from Matter Mix or from Void Dust");

        var queued = Slots(new TakeOrderedWork(JobSize.FullRuns(3)), FacilityType.Factory);
        Assert.That(queued.Select(s => (s.Use, s.Trail)), Is.EqualTo(new[] { (SlotUse.Size, ""), (SlotUse.Number, "full runs") }));
    }

    [Test]
    public void ChangingTheUnit_KeepsWhatIsMeant_WhereAFullRunIsKnown()
    {
        var runs = new SetJob(new("component"), new JobSize(SizeKind.UpToNeed, SizeUnit.FullRuns, 2));
        var pieces = (SetJob)InUnit(runs, SizeUnit.Amount, FacilityType.Factory);
        Assert.That(pieces.Size, Is.EqualTo(new JobSize(SizeKind.UpToNeed, SizeUnit.Amount, 32_000)));
        Assert.That(InUnit(pieces, SizeUnit.FullRuns, FacilityType.Factory), Is.EqualTo(runs));

        var few = new SetJob(new("component"), new JobSize(SizeKind.Exactly, SizeUnit.Amount, 20_000));
        Assert.That(((SetJob)InUnit(few, SizeUnit.FullRuns, FacilityType.Factory)).Size, Is.EqualTo(JobSize.FullRuns(2)), "20 are not made in one");

        var unknown = new SetJob(new("basic_metals"), JobSize.FullRuns(5));
        Assert.That(((SetJob)InUnit(unknown, SizeUnit.Amount, FacilityType.MatterReactor)).Size,
            Is.EqualTo(new JobSize(SizeKind.Exactly, SizeUnit.Amount, 1_000)));
    }

    [Test]
    public void AnAmount_IsTypedInWholeUnits_AndNeverNone()
    {
        var job = new SetJob(new("component"), new JobSize(SizeKind.Exactly, SizeUnit.Amount, 4_000));

        Assert.That(((SetJob)With(job, 2, null, 7)).Size.Number, Is.EqualTo(7_000));
        Assert.That(((SetJob)With(job, 2, null, 0)).Size.Number, Is.EqualTo(1_000));
        Assert.That(((SetJob)With(job, 1, nameof(SizeKind.UpToNeed), 0)).Size,
            Is.EqualTo(new JobSize(SizeKind.UpToNeed, SizeUnit.Amount, 4_000)));
    }

    /// <summary>Full runs mean the same of any product, and an amount does not.</summary>
    [Test]
    public void ChangingTheProduct_KeepsFullRuns_AndDropsAnAmount()
    {
        var runs = new SetJob(new("component"), new JobSize(SizeKind.UpToNeed, SizeUnit.FullRuns, 3));
        var pieces = new SetJob(new("component"), new JobSize(SizeKind.UpToNeed, SizeUnit.Amount, 48_000));

        Assert.That(((SetJob)With(runs, 0, "bulkhead", 0)).Size, Is.EqualTo(runs.Size));
        Assert.That(((SetJob)With(pieces, 0, "bulkhead", 0)).Size, Is.EqualTo(new JobSize(SizeKind.UpToNeed, SizeUnit.FullRuns, 1)));
    }

    [Test]
    public void NoBotAndNoLockedProduct_IsOffered_AndAReactorIsOfferedScrap()
    {
        var vessel = new Vessel();
        IEnumerable<string> Products() => ProgramBlocks
            .Slots(new SetJob(new("bulkhead"), JobSize.FullRuns(1)), FacilityType.Factory, vessel.Engine.Snapshot, Vessel.Catalog)[0]
            .Options.Select(o => o.Id);

        Assert.That(Products(), Does.Contain("component").And.Not.Contain("hauler"));

        var recipe = Vessel.Catalog.Schematics.All.Single(s => s.Output.Item.Value == "component").Id;
        vessel.Engine.State.Progress.UnlockedSchematics.Remove(recipe);
        vessel.Tick();
        Assert.That(Products(), Does.Not.Contain("component").And.Contain("bulkhead"));

        var load = ProgramBlocks.Slots(new LoadJob(new("matter_mix")), FacilityType.MatterReactor, vessel.Engine.Snapshot, Vessel.Catalog);
        Assert.That(load[0].Options.Select(o => o.Id), Does.Contain("scrap"));
    }

    [Test]
    public void AProductNoLongerOffered_IsStillShown_WhereAProgramNamesIt()
    {
        var vessel = new Vessel();
        vessel.Engine.State.Progress.UnlockedSchematics.Clear();
        vessel.Tick();
        var slot = ProgramBlocks.Slots(
            new SetJob(new("component"), JobSize.FullRuns(1)), FacilityType.Factory, vessel.Engine.Snapshot, Vessel.Catalog)[0];
        Assert.That(slot.Options.Select(o => (o.Id, o.Label)), Is.EqualTo(new[] { ("component", "Components") }));
    }

    [Test]
    public void EveryQuestionOffered_CanBeTrue()
    {
        foreach (var type in new[] { FacilityType.Factory, FacilityType.MatterReactor, FacilityType.MissionDock })
        {
            var never = ProgramBlocks.For(type, new Vessel().Engine.Snapshot, Vessel.Catalog)
                .Where(b => (b.Step as Branch)?.If is NeedIs { Compare: Comparison.LessThan, Amount: 0 } or StockIs { Compare: Comparison.LessThan, Amount: 0 })
                .Select(b => b.Words);
            Assert.That(never, Is.Empty, $"{type}: less than nothing is never true, and a rule dropped as offered would never run");
        }
    }

    [Test]
    public void APadsProgram_IsOfferedItsOwnCargoFirst()
    {
        var blocks = ProgramBlocks.For(FacilityType.MissionDock, new Vessel().Engine.Snapshot, Vessel.Catalog);

        Assert.That(blocks.Select(b => $"{b.Keyword} {b.Words}"), Is.EqualTo(new[]
        {
            "IF this carries cargo", "IF storage has [item]", "IF storage is [n] % full", "UNLOAD this", "EXIT ",
        }));
    }

    [Test]
    public void ABotProgram_IsOfferedOnlyBotBlocks()
    {
        var blocks = ProgramBlocks.For(ProgramFor.OfPurpose(Runs.Mining), new Vessel().Engine.Snapshot, Vessel.Catalog);

        Assert.That(blocks.Select(b => $"{b.Keyword} {b.Words}"), Is.EqualTo(new[]
        {
            "IF this has no target", "IF this carries cargo", "IF this is at the craft", "IF cargo is [n] % full",
            "TARGET = [kind]", "WHERE [property] [cmp] [n]", "SORT BY [property] [low|high] first", "RETURN to craft", "EXIT ",
        }));
    }

    [Test]
    public void AFightersProgram_IsOfferedAFightsQuestions_AndItsOwnTwoKinds()
    {
        var snapshot = new Vessel().Engine.Snapshot;
        var fighters = ProgramFor.OfPurpose(new PurposeId("combat"));
        var blocks = ProgramBlocks.For(fighters, snapshot, Vessel.Catalog);

        Assert.That(blocks.Select(b => $"{b.Keyword} {b.Words}"), Is.EqualTo(new[]
        {
            "IF this has no target", "IF this carries cargo", "IF this is at the craft", "IF cargo is [n] % full", "IF armour is [n] %", "IF this cannot fire",
            "IF any [kind]", "IF target distance is [n] m",
            "TARGET = [kind]", "WHERE [property] [cmp] [n]", "SORT BY [property] [low|high] first", "DROP target", "TACTICS = [tactic]", "RETURN to craft", "EXIT ",
        }));
        var target = ProgramBlocks.Slots(blocks.Single(b => b.Step is SetTarget).Step, fighters, snapshot, Vessel.Catalog).Single();
        Assert.That(target.Options.Select(o => o.Label), Is.EqualTo(new[] { "enemy", "scrap" }));
    }

    /// <summary>Every tactic the list offers is one the vessel takes, in the content's order, and a pick changes the step.</summary>
    [Test]
    public void AFightersTactic_IsPickedFromItsPurposes_AndEachPassesTheCheck()
    {
        var snapshot = new Vessel().Engine.Snapshot;
        var fighters = ProgramFor.OfPurpose(new PurposeId("combat"));
        var step = ProgramBlocks.For(fighters, snapshot, Vessel.Catalog).Single(b => b.Step is SetTactics).Step;

        var slot = ProgramBlocks.Slots(step, fighters, snapshot, Vessel.Catalog)[0];
        Assert.That((slot.Use, slot.Lead, slot.Value), Is.EqualTo((SlotUse.Tactic, "=", "head_on")));
        Assert.That(slot.Options.Select(o => o.Label), Is.EqualTo(new[] { "head on", "circle", "break distance", "retreat" }));
        foreach (var option in slot.Options)
        {
            var picked = With(step, 0, option.Id, 0, fighters);
            Assert.That(picked, Is.EqualTo(new SetTactics(new TacticId(option.Id))));
            Assert.That(ProgramCheck.Faults(fighters, new[] { new ProgramRule("Fly", new[] { picked }) }, Vessel.Catalog), Is.Empty);
        }
    }

    /// <summary>
    /// How far off it is flown (fighter programs spec, Decision 11): a list that says none or one, and then the number, held to what the tactic allows. It comes at
    /// the most there is, since 100 % would change nothing and read as broken.
    /// </summary>
    [Test]
    public void ATacticThatHoldsARange_TakesANumber_WithinItsLimits()
    {
        var plain = new SetTactics(new TacticId("circle"));

        var slots = TacticSlots(plain);
        Assert.That(slots.Select(s => s.Use), Is.EqualTo(new[] { SlotUse.Tactic, SlotUse.Range }));
        Assert.That(slots[1].Options.Single(o => o.Id == slots[1].Value).Label, Is.EqualTo("at best range"));

        var said = (SetTactics)With(plain, 1, slots[1].Options.Single(o => o.Label == "at").Id, 0, Combat);
        Assert.That(said, Is.EqualTo(plain with { RangePercent = 120 }));
        slots = TacticSlots(said);
        Assert.That(slots.Select(s => s.Use), Is.EqualTo(new[] { SlotUse.Tactic, SlotUse.Range, SlotUse.Percent }));
        Assert.That(slots[1].Options.Single(o => o.Id == slots[1].Value).Label, Is.EqualTo("at"));
        Assert.That((slots[2].Number, slots[2].Min, slots[2].Max, slots[2].Trail), Is.EqualTo((120L, 50L, 120L, "% of best range")));

        Assert.That(With(said, 2, null, 70, Combat), Is.EqualTo(plain with { RangePercent = 70 }));
        Assert.That(With(said, 2, null, 900, Combat), Is.EqualTo(plain with { RangePercent = 120 }));
        Assert.That(With(said, 2, null, 0, Combat), Is.EqualTo(plain with { RangePercent = 50 }));
        Assert.That(With(said, 1, slots[1].Value, 0, Combat), Is.EqualTo(said), "the same picked again");
        Assert.That(With(said, 1, slots[1].Options.Single(o => o.Label == "at best range").Id, 0, Combat), Is.EqualTo(plain));
    }

    /// <summary>Left on a tactic that holds no range, it would be refused at APPLY for a word no control shows.</summary>
    [Test]
    public void TheNumber_StaysBetweenTacticsThatHoldARange_AndGoesWithTheRest()
    {
        var said = new SetTactics(new TacticId("circle"), 70);

        Assert.That(With(said, 0, "head_on", 0, Combat), Is.EqualTo(new SetTactics(new TacticId("head_on"), 70)));
        foreach (var other in new[] { "break_distance", "retreat" })
        {
            var picked = (SetTactics)With(said, 0, other, 0, Combat);
            Assert.That(picked, Is.EqualTo(new SetTactics(new TacticId(other))));
            Assert.That(TacticSlots(picked).Select(s => s.Use), Is.EqualTo(new[] { SlotUse.Tactic }));
            Assert.That(ProgramCheck.Faults(Combat, new[] { new ProgramRule("Fly", new RuleStep[] { picked }) }, Vessel.Catalog), Is.Empty);
        }
    }

    private static readonly ProgramFor Combat = ProgramFor.OfPurpose(new PurposeId("combat"));

    private static IReadOnlyList<BlockSlot> TacticSlots(SetTactics step) => ProgramBlocks.Slots(step, Combat, new Vessel().Engine.Snapshot, Vessel.Catalog);

    /// <summary>Only a fight is flown by one, so nobody else is offered the block, and a program of theirs that has it is refused.</summary>
    [Test]
    public void NobodyButAFighter_IsOfferedATactic()
    {
        var snapshot = new Vessel().Engine.Snapshot;
        var others = Vessel.Catalog.Programs.Select(p => p.For).Distinct().Where(f => f != ProgramFor.OfPurpose(new PurposeId("combat"))).ToList();

        Assert.That(others, Has.Count.GreaterThan(3), "fixture");
        foreach (var other in others)
        {
            Assert.That(ProgramBlocks.For(other, snapshot, Vessel.Catalog).Select(b => b.Step), Has.None.InstanceOf<SetTactics>());
            Assert.That(ProgramCheck.Faults(other, new[] { new ProgramRule("Fly", new RuleStep[] { new SetTactics(new TacticId("circle")) }) }, Vessel.Catalog), Is.Not.Empty);
        }
    }

    /// <summary>The program a player clones first: every line of it has its block, its controls and no fault.</summary>
    [TestCase("basic_fighter")]
    [TestCase("take_turns")]
    [TestCase("focus_fire")]
    [TestCase("stand_off")]
    public void AShippedFighter_CanBeReadAndEditedWhole(string id)
    {
        var snapshot = new Vessel().Engine.Snapshot;
        var program = Vessel.Catalog.Program(new ProgramId(id))!;
        var editor = ProgramEditor.For(program);

        Assert.That(editor.Faults(Vessel.Catalog), Is.Empty);
        ProgramPath.Any(program.Rules, step =>
        {
            Assert.That(ProgramBlocks.Keyword(step), Is.Not.Empty);
            Assert.DoesNotThrow(() => ProgramBlocks.Slots(step, program.For, snapshot, Vessel.Catalog, Vessel.Catalog.TargetKind(new TargetKindId("enemy"))));
            return false;
        });
    }

    /// <summary>A miner has no armour to ask about, though the kernel would take the question; one handed such a program can still read it.</summary>
    [Test]
    public void AFightsQuestions_AreNotOfferedToAMiner_AndCanBeEditedWhereTheyStand()
    {
        var snapshot = new Vessel().Engine.Snapshot;
        var bot = ProgramFor.OfPurpose(Runs.Mining);
        var armour = new Branch(new ArmourIs(Comparison.LessThan, 30), Array.Empty<RuleStep>(), null);

        var asked = ProgramBlocks.For(bot, snapshot, Vessel.Catalog).Select(b => (b.Step as Branch)?.If).ToList();
        Assert.That(asked, Has.None.InstanceOf<ArmourIs>().And.None.EqualTo(new FactHolds(Fact.CannotFire)));

        var slots = ProgramBlocks.Slots(armour, bot, snapshot, Vessel.Catalog);
        Assert.That((slots[0].Lead, slots[1].Trail, slots[1].Number), Is.EqualTo(("armour is", "%", 30L)));
        Assert.That(((Branch)With(armour, 1, null, 50, bot)).If, Is.EqualTo(new ArmourIs(Comparison.LessThan, 50)));
        Assert.That(((Branch)With(armour, 0, nameof(Comparison.Equal), 0, bot)).If, Is.EqualTo(new ArmourIs(Comparison.Equal, 30)));
        Assert.That(ProgramBlocks.Slots(new Branch(new FactHolds(Fact.CannotFire), Array.Empty<RuleStep>(), null), bot, snapshot, Vessel.Catalog), Is.Empty);
    }

    /// <summary>
    /// The question a player turns Nearest Rock into Fill with (seeded rock field spec, Decision 7): a bot's alone, asking
    /// for a full bot as it comes, and edited by a comparison and a percent as the pad's <c>storage is … % full</c> is.
    /// </summary>
    [Test]
    public void TheBlockForAFullBot()
    {
        var snapshot = new Vessel().Engine.Snapshot;
        var bot = ProgramFor.OfPurpose(Runs.Mining);
        var block = ProgramBlocks.For(bot, snapshot, Vessel.Catalog).Single(b => b.Step is Branch { If: CargoFillIs });

        Assert.That(RuleText.Words(block.Step, Vessel.Catalog), Is.EqualTo("if cargo is >= 100 % full"));
        foreach (var type in new[] { FacilityType.Factory, FacilityType.MatterReactor, FacilityType.MissionDock })
            Assert.That(ProgramBlocks.For(type, snapshot, Vessel.Catalog).Select(b => (b.Step as Branch)?.If), Has.None.InstanceOf<CargoFillIs>(), type.ToString());

        var slots = ProgramBlocks.Slots(block.Step, bot, snapshot, Vessel.Catalog);
        Assert.That(slots.Select(s => s.Use), Is.EqualTo(new[] { SlotUse.Comparison, SlotUse.Percent }));
        Assert.That((slots[0].Lead, slots[1].Trail), Is.EqualTo(("cargo is", "% full")));
        Assert.That((slots[1].Number, slots[1].Min, slots[1].Max), Is.EqualTo((100L, 0L, 100L)));

        Assert.That(Asked(With(block.Step, 0, nameof(Comparison.LessThan), 0, bot)), Is.EqualTo(new CargoFillIs(Comparison.LessThan, 100)));
        Assert.That(Asked(With(block.Step, 1, null, 50, bot)), Is.EqualTo(new CargoFillIs(Comparison.GreaterOrEqual, 50)));
        Assert.That(Asked(With(block.Step, 1, null, 900, bot)), Is.EqualTo(new CargoFillIs(Comparison.GreaterOrEqual, 100)));

        var editor = ProgramEditor.For(Runs.NearestRock);
        Assert.That(editor.CanInsert("rules[0].body", 0, block.Step), Is.True);
        editor.SetCondition("rules[0].body[0]", Asked(block.Step));
        Assert.That(editor.Faults(Vessel.Catalog), Is.Empty, "put for \"this carries cargo\", it is Fill");

        static RuleCondition Asked(RuleStep step) => ((Branch)step).If;
    }

    [Test]
    public void ABotIsOffered_Where_AndSortBy()
    {
        var blocks = ProgramBlocks.For(ProgramFor.OfPurpose(Runs.Mining), new Vessel().Engine.Snapshot, Vessel.Catalog);

        var where = blocks.Single(b => b.Keyword == "WHERE");
        var sort = blocks.Single(b => b.Keyword == "SORT BY");
        Assert.That(where.Step, Is.EqualTo(new WhereNumber("locks", Comparison.LessThan, 1)));
        Assert.That(sort.Step, Is.EqualTo(new SortBy("locks", SortOrder.Low)));
    }

    [Test]
    public void AStagesControls_ReadAsItsLine_InThePropertysUnit()
    {
        var snapshot = new Vessel().Engine.Snapshot;
        var bot = ProgramFor.OfPurpose(Runs.Mining);
        var rock = Vessel.Catalog.TargetKind(new TargetKindId("rock"));

        var where = ProgramBlocks.Slots(new WhereNumber("load", Comparison.GreaterThan, 1_000_000), bot, snapshot, Vessel.Catalog, rock);
        Assert.That(where.Select(s => s.Use), Is.EqualTo(new[] { SlotUse.Property, SlotUse.Comparison, SlotUse.Amount }));
        Assert.That(where[0].Options.Select(o => o.Id), Is.EqualTo(new[] { "distance", "locks", "load" }));
        Assert.That((where[2].Number, where[2].Unit, where[2].Max), Is.EqualTo((1000L, "kg", 1_000_000L)));

        var locks = ProgramBlocks.Slots(new WhereNumber("locks", Comparison.LessThan, 1), bot, snapshot, Vessel.Catalog, rock);
        Assert.That((locks[2].Number, locks[2].Unit, locks[2].Min, locks[2].Max), Is.EqualTo((1L, (string?)null, 0L, 8L)));
        Assert.That(With(new WhereNumber("locks", Comparison.LessThan, 1), 2, null, 50, bot, rock),
            Is.EqualTo(new WhereNumber("locks", Comparison.LessThan, 8)));
        Assert.That(With(new WhereNumber("load", Comparison.LessThan, 0), 2, null, 750, bot, rock),
            Is.EqualTo(new WhereNumber("load", Comparison.LessThan, 750_000)));

        var sort = ProgramBlocks.Slots(new SortBy("distance", SortOrder.Low), bot, snapshot, Vessel.Catalog, rock);
        Assert.That(sort.Select(s => s.Use), Is.EqualTo(new[] { SlotUse.Property, SlotUse.Order }));
        Assert.That(sort[1].Options.Select(o => o.Label), Is.EqualTo(new[] { "low first", "high first" }));
        Assert.That(With(new SortBy("distance", SortOrder.Low), 1, nameof(SortOrder.High), 0, bot, rock),
            Is.EqualTo(new SortBy("distance", SortOrder.High)));
    }

    [Test]
    public void DistanceAndLocks_AreOfferedForEveryKind()
    {
        var snapshot = new Vessel().Engine.Snapshot;
        var bot = ProgramFor.OfPurpose(Runs.Mining);
        foreach (var kind in Vessel.Catalog.TargetKinds.Append(StagesCatalog.ScrapPile).Append(null))
        {
            var where = ProgramBlocks.Slots(new WhereNumber("locks", Comparison.LessThan, 1), bot, snapshot, Vessel.Catalog, kind);
            Assert.That(where[0].Options.Select(o => o.Id).Take(2), Is.EqualTo(new[] { "distance", "locks" }), kind?.Id.Value ?? "no kind");
        }
    }

    [Test]
    public void ATarget_PicksAKindTheBotLists_AndComesSortedByDistance()
    {
        var snapshot = new Vessel().Engine.Snapshot;
        var bot = ProgramFor.OfPurpose(Runs.Mining);
        var block = ProgramBlocks.For(bot, snapshot, Vessel.Catalog).Single(b => b.Step is SetTarget);

        Assert.That(block.Step, Is.EqualTo(new SetTarget(new TargetKindId("rock"), new TargetStage[] { new SortBy("distance", SortOrder.Low) })));
        var slots = ProgramBlocks.Slots(block.Step, bot, snapshot, Vessel.Catalog);
        Assert.That(slots.Select(s => s.Use), Is.EqualTo(new[] { SlotUse.Kind }));
        Assert.That(slots[0].Options.Select(o => (o.Id, o.Label)), Is.EqualTo(new[] { ("rock", "rock") }));
        Assert.That(RuleText.Words(block.Step, Vessel.Catalog), Is.EqualTo("target = rock"));
    }

    [Test]
    public void ExitIsOffered_ToEveryType()
    {
        var snapshot = new Vessel().Engine.Snapshot;
        foreach (var type in Types)
        {
            Assert.That(ProgramBlocks.For(type, snapshot, Vessel.Catalog).Count(b => b.Step is ExitProgram), Is.EqualTo(1), type.ToString());
        }
    }
}
