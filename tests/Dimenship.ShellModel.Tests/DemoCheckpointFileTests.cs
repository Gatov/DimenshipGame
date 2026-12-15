using Dimenship.Core.Programs;
using System.Text.Json.Nodes;
using Dimenship.ShellModel.Demo;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

public class DemoCheckpointFileTests
{
    private static MissionAction Take => new(MissionActionKind.Target, new MissionSubject(MissionSelector.Farthest, ContactClass.Objective));
    private static MissionAction Wait => new(MissionActionKind.HoldPosition);
    private static MissionCondition Holding => new(MissionConditionKind.SelfHolds, Comparison: Comparison.NotEqual, Value: 2, Cargo: CorridorWatch.Recording);
    private static MissionCondition Hostile => CorridorWatch.HoldWhileHostileNear.When!;

    /// <summary>The preset with the hold rule added at the bottom, the authored fix.</summary>
    private static MissionProgram TheFixedProgram() =>
        new(CorridorWatch.Preset.Rules.Append(CorridorWatch.HoldWhileHostileNear).ToList());

    private static DirectorMemory Memory(MissionProgram flown) =>
        new(
            Visit: 9,
            Index: 8,
            Captured: new[] { new CapturedTrip(2, flown) },
            Debriefed: new long[] { 2 },
            Attempts: 1,
            Failures: 1,
            LastDebrief: 2);

    private static DemoCheckpoint TheFixCheckpoint() =>
        new("fix", Memory(CorridorWatch.Preset), TheFixedProgram());

    /// <summary>Records hold lists by reference, so a program is compared by what it says.</summary>
    private static string Describe(MissionProgram program) =>
        string.Join(" | ", program.Rules.Select(DescribeRule));

    private static string DescribeRule(MissionRule rule) =>
        $"when={(rule.When is null ? "null" : DescribeCondition(rule.When))} "
        + $"priority={rule.Priority} then=[{DescribeAll(rule.Then)}]";

    private static string DescribeCondition(MissionCondition condition) =>
        $"{condition.Kind}:{condition.Subject?.ToString() ?? "null"}:{condition.Comparison}:{condition.Value}:{condition.Cargo ?? "null"}";

    private static string DescribeAll(IReadOnlyList<MissionStatement> statements) =>
        string.Join(", ", statements.Select(DescribeStatement));

    private static string DescribeStatement(MissionStatement statement) => statement switch
    {
        MissionAction action => $"{action.Kind}:{action.Subject?.ToString() ?? "null"}",
        MissionBranch branch =>
            $"branch(arms=[{string.Join("; ", branch.Arms.Select(a => $"{DescribeCondition(a.When)} -> [{DescribeAll(a.Then)}]"))}]"
            + $" otherwise={(branch.Otherwise is null ? "null" : $"[{DescribeAll(branch.Otherwise)}]")})",
        _ => throw new InvalidOperationException(statement.ToString()),
    };

    private static string Describe(DirectorMemory memory) =>
        $"visit={memory.Visit} index={memory.Index} attempts={memory.Attempts} failures={memory.Failures} "
        + $"last={memory.LastDebrief?.ToString() ?? "null"} debriefed=[{string.Join(",", memory.Debriefed)}] "
        + $"captured=[{string.Join("; ", memory.Captured.Select(t => $"{t.Mission}:{Describe(t.Program)}"))}]";

    private static JsonObject Written(DemoCheckpoint checkpoint) =>
        JsonNode.Parse(DemoCheckpointFile.Write(checkpoint))!.AsObject();

    private static DemoCheckpointRead ReadBack(JsonNode json) => DemoCheckpointFile.Read(json.ToJsonString());

    [Test]
    public void TheFixedProgram_AndADirectorThatJudgedATrip_RoundTrip()
    {
        var checkpoint = TheFixCheckpoint();

        var read = DemoCheckpointFile.Read(DemoCheckpointFile.Write(checkpoint));

        Assert.That(read.Errors, Is.Empty);
        Assert.That(read.Succeeded, Is.True);
        var back = read.Checkpoint!;
        Assert.That(back.BeatId, Is.EqualTo("fix"));
        Assert.That(Describe(back.Director), Is.EqualTo(Describe(checkpoint.Director)));
        Assert.That(Describe(back.Program), Is.EqualTo(Describe(checkpoint.Program)));
        Assert.That(back.Stem, Is.EqualTo("09-fix"));
    }

