using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Programs;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The shipped catalog with a second kind of target, a <c>scrap_pile</c> with a <c>size</c> tag and a <c>mass</c>, that the
/// miners may also target: what an editor test needs to switch a where to a tag, or a target to another kind.
/// The shipped catalog altered with <c>with</c>, since this suite has no catalog builder of its own.
/// </summary>
internal static class StagesCatalog
{
    public static readonly TargetKind ScrapPile = new(new TargetKindId("scrap_pile"), "Scrap Pile", new[]
    {
        new TargetProperty("size", "size", PropertyType.Tag, null, new[] { "small", "large" }),
        new TargetProperty("mass", "mass", PropertyType.Number, "kg", Array.Empty<string>()),
    });

    public static readonly ContentCatalog Catalog = Vessel.Catalog with
    {
        Purposes = Vessel.Catalog.Purposes
            .Select(p => p.Id == Runs.Mining ? p with { Targets = new[] { new TargetKindId("rock"), ScrapPile.Id } } : p)
            .ToList(),
        TargetKinds = Vessel.Catalog.TargetKinds.Append(ScrapPile).ToList(),
    };
}

/// <summary>
/// A target's stages as the Programs screen edits them (target picker spec, Decision 6): dropped only into a target's
/// stages, kept wheres-first and at most six, reordered within the list, and kept or dropped as a whole when the target's
/// kind changes, with undo bringing back what the change took.
/// </summary>
public class ProgramEditorStagesTests
{
    private const string Target = "rules[1].body[0].then[0]";
    private const string Stages = Target + ".stages";
    private const string TargetBody = "rules[1].body";

    private static readonly TargetKindId Rock = new("rock");

    private static ProgramEditor NearestRock() => ProgramEditor.For(Vessel.Catalog.Program(new ProgramId("nearest_rock"))!);

    private static IReadOnlyList<TargetStage> StagesOf(ProgramEditor editor) => ((SetTarget)ProgramPath.Step(editor.Rules, Target)!).Stages;

    private static RuleStep With(RuleStep step, int slot, string? value, long number, TargetKind within) => ProgramBlocks.With(
        step, slot, value, number, ProgramFor.OfPurpose(Runs.Mining), new Vessel().Engine.Snapshot, StagesCatalog.Catalog, within);

    [Test]
    public void AStage_GoesOnlyIntoAStagesList()
    {
        var editor = NearestRock();

        Assert.That(editor.CanInsert(TargetBody, 0, new SortBy("locks", SortOrder.Low)), Is.False);
        Assert.That(editor.CanInsert(Stages, 0, new ReturnToCraft()), Is.False);
        Assert.That(editor.CanInsert(Stages, 0, new SortBy("locks", SortOrder.Low)), Is.True);
        Assert.That(editor.Insert(Stages, 0, new SortBy("locks", SortOrder.Low)), Is.True);
        Assert.That(StagesOf(editor), Is.EqualTo(new TargetStage[] { new SortBy("locks", SortOrder.Low), new SortBy("distance", SortOrder.Low) }));
    }

    [Test]
    public void AWhere_IsRefusedUnderASort()
    {
        var editor = NearestRock();
        var where = new WhereNumber("locks", Comparison.LessThan, 1);

        Assert.That(editor.CanInsert(Stages, 1, where), Is.False);
        Assert.That(editor.CanInsert(Stages, 0, where), Is.True);
    }

    [Test]
    public void ASeventhStage_IsRefused()
    {
        var editor = NearestRock();
        for (var i = 1; i < ProgramCheck.MostStages; i++)
        {
            Assert.That(editor.Insert(Stages, i, new SortBy("locks", SortOrder.Low)), Is.True, $"stage {i + 1}");
        }

        Assert.That(editor.CanInsert(Stages, 0, new WhereNumber("locks", Comparison.LessThan, 1)), Is.False);
    }

    [Test]
    public void MovingAStage_WithinItsList_ChangesTheOrder()
    {
        var editor = NearestRock();
        Assert.That(editor.Insert(Stages, 1, new SortBy("locks", SortOrder.Low)), Is.True);

        Assert.That(editor.Move($"{Stages}[1]", Stages, 0), Is.True);

        Assert.That(StagesOf(editor), Is.EqualTo(new TargetStage[] { new SortBy("locks", SortOrder.Low), new SortBy("distance", SortOrder.Low) }));
        Assert.That(editor.CanMove($"{Stages}[0]", TargetBody, 0), Is.False, "a stage stays in a target's stages");
        Assert.That(editor.CanMove($"{TargetBody}[0]", Stages, 0), Is.False, "nothing else goes into them");
    }

