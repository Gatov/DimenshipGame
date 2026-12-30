using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Simulation;
using Dimenship.ShellModel.Missions;
using Dimenship.ShellModel.Programs;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;
using static Dimenship.Core.Tests.Simulation.ShippedFight;

namespace Dimenship.ShellModel.Tests;

/// <summary>How a fighter's program is said to have done, against the trips the vessel keeps.</summary>
public class ProgramRecordTests
{
    /// <summary>
    /// A crew of fighters sent to a fight, not home yet. Each flies the fighters' program, or where <paramref name="own"/> says so a second one with
    /// the very same rules, so the two differ by id alone.
    /// </summary>
    private static (SimulationEngine Engine, ProgramId Other) Sent(StratumId site, params bool[] own)
    {
        var engine = WithABadDayAhead(own.Select(_ => Fighter).ToArray());
        var fight = engine.Snapshot.Program(Fight)!;
        var other = ((CommandAccepted)engine.Execute(new AddProgram(fight.For, "Other", fight.Rules))).Program!.Value;
        var bots = engine.Snapshot.Bots.Select(b => b.Id).ToArray();
        for (var i = 0; i < own.Length; i++)
        {
            Assert.That(engine.Execute(new SetBotProgram(bots[i], own[i] ? other : Fight)), Is.InstanceOf<CommandAccepted>());
        }

        Send(engine, site, bots);
        return (engine, other);
    }

    private static (WorldSnapshot Snapshot, ProgramId Other) Flown(StratumId site, params bool[] own)
    {
        var (engine, other) = Sent(site, own);
        Missions.AdvanceUntilAllHome(engine);
        return (engine.Snapshot, other);
    }

    private static ProgramRecord? RecordOf(WorldSnapshot snapshot, ProgramId program) => ProgramRecord.Of(snapshot, Catalog, snapshot.Program(program)!);

    [Test]
    public void TwoBotsOnOneProgram_AreOneFight_AndTheWholeBill()
    {
        var (snapshot, _) = Flown(Skirmish, false, false);
        var trip = snapshot.Missions.Single();
        var record = RecordOf(snapshot, Fight)!;

        Assert.That((record.Fights, record.Won), Is.EqualTo((1, 1)));
        Assert.That(record.Lines(Catalog), Is.EqualTo(new[] { "1 FIGHT · 1 WON · " + string.Join(" · ", FightBill.Of(trip, Catalog)!.Lines(Catalog)) }));
    }

    [Test]
    public void TwoProgramsInOneCrew_EachHaveTheirOwnBotsShare()
    {
        var (snapshot, other) = Flown(Skirmish, false, true);
        var trip = snapshot.Missions.Single();
        var (one, two) = (RecordOf(snapshot, Fight)!, RecordOf(snapshot, other)!);

        Assert.That((one.Fights, two.Fights), Is.EqualTo((1, 1)));
        Assert.That(one.Bill!.And(two.Bill!).Lines(Catalog), Is.EqualTo(FightBill.Of(trip, Catalog)!.Lines(Catalog)), "nothing is credited twice or dropped");
        Assert.That(one.Bill.Landed.Sum(a => a.Quantity), Is.EqualTo(trip.Run!.LandedBy(0)));
    }

    /// <summary>By its id alone, a program just rewritten would be credited with what its old rules won.</summary>
    [Test]
    public void AnEditedProgram_StartsAgain_AndSaysWhatItLeftOut()
    {
        var (snapshot, _) = Flown(Skirmish, false);
        var program = snapshot.Program(Fight)!;

        var edited = program with { Rules = program.Rules.Take(1).ToList() };
        Assert.That(ProgramRecord.Of(snapshot, Catalog, edited)!.Lines(Catalog),
            Is.EqualTo(new[] { "NO FIGHTS YET WITH THESE RULES", "NOT COUNTED: 1 WITH EARLIER RULES" }));

        var retold = program with { Rules = program.Rules.Select(r => r with { Body = r.Body.ToList() }).ToList() };
        Assert.That(ProgramRecord.Of(snapshot, Catalog, retold)!.Fights, Is.EqualTo(1), "the same rules in other lists are the same rules");
    }

    /// <summary>The heading of a rule is a note to its reader: renamed, it flies as it did.</summary>
    [Test]
    public void AProgramWhoseRuleIsRenamed_KeepsItsRecord()
    {
        var (snapshot, _) = Flown(Skirmish, false);
        var program = snapshot.Program(Fight)!;
        var renamed = program with { Rules = program.Rules.Select(r => r with { Name = $"{r.Name} NOW" }).ToList() };
        Assert.That(ProgramRecord.Of(snapshot, Catalog, renamed)!.Lines(Catalog), Is.EqualTo(RecordOf(snapshot, Fight)!.Lines(Catalog)));
    }

    /// <summary>A bot with no whole thruster stays aboard, and its program has then fought nothing, whatever its crewmate won.</summary>
    [Test]
    public void AProgramWhoseBotNeverLeft_HasNoFight()
    {
        var engine = WithABadDayAhead(Fighter, Fighter.WithBroken("thruster"));
        var fight = engine.Snapshot.Program(Fight)!;
        var other = ((CommandAccepted)engine.Execute(new AddProgram(fight.For, "Other", fight.Rules))).Program!.Value;
        var bots = engine.Snapshot.Bots.Select(b => b.Id).ToArray();
        Assert.That(engine.Execute(new SetBotProgram(bots[1], other)), Is.InstanceOf<CommandAccepted>());
        Send(engine, Skirmish, bots);
        Missions.AdvanceUntilAllHome(engine);

        Assert.That(engine.Snapshot.Missions.Single().Run!.Outcomes.Select(o => o.Left), Is.EqualTo(new[] { true, false }), "fixture");
        Assert.That(RecordOf(engine.Snapshot, Fight)!.Fights, Is.EqualTo(1));
        Assert.That(RecordOf(engine.Snapshot, other), Is.Null);
    }