    [Test]
    public void ARuleWithNoCondition_AndAPriority_RoundTrip()
    {
        var program = new MissionProgram(new[]
        {
            new MissionRule(null, new MissionStatement[] { new MissionAction(MissionActionKind.MoveToward, new MissionSubject(MissionSelector.Nearest, ContactClass.Cover)) }, 7),
            new MissionRule(Hostile, new MissionStatement[] { new MissionAction(MissionActionKind.Other) }),
        });
        var checkpoint = new DemoCheckpoint("fix", Memory(program) with { LastDebrief = null }, program);

        var read = DemoCheckpointFile.Read(DemoCheckpointFile.Write(checkpoint));

        Assert.That(read.Errors, Is.Empty);
        Assert.That(Describe(read.Checkpoint!.Program), Is.EqualTo(Describe(program)));
        Assert.That(read.Checkpoint.Director.LastDebrief, Is.Null);
    }

    [Test]
    public void ABranch_WithAnOtherwise_RoundTrips()
    {
        var branch = new MissionBranch(
            new[]
            {
                new MissionArm(Hostile, new MissionStatement[] { Wait }),
                new MissionArm(Holding, new MissionStatement[] { Take }),
            },
            new MissionStatement[] { new MissionAction(MissionActionKind.ReturnToCraft) });
        var noElse = new MissionBranch(
            new[] { new MissionArm(Hostile, new MissionStatement[] { Wait }) },
            null);
        var program = new MissionProgram(new[]
        {
            new MissionRule(Holding, new MissionStatement[] { branch, noElse }, 3),
        });
        var checkpoint = new DemoCheckpoint("fix", Memory(program), program);

        var read = DemoCheckpointFile.Read(DemoCheckpointFile.Write(checkpoint));

        Assert.That(read.Errors, Is.Empty);
        Assert.That(Describe(read.Checkpoint!.Program), Is.EqualTo(Describe(program)));
        var back = (MissionBranch)read.Checkpoint.Program.Rules[0].Then[0];
        Assert.That(back.Otherwise, Is.Not.Null);
        Assert.That(((MissionBranch)read.Checkpoint.Program.Rules[0].Then[1]).Otherwise, Is.Null);
    }

    [Test]
    public void Writing_IsByteStable_AndEndsEveryLineInALineFeed()
    {
        var first = DemoCheckpointFile.Write(TheFixCheckpoint());
        var second = DemoCheckpointFile.Write(TheFixCheckpoint());

        Assert.That(second, Is.EqualTo(first));
        Assert.That(first, Does.Not.Contain("\r"));
        Assert.That(first, Does.EndWith("\n"));
    }

    [Test]
    public void AMissingField_IsReportedByItsPath()
    {
        var json = Written(TheFixCheckpoint());
        json["director"]!.AsObject().Remove("attempts");

        var read = ReadBack(json);

        Assert.That(read.Succeeded, Is.False);
        Assert.That(read.Checkpoint, Is.Null);
        Assert.That(read.Errors, Has.Count.EqualTo(1));
        Assert.That(read.Errors[0], Does.Contain("director.attempts"));
    }

    [Test]
    public void AMissingSubject_IsAnError_WhereAnExplicitNullIsNot()
    {
        var json = Written(TheFixCheckpoint());
        var action = json["program"]!["rules"]![2]!["then"]![0]!["action"]!.AsObject();
        Assert.That(action.ContainsKey("subject"), Is.True, "the writer states a null subject outright");
        action.Remove("subject");

        var read = ReadBack(json);

        Assert.That(read.Succeeded, Is.False);
        Assert.That(read.Errors, Has.Count.EqualTo(1));
        Assert.That(read.Errors[0], Does.Contain("program.rules[2].then[0].action.subject"));
    }

