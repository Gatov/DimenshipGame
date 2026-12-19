using System.Text.Json.Nodes;
using Dimenship.ShellModel.Demo;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

public class DemoCheckpointFileTests
{
    private static DemoCheckpoint Waiting() => new("prepare", new DirectorMemory(IndexOf("prepare"), 1_709));

    private static int IndexOf(string beat) => PublisherDemo.Beats.ToList().FindIndex(b => b.Id == beat);

    private static JsonObject Written(DemoCheckpoint checkpoint) =>
        JsonNode.Parse(DemoCheckpointFile.Write(checkpoint))!.AsObject();

    private static DemoCheckpointRead ReadBack(JsonNode json) => DemoCheckpointFile.Read(json.ToJsonString());

    [TestCase(400L)]
    [TestCase(null)]
    public void ACheckpoint_RoundTrips_WithTheLeadTickAndWithout(long? tick)
    {
        var checkpoint = new DemoCheckpoint("prepare", new DirectorMemory(8, tick));

        var read = DemoCheckpointFile.Read(DemoCheckpointFile.Write(checkpoint));

        Assert.That(read.Errors, Is.Empty);
        Assert.That(read.Succeeded, Is.True);
        Assert.That(read.Checkpoint, Is.EqualTo(checkpoint));
        Assert.That(read.Checkpoint!.Stem, Is.EqualTo("08-prepare"));
    }

    [Test]
    public void Writing_IsByteStable_AndEndsEveryLineInALineFeed()
    {
        var first = DemoCheckpointFile.Write(Waiting());
        var second = DemoCheckpointFile.Write(Waiting());

        Assert.That(second, Is.EqualTo(first));
        Assert.That(first, Does.Not.Contain("\r"));
        Assert.That(first, Does.EndWith("\n"));
    }

    [Test]
    public void AMissingField_IsReportedByItsPath()
    {
        var json = Written(Waiting());
        json["director"]!.AsObject().Remove("index");

        var read = ReadBack(json);

        Assert.That(read.Succeeded, Is.False);
        Assert.That(read.Checkpoint, Is.Null);
        Assert.That(read.Errors, Has.Count.EqualTo(1));
        Assert.That(read.Errors[0], Does.Contain("director.index"));
    }

    [Test]
    public void AMissingLeadTick_IsReportedByItsPath_WhereAnExplicitNullIsNot()
    {
        var json = Written(Waiting());
        json["director"]!.AsObject().Remove("leadSubmittedAt");

        var read = ReadBack(json);

        Assert.That(read.Succeeded, Is.False);
        Assert.That(read.Errors, Has.Count.EqualTo(1));
        Assert.That(read.Errors[0], Does.Contain("director.leadSubmittedAt"));
    }

    [Test]
    public void EveryErrorIsCollected_NotOnlyTheFirst()
    {
        var json = Written(Waiting());
        json.Remove("beat");
        json["director"]!.AsObject().Remove("index");

        var read = ReadBack(json);

        Assert.That(read.Errors, Has.Count.EqualTo(2));
        Assert.That(read.Errors[0], Does.Contain("beat"));
        Assert.That(read.Errors[1], Does.Contain("director.index"));
    }

    [Test]
    public void AnUnknownField_IsRefused()
    {
        var json = Written(Waiting());
        json["director"]!.AsObject()["mood"] = "hopeful";

        var read = ReadBack(json);

        Assert.That(read.Succeeded, Is.False);
        Assert.That(read.Errors, Is.Not.Empty);
        Assert.That(read.Errors[0], Does.Contain("director"));
    }

    [Test]
    public void ANewerVersion_IsRefused_RatherThanHalfRead()
    {
        var json = Written(Waiting());
        json["version"] = 5;
        json["somethingVersionFiveAdded"] = true;

        var read = ReadBack(json);

        Assert.That(read.Succeeded, Is.False);
        Assert.That(read.Checkpoint, Is.Null);
        Assert.That(read.Errors, Has.Count.EqualTo(1));
        Assert.That(read.Errors[0], Does.Contain("version 5"));
    }

    /// <summary>
    /// Version 3 kept the program on screen, every trip's program and the debrief's counts. It is
    /// refused by its number and not by the first field this build does not know, so the person told
    /// is told to record again.
    /// </summary>
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void AnOlderVersion_IsRefused_ByItsNumber(int version)
    {
        var json = Written(Waiting());
        json["version"] = version;
        json["program"] = new JsonObject { ["rules"] = new JsonArray() };

        var read = ReadBack(json);

        Assert.That(read.Succeeded, Is.False);
        Assert.That(read.Errors, Has.Count.EqualTo(1));
        Assert.That(read.Errors[0], Does.Contain($"version {version}"));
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
        var checkpoint = new DemoCheckpoint("prepare", new DirectorMemory(IndexOf("lead")));

        var errors = checkpoint.Check(PublisherDemo.Beats);

        Assert.That(errors, Has.Count.EqualTo(1));
        Assert.That(errors[0], Does.Contain("'prepare'").And.Contain("'lead'").And.Contain("re-record"));
    }

    [Test]
    public void ACheckpointWhoseIndexIsOutsideTheBeatList_IsReported()
    {
        var errors = new DemoCheckpoint("prepare", new DirectorMemory(99)).Check(PublisherDemo.Beats);

        Assert.That(errors, Has.Count.EqualTo(1));
        Assert.That(errors[0], Does.Contain("re-record"));
    }

    [Test]
    public void ACheckpointThatNamesItsBeat_HasNoErrors()
    {
        Assert.That(Waiting().Check(PublisherDemo.Beats), Is.Empty);
    }
}