    /// <summary>What a run says is worked out under today's numbers, so of a trip that flew otherwise it would say what never happened.</summary>
    [Test]
    public void AFightThatFliesOtherwiseToday_IsLeftOut()
    {
        var (snapshot, _) = Flown(Skirmish, false);
        var left = new[] { "NO FIGHTS YET WITH THESE RULES", "NOT COUNTED: 1 UNDER OLDER NUMBERS" };

        var longer = snapshot with { Missions = snapshot.Missions.Select(m => m with { DockedAtTick = m.DockedAtTick + 1 }).ToList() };
        Assert.That(RecordOf(longer, Fight)!.Lines(Catalog), Is.EqualTo(left));

        var lostThen = snapshot with { Missions = snapshot.Missions.Select(m => m with { Phase = MissionPhase.Lost }).ToList() };
        Assert.That(RecordOf(lostThen, Fight)!.Lines(Catalog), Is.EqualTo(left), "of the same length, and it ended otherwise");
    }

    [Test]
    public void ALostFight_IsAFight_AndNotAWin()
    {
        var (snapshot, _) = Flown(Nest, false);
        var record = RecordOf(snapshot, Fight)!;

        Assert.That((record.Fights, record.Won), Is.EqualTo((1, 0)));
        Assert.That(record.Lines(Catalog), Is.EqualTo(new[] { "1 FIGHT · 0 WON · LANDED NOTHING · LOST 1 BOT" }));
    }

    /// <summary>The snapshot has the whole run from the arrival, so a fight counted while it is fought would tell how it ends.</summary>
    [Test]
    public void AFightStillAway_IsNotCounted()
    {
        var (engine, _) = Sent(Skirmish, false);
        while (!MissionPhases.IsHome(engine.Snapshot.Missions.Single().Phase))
        {
            Assert.That(RecordOf(engine.Snapshot, Fight), Is.Null);
            engine.Advance(1);
        }

        Assert.That(RecordOf(engine.Snapshot, Fight), Is.Not.Null);
    }

    [Test]
    public void AProgramNoFightFlew_HasNoRecord()
    {
        var (snapshot, other) = Flown(Skirmish, false);
        Assert.That(RecordOf(snapshot, other), Is.Null, "it has the rules that were flown, and another id");

        var mined = Engine(Miner);
        Send(mined, ShallowRift, mined.Snapshot.Bots.Single().Id);
        Missions.AdvanceUntilAllHome(mined);
        Assert.That(mined.Snapshot.Programs.Select(p => ProgramRecord.Of(mined.Snapshot, Catalog, p)), Is.All.Null, "a mining trip is no fight");
    }

    [Test]
    public void TheLines_AreAsTheyAreRead()
    {
        var bill = new FightBill(new[] { new ItemAmount(Catalog.Scrap!.Value, 2_150_000) }, new[] { new ItemAmount(BasicMetals, 270_000) }, 1);
        Assert.That(new ProgramRecord(5, 4, bill, 2, 1).Lines(Catalog), Is.EqualTo(new[]
        {
            "5 FIGHTS · 4 WON · LANDED 2,150 KG OF SCRAP · LOST 1 BOT · REPAIRING WHAT BROKE TAKES 270 KG OF BASIC METALS",
            "NOT COUNTED: 2 WITH EARLIER RULES, 1 UNDER OLDER NUMBERS",
        }));
    }

    /// <summary>The screen shows the record of what the vessel runs: a draft has flown nothing, and an edit half made must not empty it.</summary>
    [Test]
    public void TheScreensRecord_IsOfTheProgramApplied_AndNotOfTheDraft()
    {
        var (engine, other) = Sent(Skirmish, true);
        var screen = new ProgramScreen(Catalog, engine.Execute);
        screen.See(engine.Snapshot);
        screen.PickPurpose(Fighting);
        screen.Show(other);
        Assert.That(screen.RecordLines, Is.Empty, "the fight is not over");

        Missions.AdvanceUntilAllHome(engine);
        screen.See(engine.Snapshot);
        var lines = screen.RecordLines;
        Assert.That(lines, Has.Count.EqualTo(1).And.One.StartsWith("1 FIGHT · 1 WON"));
        Assert.That(screen.RecordLines, Is.SameAs(lines), "every snapshot asks");

        Assert.That(screen.Edit(e => e.AddRule()), Is.True);
        Assert.That(screen.RecordLines, Is.EqualTo(lines));
        screen.Edit(e => e.Revert());

        Assert.That(screen.Edit(e => e.MoveRule(1, 0)), Is.True, "fixture");
        Assert.That(screen.Apply(), Is.True, "fixture");
        screen.See(engine.Snapshot);
        Assert.That(screen.RecordLines, Is.EqualTo(new[] { "NO FIGHTS YET WITH THESE RULES", "NOT COUNTED: 1 WITH EARLIER RULES" }));

        screen.New();
        Assert.That(screen.RecordLines, Is.Empty, "a new one was flown by nobody");
    }
}