    [Test]
    public void AMissingCargo_IsAnError_WhereAnExplicitNullIsNot()
    {
        var json = Written(TheFixCheckpoint());
        var when = json["program"]!["rules"]![2]!["when"]!.AsObject();
        Assert.That(when.ContainsKey("cargo"), Is.True, "the writer states a null cargo outright");
        when.Remove("cargo");

        var read = ReadBack(json);

        Assert.That(read.Errors, Has.Count.EqualTo(1));
        Assert.That(read.Errors[0], Does.Contain("program.rules[2].when.cargo"));
    }

    [Test]
    public void AnUnknownClass_IsRefused_ByItsPath()
    {
        var json = Written(TheFixCheckpoint());
        json["program"]!["rules"]![2]!["when"]!["subject"]!.AsObject()["class"] = "Patrol";

        var read = ReadBack(json);

        Assert.That(read.Errors, Has.Count.EqualTo(1));
        Assert.That(read.Errors[0], Does.Contain("program.rules[2].when.subject.class").And.Contain("'Patrol'"));
    }

    [Test]
    public void AnUnknownField_IsRefused()
    {
        var json = Written(TheFixCheckpoint());
        json["director"]!.AsObject()["mood"] = "hopeful";

        var read = ReadBack(json);

        Assert.That(read.Succeeded, Is.False);
        Assert.That(read.Errors, Is.Not.Empty);
        Assert.That(read.Errors[0], Does.Contain("director"));
    }

    [Test]
    public void AStatementWithBothAnActionAndABranch_IsRefused()
    {
        var json = Written(TheFixCheckpoint());
        var statement = json["program"]!["rules"]![2]!["then"]![0]!.AsObject();
        statement["branch"] = new JsonObject { ["arms"] = new JsonArray(), ["otherwise"] = null };

        var read = ReadBack(json);

        Assert.That(read.Succeeded, Is.False);
        Assert.That(read.Errors, Has.Count.EqualTo(1));
        Assert.That(read.Errors[0], Does.Contain("program.rules[2].then[0]"));
    }

    [Test]
    public void AStatementWithNeitherAnActionNorABranch_IsRefused()
    {
        var json = Written(TheFixCheckpoint());
        var statement = json["program"]!["rules"]![2]!["then"]![0]!.AsObject();
        statement.Remove("action");

        var read = ReadBack(json);

        Assert.That(read.Succeeded, Is.False);
        Assert.That(read.Errors[0], Does.Contain("program.rules[2].then[0]"));
    }

    [Test]
    public void AnEnumWrittenAsANumber_IsRefused()
    {
        var json = Written(TheFixCheckpoint());
        json["program"]!["rules"]![1]!["when"]!.AsObject()["kind"] = "42";

        var read = ReadBack(json);

        Assert.That(read.Succeeded, Is.False);
        Assert.That(read.Errors, Has.Count.EqualTo(1));
        Assert.That(read.Errors[0], Does.Contain("program.rules[1].when.kind"));
        Assert.That(read.Errors[0], Does.Contain("42"));
    }

    [Test]
    public void AnEnumInTheWrongCase_IsRefused()
    {
        var json = Written(TheFixCheckpoint());
        json["program"]!["rules"]![1]!["when"]!.AsObject()["kind"] = "selfholds";

        var read = ReadBack(json);

        Assert.That(read.Succeeded, Is.False);
    }

    [Test]
    public void ANewerVersion_IsRefused_RatherThanHalfRead()
    {
        var json = Written(TheFixCheckpoint());
        json["version"] = 4;
        json["somethingVersionFourAdded"] = true;

        var read = ReadBack(json);

        Assert.That(read.Succeeded, Is.False);
        Assert.That(read.Checkpoint, Is.Null);
        Assert.That(read.Errors, Has.Count.EqualTo(1));
        Assert.That(read.Errors[0], Does.Contain("version 4"));
    }