    [Test]
    public void AWhere_CannotBeMovedBelowASort()
    {
        var editor = NearestRock();
        Assert.That(editor.Insert(Stages, 0, new WhereNumber("locks", Comparison.LessThan, 1)), Is.True);

        Assert.That(editor.CanMove($"{Stages}[0]", Stages, 2), Is.False);
    }

    [Test]
    public void EditedAndEditedBack_ReadsUnchanged()
    {
        var editor = NearestRock();
        editor.Replace($"{Stages}[0]", new SortBy("locks", SortOrder.Low));
        Assert.That(editor.Changed, Is.True);

        Assert.That(editor.Undo(), Is.True);

        Assert.That(editor.Changed, Is.False);
    }

    [Test]
    public void AWhere_SwitchedToATagProperty_BecomesAWhereTag()
    {
        var pile = StagesCatalog.ScrapPile;

        Assert.That(With(new WhereNumber("mass", Comparison.GreaterThan, 5000), 0, "size", 0, pile),
            Is.EqualTo(new WhereTag("size", Comparison.Equal, "small")));
        Assert.That(With(new WhereTag("size", Comparison.NotEqual, "large"), 0, "mass", 0, pile),
            Is.EqualTo(new WhereNumber("mass", Comparison.GreaterOrEqual, 0)));
        Assert.That(With(new WhereNumber("locks", Comparison.LessThan, 1), 0, "distance", 0, pile),
            Is.EqualTo(new WhereNumber("distance", Comparison.GreaterOrEqual, 0)),
            "a where switched to a number lets every thing through until the player sets it (final review, Minor 2)");

        var bot = ProgramFor.OfPurpose(Runs.Mining);
        var slots = ProgramBlocks.Slots(new WhereTag("size", Comparison.Equal, "small"), bot, new Vessel().Engine.Snapshot, StagesCatalog.Catalog, pile);
        Assert.That(slots.Select(s => s.Use), Is.EqualTo(new[] { SlotUse.Property, SlotUse.Comparison, SlotUse.Tag }));
        Assert.That(slots[1].Options.Select(o => o.Label), Is.EqualTo(new[] { "=", "!=" }));
        Assert.That(slots[2].Options.Select(o => o.Id), Is.EqualTo(new[] { "small", "large" }));
    }

    [Test]
    public void ASort_IsOfferedNumbersOnly()
    {
        var bot = ProgramFor.OfPurpose(Runs.Mining);
        var slots = ProgramBlocks.Slots(new SortBy("distance", SortOrder.Low), bot, new Vessel().Engine.Snapshot, StagesCatalog.Catalog, StagesCatalog.ScrapPile);

        Assert.That(slots[0].Options.Select(o => o.Id), Is.EqualTo(new[] { "distance", "locks", "mass" }));
    }

    [Test]
    public void Within_IsTheKindOfTheTargetAStageStandsUnder()
    {
        var editor = NearestRock();

        Assert.That(ProgramBlocks.Within(editor.Rules, $"{Stages}[0]", Vessel.Catalog)?.Id, Is.EqualTo(Rock));
        Assert.That(ProgramBlocks.Within(editor.Rules, Target, Vessel.Catalog), Is.Null);
    }

    [Test]
    public void SetKind_DropsStagesTheNewKindCannotHold_AndUndoPutsThemBack()
    {
        var editor = NearestRock();
        Assert.That(editor.Insert(Stages, 0, new WhereNumber("load", Comparison.GreaterThan, 1_000_000)), Is.True);
        Assert.That(editor.Insert(Stages, 1, new WhereNumber("locks", Comparison.LessThan, 1)), Is.True);
        var before = StagesOf(editor);

        editor.SetKind(Target, StagesCatalog.ScrapPile.Id, StagesCatalog.Catalog);

        Assert.That(((SetTarget)ProgramPath.Step(editor.Rules, Target)!).Kind, Is.EqualTo(StagesCatalog.ScrapPile.Id));
        Assert.That(StagesOf(editor), Is.EqualTo(new TargetStage[] { new WhereNumber("locks", Comparison.LessThan, 1), new SortBy("distance", SortOrder.Low) }),
            "a scrap pile has no load; distance and locks every kind has");
        Assert.That(editor.Faults(StagesCatalog.Catalog), Is.Empty);

        Assert.That(editor.Undo(), Is.True);
        Assert.That(StagesOf(editor), Is.EqualTo(before));
    }
}
