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
        { FacilityType.Factory, FacilityType.MatterReactor, FacilityType.MissionDock, ProgramFor.OfBot(new ItemId("extraction_bot")) };

    private static RuleStep Action(IReadOnlyList<ProgramBlock> blocks) => blocks.First(b => b.Step is not (Branch or TargetStage)).Step;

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
            Assert.That(ProgramCheck.Faults(type, rules, Vessel.Catalog.Items, Vessel.Catalog.Schematics.All, Vessel.Catalog.TargetKinds), Is.Empty, $"{type}: {block.Keyword} {block.Words}");
        }

        Assert.That(Types.Select(t => ProgramBlocks.For(t, snapshot, Vessel.Catalog).Count), Is.EqualTo(new[] { 13, 13, 5, 9 }));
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
                    // A list of one has nothing else to pick: the shipped Extraction Bot targets rock alone.
                    continue;
                }

                var changed = slot.Options.Count > 0
                    ? ProgramBlocks.With(step, i, slot.Options.First(o => o.Id != slot.Value).Id, 0)
                    : ProgramBlocks.With(step, i, null, slot.Number == slot.Max ? slot.Min : slot.Number + 1);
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
        Assert.That(RuleText.Words(ProgramBlocks.With(step, 2, null, 750), Vessel.Catalog), Is.EqualTo("if storage has Basic Metals < 750 kg"));

        RuleStep job = new SetJob(new("component"), new JobSize(SizeKind.Batches, 5));
        Assert.That(RuleText.Words(ProgramBlocks.With(job, 2, null, 5000), Vessel.Catalog), Is.EqualTo("job = Components, 99"));
        var ordered = ProgramBlocks.With(new TakeOrderedWork(new JobSize(SizeKind.All, 0)), 0, nameof(SizeKind.Batches), 0);
        Assert.That(RuleText.Words(ordered, Vessel.Catalog), Is.EqualTo("job = next ordered work, 1"));
    }

    [Test]
    public void NoBotAndNoLockedProduct_IsOffered_AndAReactorIsOfferedScrap()
    {
        var vessel = new Vessel();
        IEnumerable<string> Products() => ProgramBlocks
            .Slots(new SetJob(new("bulkhead"), new JobSize(SizeKind.Batches, 1)), FacilityType.Factory, vessel.Engine.Snapshot, Vessel.Catalog)[0]
            .Options.Select(o => o.Id);

        Assert.That(Products(), Does.Contain("component").And.Not.Contain("extraction_bot"));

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
            new SetJob(new("component"), new JobSize(SizeKind.Batches, 1)), FacilityType.Factory, vessel.Engine.Snapshot, Vessel.Catalog)[0];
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
        var blocks = ProgramBlocks.For(ProgramFor.OfBot(new ItemId("extraction_bot")), new Vessel().Engine.Snapshot, Vessel.Catalog);

        Assert.That(blocks.Select(b => $"{b.Keyword} {b.Words}"), Is.EqualTo(new[]
        {
            "IF this has no target", "IF this carries cargo", "IF this is at the craft", "IF cargo is [n] % full",
            "TARGET = [kind]", "WHERE [property] [cmp] [n]", "SORT BY [property] [low|high] first", "RETURN to craft", "EXIT ",
        }));
    }

    /// <summary>
    /// The question a player turns Nearest Rock into Fill with (seeded rock field spec, Decision 7): a bot's alone, asking
    /// for a full bot as it comes, and edited by a comparison and a percent as the pad's <c>storage is … % full</c> is.
    /// </summary>
    [Test]
    public void TheBlockForAFullBot()
    {
        var snapshot = new Vessel().Engine.Snapshot;
        var bot = ProgramFor.OfBot(new ItemId("extraction_bot"));
        var block = ProgramBlocks.For(bot, snapshot, Vessel.Catalog).Single(b => b.Step is Branch { If: CargoFillIs });

        Assert.That(RuleText.Words(block.Step, Vessel.Catalog), Is.EqualTo("if cargo is >= 100 % full"));
        foreach (var type in new[] { FacilityType.Factory, FacilityType.MatterReactor, FacilityType.MissionDock })
            Assert.That(ProgramBlocks.For(type, snapshot, Vessel.Catalog).Select(b => (b.Step as Branch)?.If), Has.None.InstanceOf<CargoFillIs>(), type.ToString());

        var slots = ProgramBlocks.Slots(block.Step, bot, snapshot, Vessel.Catalog);
        Assert.That(slots.Select(s => s.Use), Is.EqualTo(new[] { SlotUse.Comparison, SlotUse.Percent }));
        Assert.That((slots[0].Lead, slots[1].Trail), Is.EqualTo(("cargo is", "% full")));
        Assert.That((slots[1].Number, slots[1].Min, slots[1].Max), Is.EqualTo((100L, 0L, 100L)));

        Assert.That(Asked(ProgramBlocks.With(block.Step, 0, nameof(Comparison.LessThan), 0)), Is.EqualTo(new CargoFillIs(Comparison.LessThan, 100)));
        Assert.That(Asked(ProgramBlocks.With(block.Step, 1, null, 50)), Is.EqualTo(new CargoFillIs(Comparison.GreaterOrEqual, 50)));
        Assert.That(Asked(ProgramBlocks.With(block.Step, 1, null, 900)), Is.EqualTo(new CargoFillIs(Comparison.GreaterOrEqual, 100)));

        var editor = ProgramEditor.For(Runs.NearestRock);
        Assert.That(editor.CanInsert("rules[0].body", 0, block.Step), Is.True);
        editor.SetCondition("rules[0].body[0]", Asked(block.Step));
        Assert.That(editor.Faults(Vessel.Catalog), Is.Empty, "put for \"this carries cargo\", it is Fill");

        static RuleCondition Asked(RuleStep step) => ((Branch)step).If;
    }

    [Test]
    public void ABotIsOffered_Where_AndSortBy()
    {
        var blocks = ProgramBlocks.For(ProgramFor.OfBot(new ItemId("extraction_bot")), new Vessel().Engine.Snapshot, Vessel.Catalog);

        var where = blocks.Single(b => b.Keyword == "WHERE");
        var sort = blocks.Single(b => b.Keyword == "SORT BY");
        Assert.That(where.Step, Is.EqualTo(new WhereNumber("locks", Comparison.LessThan, 1)));
        Assert.That(sort.Step, Is.EqualTo(new SortBy("locks", SortOrder.Low)));
    }

    [Test]
    public void AStagesControls_ReadAsItsLine_InThePropertysUnit()
    {
        var snapshot = new Vessel().Engine.Snapshot;
        var bot = ProgramFor.OfBot(new ItemId("extraction_bot"));
        var rock = Vessel.Catalog.TargetKind(new TargetKindId("rock"));

        var where = ProgramBlocks.Slots(new WhereNumber("load", Comparison.GreaterThan, 1_000_000), bot, snapshot, Vessel.Catalog, rock);
        Assert.That(where.Select(s => s.Use), Is.EqualTo(new[] { SlotUse.Property, SlotUse.Comparison, SlotUse.Amount }));
        Assert.That(where[0].Options.Select(o => o.Id), Is.EqualTo(new[] { "distance", "locks", "load" }));
        Assert.That((where[2].Number, where[2].Unit, where[2].Max), Is.EqualTo((1000L, "kg", 1_000_000L)));

        var locks = ProgramBlocks.Slots(new WhereNumber("locks", Comparison.LessThan, 1), bot, snapshot, Vessel.Catalog, rock);
        Assert.That((locks[2].Number, locks[2].Unit, locks[2].Min, locks[2].Max), Is.EqualTo((1L, (string?)null, 0L, 8L)));
        Assert.That(ProgramBlocks.With(new WhereNumber("locks", Comparison.LessThan, 1), 2, null, 50, rock),
            Is.EqualTo(new WhereNumber("locks", Comparison.LessThan, 8)));
        Assert.That(ProgramBlocks.With(new WhereNumber("load", Comparison.LessThan, 0), 2, null, 750, rock),
            Is.EqualTo(new WhereNumber("load", Comparison.LessThan, 750_000)));

        var sort = ProgramBlocks.Slots(new SortBy("distance", SortOrder.Low), bot, snapshot, Vessel.Catalog, rock);
        Assert.That(sort.Select(s => s.Use), Is.EqualTo(new[] { SlotUse.Property, SlotUse.Order }));
        Assert.That(sort[1].Options.Select(o => o.Label), Is.EqualTo(new[] { "low first", "high first" }));
        Assert.That(ProgramBlocks.With(new SortBy("distance", SortOrder.Low), 1, nameof(SortOrder.High), 0, rock),
            Is.EqualTo(new SortBy("distance", SortOrder.High)));
    }

    [Test]
    public void DistanceAndLocks_AreOfferedForEveryKind()
    {
        var snapshot = new Vessel().Engine.Snapshot;
        var bot = ProgramFor.OfBot(new ItemId("extraction_bot"));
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
        var bot = ProgramFor.OfBot(new ItemId("extraction_bot"));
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