    [Test]
    public void EveryErrorIsCollected_NotOnlyTheFirst()
    {
        var json = Written(TheFixCheckpoint());
        var director = json["director"]!.AsObject();
        director.Remove("attempts");
        director.Remove("failures");

        var read = ReadBack(json);

        Assert.That(read.Errors, Has.Count.EqualTo(2));
        Assert.That(read.Errors[0], Does.Contain("director.attempts"));
        Assert.That(read.Errors[1], Does.Contain("director.failures"));
    }

    [Test]
    public void AFileThatIsNotJson_IsOneError_NotAnException()
    {
        var read = DemoCheckpointFile.Read("{ not json");

        Assert.That(read.Succeeded, Is.False);
        Assert.That(read.Errors, Has.Count.EqualTo(1));
    }

    [Test]
    public void ACheckpointWhoseBeatMovedInTheList_IsReported()
    {
        var beats = PublisherDemo.Beats;
        var debrief = beats.ToList().FindIndex(b => b.Id == "debrief");
        var checkpoint = new DemoCheckpoint("fix", Memory(CorridorWatch.Preset) with { Index = debrief }, TheFixedProgram());

        var errors = checkpoint.Check(beats);

        Assert.That(errors, Has.Count.EqualTo(1));
        Assert.That(errors[0], Does.Contain("'fix'").And.Contain("'debrief'").And.Contain("re-record"));
    }

    [Test]
    public void ACheckpointWhoseIndexIsOutsideTheBeatList_IsReported()
    {
        var checkpoint = new DemoCheckpoint("fix", Memory(CorridorWatch.Preset) with { Index = 99 }, TheFixedProgram());

        var errors = checkpoint.Check(PublisherDemo.Beats);

        Assert.That(errors, Has.Count.EqualTo(1));
        Assert.That(errors[0], Does.Contain("re-record"));
    }

    [Test]
    public void ACheckpointThatNamesItsBeat_HasNoErrors()
    {
        var beats = PublisherDemo.Beats;
        var fix = beats.ToList().FindIndex(b => b.Id == "fix");
        var checkpoint = new DemoCheckpoint("fix", Memory(CorridorWatch.Preset) with { Index = fix }, TheFixedProgram());

        Assert.That(checkpoint.Check(beats), Is.Empty);
    }

    [Test]
    public void AVersionTwoFile_TheOldVocabulary_IsRefused_NotMisread()
    {
        var json = Written(TheFixCheckpoint());
        json["version"] = 2;

        var read = ReadBack(json);

        Assert.That(read.Succeeded, Is.False);
        Assert.That(read.Errors, Has.Count.EqualTo(1));
        Assert.That(read.Errors[0], Does.Contain("version 2"));
    }

    [Test]
    public void AVersionOneFile_IsRefused()
    {
        var json = Written(TheFixCheckpoint());
        json["version"] = 1;
        json["director"]!.AsObject().Remove("leadSubmittedAt");

        var read = ReadBack(json);

        Assert.That(read.Succeeded, Is.False);
        Assert.That(read.Errors, Has.Count.EqualTo(1));
        Assert.That(read.Errors[0], Does.Contain("version 1"));
    }

    [TestCase(400L)]
    [TestCase(null)]
    public void TheLeadTick_RoundTrips(long? tick)
    {
        var checkpoint = TheFixCheckpoint() with { Director = TheFixCheckpoint().Director with { LeadSubmittedAt = tick } };

        var read = DemoCheckpointFile.Read(DemoCheckpointFile.Write(checkpoint));

        Assert.That(read.Succeeded, Is.True, string.Join("; ", read.Errors));
        Assert.That(read.Checkpoint!.Director.LeadSubmittedAt, Is.EqualTo(tick));
    }

    [Test]
    public void AMissingLeadTick_IsReportedByItsPath_WhereAnExplicitNullIsNot()
    {
        var json = Written(TheFixCheckpoint());
        json["director"]!.AsObject().Remove("leadSubmittedAt");

        var read = ReadBack(json);

        Assert.That(read.Succeeded, Is.False);
        Assert.That(read.Errors, Has.Count.EqualTo(1));
        Assert.That(read.Errors[0], Does.Contain("director.leadSubmittedAt"));
    }
}
