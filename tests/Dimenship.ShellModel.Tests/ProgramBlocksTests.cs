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

    private static RuleStep Action(RuleKind kind, IReadOnlyList<ProgramBlock> blocks) => blocks.First(b => b.Kind == kind && b.Step is not Branch).Step;

    private static IEnumerable<(ProgramFor Type, ProgramBlock Block)> Offered(WorldSnapshot snapshot) =>
        Types.SelectMany(t => ProgramBlocks.For(t, snapshot, Vessel.Catalog).Select(b => (t, b)));

    [Test]
    public void EveryBlockOffered_CanRun_WhereItFits()
    {
        var snapshot = new Vessel().Engine.Snapshot;
        foreach (var (type, block) in Offered(snapshot))
        {
            var blocks = ProgramBlocks.For(type, snapshot, Vessel.Catalog);
            foreach (var kind in block.Kind is { } only ? new[] { only } : ProgramCheck.Rules(type))
            {
                var step = block.Step is Branch asks ? asks with { Then = new[] { Action(kind, blocks) } } : block.Step;
                var rules = new[] { new ProgramRule(kind, new[] { step }) };
                Assert.That(ProgramCheck.Faults(type, rules, Vessel.Catalog.Items, Vessel.Catalog.Schematics.All), Is.Empty, $"{type} {kind}: {block.Keyword} {block.Words}");
            }
        }

        Assert.That(Types.Select(t => ProgramBlocks.For(t, snapshot, Vessel.Catalog).Count), Is.EqualTo(new[] { 12, 12, 3, 5 }));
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
    public void ABotProgram_IsOfferedOnlyBotBlocks()
    {
        var blocks = ProgramBlocks.For(ProgramFor.OfBot(new ItemId("extraction_bot")), new Vessel().Engine.Snapshot, Vessel.Catalog);

        Assert.That(blocks.Select(b => $"{b.Keyword} {b.Words}"), Is.EqualTo(new[]
        {
            "IF this has no target", "IF this carries cargo", "IF this is at the craft",
            "TARGET = [nearest|farthest] rock [with locks [cmp] [n]]", "RETURN to craft",
        }));
    }

    [Test]
    public void TheLocksFilter_IsAToggle_AndItsCount_Is0To8()
    {
        var snapshot = new Vessel().Engine.Snapshot;
        var bot = ProgramFor.OfBot(new ItemId("extraction_bot"));
        RuleStep target = new SetTarget(RockSelector.Nearest, null);

        Assert.That(ProgramBlocks.Slots(target, bot, snapshot, Vessel.Catalog).Select(s => s.Use), Is.EqualTo(new[] { SlotUse.Rock, SlotUse.Filter }));

        var filtered = ProgramBlocks.With(target, 1, "Locks", 0);
        Assert.That(RuleText.Words(filtered, Vessel.Catalog), Is.EqualTo("target = nearest rock with locks < 1"));
        var slots = ProgramBlocks.Slots(filtered, bot, snapshot, Vessel.Catalog);
        Assert.That(slots.Select(s => s.Use), Is.EqualTo(new[] { SlotUse.Rock, SlotUse.Filter, SlotUse.Comparison, SlotUse.Locks }));
        Assert.That((slots[3].Min, slots[3].Max), Is.EqualTo((0L, 8L)));
        Assert.That(RuleText.Words(ProgramBlocks.With(filtered, 3, null, 50), Vessel.Catalog), Is.EqualTo("target = nearest rock with locks < 8"));
        Assert.That(RuleText.Words(ProgramBlocks.With(filtered, 1, "None", 0), Vessel.Catalog), Is.EqualTo("target = nearest rock"));
    }
}
