using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.Replay.Tests;

/// <summary>
/// The replay harness (scheduling plan, M2). Every later scheduling ticket reports its effect as a
/// harness number against the M3 baseline, so the first thing pinned here is that one script on one
/// content tree gives one report.
/// </summary>
public class ReplayTests
{
    private static readonly ContentLoadResult Content =
        new JsonContentSource(new DirectoryContentFileSystem(Path.Combine(AppContext.BaseDirectory, "content")))
            .Load();

    private static ContentCatalog Catalog =>
        Content.Catalog
        ?? throw new InvalidOperationException(
            "the shipped content does not load:\n" + string.Join("\n", Content.Errors));

    private static ScriptLoadResult Parse(string json) => ReplayScript.Parse(json, Catalog, Content.Scenarios);

    private static ReplayScript Script(string json)
    {
        var result = Parse(json);
        Assert.That(result.Errors, Is.Empty, "the fixture script does not parse");
        return result.Script!;
    }

    private static ReplayResult Run(ReplayScript script) =>
        Replay.Run(Catalog, Content.Scenarios.Single(s => s.Id == script.Scenario), script);

    private static ReplayScript Smoke() =>
        Script(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "scripts", "smoke.json")));

    [Test]
    public void OneScript_RunTwice_GivesByteIdenticalReports()
    {
        var first = ReplayReport.Format(Run(Smoke()));
        var second = ReplayReport.Format(Run(Smoke()));

        Assert.That(second, Is.EqualTo(first));
        Assert.That(first, Does.Contain("Final state SHA-256: `"));
        Assert.That(first, Does.Not.Contain("\r"), "a report must not take the platform's newline");
    }

    [Test]
    public void TheSmokeScript_ExercisesEveryTable()
    {
        // A determinism test over a run where nothing happened would prove very little.
        var result = Run(Smoke());

        Assert.That(result.Demands.All(d => d.ReadyAtTick is not null), Is.True, "every demand should finish");
        Assert.That(result.Interventions, Is.EqualTo(result.Demands.Count));
        Assert.That(result.MaterialTiedUp, Is.Not.Empty);
        Assert.That(result.Changeovers.Any(c => c.Count > 0), Is.True, "nothing switched over");
    }

    [Test]
    public void ADemandNotReadyByTheEnd_IsReportedSo_NotDropped()
    {
        var result = Run(Script("""
            {
              "scenario": "default_vessel",
              "endTick": 10,
              "demands": [ { "id": "late", "tick": 0, "item": "component", "quantity": 4000 } ]
            }
            """));

        var late = result.Demands.Single();
        Assert.That(late.CommittedAtTick, Is.EqualTo(0));
        Assert.That(late.ReadyAtTick, Is.Null);
        Assert.That(late.Delivered, Is.EqualTo(0));
        Assert.That(ReplayReport.Format(result), Does.Contain("| late | component | 4000 | 0 | 0 | not ready |"));
        Assert.That(
            result.Unfinished.Where(u => u.Demand == "late"), Is.Not.Empty,
            "a demand that is not ready must say which of its tasks are still open");
    }

    [Test]
    public void AReadyDemand_LeavesNoUnfinishedWork()
    {
        Assert.That(Run(Smoke()).Unfinished, Is.Empty);
    }

    [Test]
    public void ADemandsPriority_IsLentToItsPlan_AtCommit()
    {
        var result = Run(Script("""
            {
              "scenario": "default_vessel",
              "endTick": 2,
              "demands": [ { "id": "urgent", "tick": 0, "item": "component", "quantity": 1000, "priority": "High" } ]
            }
            """));

        Assert.That(result.Demands.Single().Demand.Priority, Is.EqualTo(Priority.High));
        Assert.That(ReplayReport.Format(result), Does.Contain("| High |"));
        Assert.That(result.Interventions, Is.EqualTo(1), "a priority given with the demand is part of one command");
    }

    [TestCase("smoke.json")]
    [TestCase("situation-a.json")]
    [TestCase("situation-b.json")]
    [TestCase("situation-b-alone.json")]
    [TestCase("situation-b-priority.json")]
    [TestCase("situation-a-priority.json")]
    [TestCase("situation-b-contested.json")]
    [TestCase("situation-b-hold.json")]
    [TestCase("revisit.json")]
    [TestCase("e1-a-sustained.json")]
    [TestCase("e1-b-urgent.json")]
    [TestCase("e1-b-alone.json")]
    [TestCase("e1-c-held-out.json")]
    [TestCase("e1-a-manual.json")]
    [TestCase("e1-b-manual.json")]
    [TestCase("move.json")]
    public void EveryShippedScript_StillParsesAgainstTheShippedContent(string file)
    {
        // A content rename would otherwise surface as a baseline nobody can rerun.
        var result = Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "scripts", file)));

        Assert.That(result.Errors, Is.Empty);
    }

    [Test]
    public void AConstructionDemand_DeliversIntoTheSlot_AndTheSlotBuilds()
    {
        // The composer's build mode sends the unit to the slot's own buffer. Without that the unit
        // lands in the hold, the plan still reads ready, and the facility never builds — which is
        // exactly the silent difference between a harness and the game this test exists to stop.
        // The hold is stocked, because the opening's 6,200 kg of metal does not pay for a 10,000 kg unit.
        var result = Run(Script("""
            {
              "scenario": "default_vessel",
              "endTick": 2000,
              "stock": [ { "item": "matter_mix", "quantity": 100000000 }, { "item": "basic_metals", "quantity": 40000000 } ],
              "demands": [
                { "id": "build", "tick": 0, "item": "factory_construction_unit", "quantity": 1000, "assemble": "factory_b" }
              ]
            }
            """));

        Assert.That(result.Demands.Single().ReadyAtTick, Is.Not.Null);
        var factoryB = result.FacilityTime.Single(f => f.Facility == new ExecutorId("factory_b"));
        Assert.That(factoryB.TicksByCategory.Sum(), Is.GreaterThan(0), "factory_b never counted a tick as built");
    }

    [Test]
    public void ChangeoverTicks_AgreeWithTheSwitchingColumn()
    {
        // Two readings of one thing, taken two ways — events for the count, status for the ticks
        // and the category. If they disagree, one of them is not measuring what it says.
        var result = Run(Smoke());
        var switching = (int)UtilizationCategory.SwitchingOver;

        foreach (var changeover in result.Changeovers)
        {
            var time = result.FacilityTime.Single(f => f.Facility == changeover.Facility);
            Assert.That(changeover.Ticks, Is.EqualTo(time.TicksByCategory[switching]), changeover.Facility.Value);
        }
    }

    [Test]
    public void AFacilityBuiltFromTheStart_AccountsForEveryTick()
    {
        var result = Run(Smoke());
        var extractor = result.FacilityTime.Single(f => f.Facility == new ExecutorId("extractor_01"));

        Assert.That(extractor.TicksByCategory.Sum(), Is.EqualTo(result.EndTick));
    }

    [Test]
    public void ScriptErrors_AreCollected_NotStoppedAtTheFirst()
    {
        var result = Parse("""
            {
              "scenario": "default_vessel",
              "endTick": 100,
              "demands": [
                { "id": "a", "tick": 0, "item": "unobtainium", "quantity": 1000 },
                { "id": "b", "tick": 100, "item": "component", "quantity": 1000 },
                { "id": "a", "tick": 0, "item": "component", "quantity": 0 }
              ]
            }
            """);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors, Has.Count.EqualTo(4), string.Join("\n", result.Errors));
    }

    [Test]
    public void AnUnknownScenario_IsRefused()
    {
        var result = Parse("""{ "scenario": "nowhere", "endTick": 10, "demands": [] }""");

        Assert.That(result.Errors, Has.Some.Contains("nowhere"));
    }

    [TestCase("""{ "scenario": "default_vessel", "endTick": 10, "demands": [ { "id": "x", "tick": 0, "item": "component", "quantity": 1.5 } ] }""")]
    [TestCase("""{ "scenario": "default_vessel", "endTick": 10, "demands": [], "speed": 4 }""")]
    [TestCase("""{ "scenario": "default_vessel", "endTick": 10, "demands": [ { "id": "x", "tick": 0, "item": "component", "quantity": 1000, "urgency": "High" } ] }""")]
    [TestCase("""{ "scenario": "default_vessel", "endTick": 10, "demands": [ { "id": "x", "tick": 0, "item": "component", "quantity": 1000, "priority": "Urgent" } ] }""")]
    [TestCase("""{ "scenario": "default_vessel", "endTick": 10, "demands": [ { "id": "x", "tick": 0, "item": "component", "quantity": 1000, "priority": "2" } ] }""")]
    public void AFractionalNumberOrAnUnknownField_IsRefused(string json)
    {
        var result = Parse(json);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors, Is.Not.Empty);
    }

    [Test]
    public void AScriptedHold_GoesThroughTheCommandSurface_AndCountsAsAnIntervention()
    {
        var script = Script(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "scripts", "situation-b-hold.json")));

        var result = Run(script);

        Assert.That(result.Commands.Select(c => (c.Command.Kind, c.Accepted)), Is.EqualTo(new[]
        {
            (ScriptedCommandKind.Hold, true),
            (ScriptedCommandKind.Release, true),
        }));
        Assert.That(result.Interventions, Is.EqualTo(script.Demands.Count + 2));
        Assert.That(ReplayReport.Format(result), Does.Contain("| 600 | hold | upgrade_components | — | accepted |"));
        Assert.That(
            result.FacilityTime.Single(f => f.Facility.Value == "factory_a").TicksByCategory[(int)UtilizationCategory.Held],
            Is.GreaterThan(0), "the hold never reached Factory Alpha");
    }

    /// <summary>
    /// A construction unit ordered at tick 0 and held at tick 180, once 9,000 of its 10,000 kg of
    /// metals have landed in Factory Alpha's buffer, and a second unit ordered beside it at tick 20.
    /// The held plan stays admitted and keeps its kit and its unit's output room, 733 permille, so
    /// the second unit's floors (653) do not fit and it waits for the release; and the metals
    /// standing there are more than the second unit's 8,000 kg kit, so its run is told they are
    /// held, not missing. The hold is stocked as the scheduling scripts are, because the opening's
    /// 6,200 kg pays for neither unit. Until the kilogram economy the hold came at tick 20, when a
    /// unit's metals were a few hundred and had all landed; at 50 kg a tick they now take 200.
    /// <para>
    /// These two tests ran on situation-b-hold.json with its release dropped, where the held
    /// component upgrade's cargo filled the buffer. Since the co-input room rules a held plan
    /// books no further than its floors and the construction runs are admitted ahead of it, so
    /// that script no longer blocks anything. A held plan's kit still keeps its room, which is
    /// what this stages.
    /// </para>
    /// </summary>
    private static ReplayScript HeldConstruction(long endTick) => Script($$"""
        {
          "scenario": "default_vessel",
          "endTick": {{endTick}},
          "stock": [ { "item": "matter_mix", "quantity": 100000000 }, { "item": "basic_metals", "quantity": 40000000 } ],
          "demands": [
            { "id": "build_factory_c", "tick": 0, "item": "factory_construction_unit", "quantity": 1000, "assemble": "factory_c" },
            { "id": "build_reactor_b", "tick": 20, "item": "matter_reactor_construction_unit", "quantity": 1000, "assemble": "reactor_b" }
          ],
          "commands": [ { "tick": 180, "command": "hold", "demand": "build_factory_c" } ]
        }
        """);

    [Test]
    public void AHeldPlansStock_IsNamedBehindTheRunsItBlocks()
    {
        // C0's finding, now reported by the run itself: the held plan's metals and its room stand
        // in Factory Alpha's buffer, and the other unit's run and feed say whose they are (K8).
        var result = Run(HeldConstruction(1500));

        var atFactory = result.Unfinished.Where(u => u.Executor.Value is "factory_a" or "factory_a_feed").ToList();
        Assert.That(
            atFactory.Where(u => u.Demand == "build_factory_c").Select(u => (u.Reason, u.Behind)),
            Has.All.EqualTo(((PostponeReason?)PostponeReason.SafetyLock, (string?)null)),
            "the held plan's own work stops for the hold, and names nobody");

        var blocked = atFactory.Where(u => u.Demand == "build_reactor_b").ToList();
        Assert.That(blocked.Select(u => (u.Executor.Value, u.Reason, u.Behind)), Is.EquivalentTo(new[]
        {
            ("factory_a_feed", (PostponeReason?)PostponeReason.DestinationFull, (string?)"build_factory_c"),
            ("factory_a", (PostponeReason?)PostponeReason.MaterialClaimed, (string?)"build_factory_c"),
        }));
    }

    [Test]
    public void ADemandStarvedForAnHour_RaisesAWaitingAlert_NamingTheDemandItWaitsBehind()
    {
        var result = Run(HeldConstruction(6000));

        Assert.That(
            result.WaitingAlerts.Select(a => (a.Demand, a.Behind, a.Reason, a.ClearedAtTick)),
            Is.EquivalentTo(new (string, string, PostponeReason?, long?)[]
            {
                ("build_reactor_b", "build_factory_c", PostponeReason.DestinationFull, null),
            }));
        Assert.That(ReplayReport.Format(result), Does.Contain("| build_reactor_b | build_factory_c | DestinationFull |"));
    }

    [Test]
    public void AStaleCommand_IsReportedRefused_AndCountsForNothing()
    {
        // The plan completes long before tick 900, so cancelling it is a command against a world
        // that moved on: the kernel answers, and the run goes on.
        var result = Run(Script("""
            {
              "scenario": "default_vessel",
              "endTick": 1000,
              "demands": [ { "id": "small", "tick": 0, "item": "component", "quantity": 1000 } ],
              "commands": [
                { "tick": 0, "command": "priority", "demand": "small", "priority": "High" },
                { "tick": 900, "command": "cancel", "demand": "small" }
              ]
            }
            """));

        Assert.That(result.Demands.Single().ReadyAtTick, Is.Not.Null, "fixture: the plan should finish first");
        Assert.That(result.Commands[0].Accepted, Is.True);
        Assert.That(result.Commands[1].Refusal, Does.Contain("No active plan"));
        Assert.That(result.Interventions, Is.EqualTo(2), "one demand and one accepted command");
        Assert.That(ReplayReport.Format(result), Does.Contain("| 900 | cancel | small | — | refused: "));
    }

    [Test]
    public void CommandErrors_AreCollected_AndEachKindTakesOnlyItsOwnFields()
    {
        var result = Parse("""
            {
              "scenario": "default_vessel",
              "endTick": 100,
              "demands": [ { "id": "a", "tick": 10, "item": "component", "quantity": 1000 } ],
              "commands": [
                { "tick": 5, "command": "hold", "demand": "a" },
                { "tick": 20, "command": "hold", "demand": "nobody" },
                { "tick": 20, "command": "pause", "demand": "a" },
                { "tick": 20, "command": "hold", "demand": "a", "quantity": 10 },
                { "tick": 20, "command": "amend", "demand": "a" },
                { "tick": 20, "command": "reassign", "demand": "a", "to": "a", "storage": "nowhere", "item": "component", "quantity": 5 },
                { "tick": 20, "command": "priority", "demand": "a", "priority": "Urgent" },
                { "tick": 20, "command": "move", "demand": "a", "schematic": "harden_blanks", "facility": "factory_b" },
                { "tick": 20, "command": "move", "demand": "a", "schematic": "press_components", "quantity": 5 },
                { "tick": 20, "command": "hold", "demand": "a", "facility": "factory_b" }
              ]
            }
            """);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors, Is.EqualTo(new[]
        {
            "commands[0].demand: demand 'a' is not committed until tick 10.",
            "commands[1].demand: no demand 'nobody' in this script.",
            "commands[2].command: 'pause' is not one of priority, hold, release, cancel, amend, relinquish, reassign, move.",
            "commands[3].quantity: the 'hold' command takes no quantity.",
            "commands[4].quantity: missing; the 'amend' command needs one.",
            "commands[5].storage: no storage 'nowhere' in scenario 'default_vessel'.",
            "commands[6].priority: 'Urgent' is not one of Low, Normal, High, Critical.",
            "commands[7].facility: 'factory_b' is a Factory, and 'harden_blanks' runs at a MatterReactor.",
            "commands[8].quantity: the 'move' command takes no quantity.",
            "commands[8].facility: missing; the 'move' command needs one.",
            "commands[9].facility: the 'hold' command takes no facility.",
        }));
    }

    [Test]
    public void AssignmentErrors_AreCollected_AndAFacilityThatCannotRunTheSchematicIsRefused()
    {
        var result = Parse("""
            {
              "scenario": "default_vessel",
              "endTick": 100,
              "demands": [
                { "id": "a", "tick": 0, "item": "bulkhead", "quantity": 250, "assign": [] },
                { "id": "b", "tick": 0, "item": "bulkhead", "quantity": 250, "assign": [
                  { "schematic": "temper_blanks", "facility": "reactor_b" },
                  { "schematic": "harden_blanks", "facility": "factory_b" },
                  { "schematic": "form_blanks", "facility": "nowhere" },
                  { "schematic": "form_blanks", "facility": "factory_a" },
                  { "facility": "factory_a" }
                ] }
              ]
            }
            """);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors, Is.EqualTo(new[]
        {
            "demands[0].assign: empty. A demand that assigns nothing leaves the field out.",
            "demands[1].assign[0].schematic: no schematic 'temper_blanks' in the catalog.",
            "demands[1].assign[1].facility: 'factory_b' is a Factory, and 'harden_blanks' runs at a MatterReactor.",
            "demands[1].assign[2].facility: no facility 'nowhere' in scenario 'default_vessel'.",
            "demands[1].assign[3].schematic: 'form_blanks' is assigned twice in one demand.",
            "demands[1].assign[4].schematic: missing.",
        }));
    }

    [Test]
    public void AnAssignmentToAnUnbuiltFacility_IsRefusedByApproval_AndCountsForNothing()
    {
        // Reactor Beta is a slot on a new campaign. The composer's picker would not offer it, and
        // approval refuses the draft that names it, so the choice changed nothing.
        var result = Run(Script("""
            {
              "scenario": "default_vessel",
              "endTick": 10,
              "demands": [ { "id": "b", "tick": 0, "item": "bulkhead", "quantity": 250, "destination": "dock_a_hold",
                             "assign": [ { "schematic": "harden_blanks", "facility": "reactor_b" } ] } ]
            }
            """));

        Assert.That(result.Demands.Single().CommittedAtTick, Is.Null);
        Assert.That(result.Demands.Single().RefusedIssues, Is.GreaterThan(0));
        Assert.That((result.Interventions, result.Assignments), Is.EqualTo((0, 0)));
        Assert.That(ReplayReport.Format(result), Does.Not.Contain("Facility assignments"));
    }

    [Test]
    public void AMoveCommand_PutsACommittedCampaignsModulesOnFactoryBeta_AndARefusedOneCountsForNothing()
    {
        // K6d. The campaign is committed while Factory Alpha is the only factory, so without the
        // move Factory Beta is built and never works. The move to Reactor Beta, an empty slot, is
        // refused with the kernel's sentence and changes nothing. Since the kilogram economy the
        // campaign is 40 frames for the main hold and the move is at tick 300, after Factory Beta is
        // built at 284 (move.json's notes say why).
        var script = Script(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "scripts", "move.json")));
        var moved = Run(script);
        var unmoved = Run(script with { Commands = Array.Empty<ScriptedCommand>() });

        long Working(ReplayResult r, string facility) =>
            r.FacilityTime.Single(f => f.Facility == new ExecutorId(facility)).TicksByCategory[(int)UtilizationCategory.Working];
        long Campaign(ReplayResult r) => r.Demands.Single(d => d.Demand.Id == "campaign_frames").Readiness!.Value;

        Assert.That(moved.Commands.Select(c => c.Refusal is null), Is.EqualTo(new[] { true, false }));
        Assert.That(moved.Commands[1].Refusal, Does.Contain("unbuilt"));
        Assert.That(moved.Interventions, Is.EqualTo(unmoved.Interventions + 1));
        Assert.That(Working(unmoved, "factory_b"), Is.Zero, "fixture: Beta had work without the move");
        Assert.That(Working(moved, "factory_b"), Is.GreaterThan(0));
        Assert.That(Campaign(moved), Is.LessThan(Campaign(unmoved)));
        Assert.That(moved.Demands.Single(d => d.Demand.Id == "campaign_frames").Delivered, Is.EqualTo(40_000));
    }

    [Test]
    public void AScriptsStock_ReplacesTheHoldsOpeningStock()
    {
        // The shipped hold opens with matter mix. A script that lists only hydrogen
        // starts with it at nothing, not at the vessel's amounts: the list replaces, it does
        // not add to what was there.
        var script = Script("""
            {
              "scenario": "default_vessel",
              "endTick": 2,
              "stock": [ { "item": "hydrogen", "quantity": 7000 } ],
              "demands": [
                { "id": "h", "tick": 0, "item": "hydrogen", "quantity": 1000 },
                { "id": "m", "tick": 0, "item": "matter_mix", "quantity": 1000 }
              ]
            }
            """);

        Assert.That(script.Stock, Is.EqualTo(new[] { new ItemAmount(new ItemId("hydrogen"), 7000) }));

        var result = Run(script);
        long Held(string item) => result.EndStock.Single(e => e.Item == new ItemId(item)).Amount;

        Assert.That(Held("hydrogen"), Is.EqualTo(7000));
        Assert.That(Held("matter_mix"), Is.Zero);
    }

    [Test]
    public void AScriptWithNoStock_RunsOnTheScenariosOwn()
    {
        var plain = Script("""
            {
              "scenario": "default_vessel",
              "endTick": 2,
              "demands": [ { "id": "m", "tick": 0, "item": "matter_mix", "quantity": 1000 } ]
            }
            """);

        Assert.That(plain.Stock, Is.Null);

        var scenario = Content.Scenarios.Single(s => s.Id == "default_vessel");
        var own = scenario.Storages.Single(s => s.Id == scenario.Hold).Initial
            .Single(a => a.Item == new ItemId("matter_mix")).Quantity;
        Assert.That(Run(plain).EndStock.Single().Amount, Is.EqualTo(own));
    }

    [TestCase("""{ "item": "no_such_item", "quantity": 1000 }""", "stock[0].item", "no item 'no_such_item'")]
    [TestCase("""{ "quantity": 1000 }""", "stock[0].item", "missing")]
    [TestCase("""{ "item": "hydrogen" }""", "stock[0].quantity", "positive")]
    [TestCase("""{ "item": "hydrogen", "quantity": 0 }""", "stock[0].quantity", "positive")]
    [TestCase("""{ "item": "hydrogen", "quantity": -5 }""", "stock[0].quantity", "positive")]
    [TestCase("""{ "item": "plate_blank", "quantity": 1000 }""", "stock[0].item", "plate_blank")]
    [TestCase("""{ "item": "extraction_bot", "quantity": 1000 }""", "stock[0].item", "extraction_bot")]
    [TestCase("""{ "item": "hydrogen", "quantity": 99999999000 }""", "stock[0]", "holds at most")]
    public void ABadStockEntry_IsReportedByPath(string entry, string path, string reason)
    {
        var result = Parse($$"""
            {
              "scenario": "default_vessel",
              "endTick": 2,
              "stock": [ {{entry}} ],
              "demands": []
            }
            """);

        Assert.That(result.Script, Is.Null);
        Assert.That(result.Errors, Has.Some.StartsWith(path).And.Contains(reason));
    }

    [Test]
    public void AnItemNamedTwiceInTheStock_IsReported_AndEveryBadEntryIsListed()
    {
        var result = Parse("""
            {
              "scenario": "default_vessel",
              "endTick": 2,
              "stock": [
                { "item": "hydrogen", "quantity": 1000 },
                { "item": "hydrogen", "quantity": 2000 },
                { "item": "no_such_item", "quantity": 1000 }
              ],
              "demands": []
            }
            """);

        Assert.That(result.Errors, Has.Some.StartsWith("stock[1].item").And.Contains("twice"));
        Assert.That(result.Errors, Has.Some.StartsWith("stock[2].item"), "errors are collected, not stopped at the first");
    }

    [Test]
    public void AnUnknownFieldInAStockEntry_IsRefused()
    {
        var result = Parse("""
            {
              "scenario": "default_vessel",
              "endTick": 2,
              "stock": [ { "item": "hydrogen", "quantity": 1000, "storage": "resource_storage" } ],
              "demands": []
            }
            """);

        Assert.That(result.Script, Is.Null);
        Assert.That(result.Errors, Is.Not.Empty);
    }
}
