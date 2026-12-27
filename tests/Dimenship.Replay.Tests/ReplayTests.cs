using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.Replay.Tests;

/// <summary>
/// The replay harness (scheduling plan, M2), playing by orders since the room programs (plan, Task 9).
/// Every later scheduling ticket reports its effect as a harness number against a baseline, so the
/// first thing pinned here is that one script on one content tree gives one report.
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
        Assert.That(late.PlacedAtTick, Is.EqualTo(0));
        Assert.That(late.ReadyAtTick, Is.Null);
        Assert.That(late.Delivered, Is.EqualTo(0));
        Assert.That(ReplayReport.Format(result), Does.Contain("| late | component | 4000 | 0 | 0 | not ready |"));
        Assert.That(
            result.Unfinished.Where(u => u.Demand == "late"), Is.Not.Empty,
            "a demand that is not ready must say which of its jobs are still open");
    }

    [Test]
    public void AReadyDemand_LeavesNoUnfinishedWork()
    {
        Assert.That(Run(Smoke()).Unfinished, Is.Empty);
    }

    [Test]
    public void AScriptsRoomSetting_ReachesEveryRoom_AndIsNoIntervention()
    {
        // The vessel the script measures, like its stock: batch 5 is a different vessel, not a
        // player's decision, so comparing batch 1 with batch 5 compares like with like.
        var result = Run(Script("""
            {
              "scenario": "default_vessel",
              "endTick": 2,
              "program": "full_load",
              "batch": 5,
              "demands": [ { "id": "c", "tick": 0, "item": "component", "quantity": 1000 } ]
            }
            """));

        Assert.That(result.Interventions, Is.EqualTo(1), "the demand alone");
        Assert.That(ReplayReport.Format(result), Does.Contain("- Every room: program full_load where it runs, queued work 5 full runs at a time in a factory"));
    }

    [Test]
    public void AScriptsBatch_IsHowMuchOrderedWorkAFactoryTakesAtATime()
    {
        long Ready(int batch) => Run(Script($$"""
            {
              "scenario": "default_vessel",
              "endTick": 2000,
              "batch": {{batch}},
              "stock": [ { "item": "basic_metals", "quantity": 40000000 } ],
              "demands": [ { "id": "c", "tick": 0, "item": "component", "quantity": 160000 } ]
            }
            """)).Demands.Single().ReadyAtTick!.Value;

        Assert.That(Ready(5), Is.LessThan(Ready(1)), "five loads at once are waited for twice, and one at a time ten times");
    }

    [TestCase("""{ "scenario": "default_vessel", "endTick": 2, "batch": 0, "demands": [] }""", "batch: a batch is 1 to 99 full runs, not 0.")]
    [TestCase("""{ "scenario": "default_vessel", "endTick": 2, "batch": 100, "demands": [] }""", "batch: a batch is 1 to 99 full runs, not 100.")]
    [TestCase("""{ "scenario": "default_vessel", "endTick": 2, "program": "fastest", "demands": [] }""", "program: no program 'fastest' in the catalog.")]
    public void ARoomSettingTheVesselCannotRun_IsAParseError(string json, string error)
    {
        Assert.That(Parse(json).Errors, Is.EqualTo(new[] { error }));
    }

    /// <summary>
    /// One demand, for a Frame, on one factory: nothing but its program makes the Modules and Components the Frame
    /// takes (tasks book their material spec, Decisions 1 and 6).
    /// </summary>
    private static string OneFrame(string programs) => $$"""
        {
          "scenario": "default_vessel",
          "endTick": 3000,
          {{programs}}
          "stock": [ { "item": "matter_mix", "quantity": 100000000 }, { "item": "basic_metals", "quantity": 40000000 } ],
          "demands": [ { "id": "frame", "tick": 0, "item": "robot_frame", "quantity": 1000 } ]
        }
        """;

    [TestCase("makes_its_parts")]
    [TestCase("answers_needs")]
    public void AScriptMaySetAFacilityOnAProgramTheToolHolds_AndTheFrameIsMadeFromItsParts(string program)
    {
        var result = Run(Script(OneFrame($$"""
            "programs": { "factory_a": "{{program}}" },
            """)));

        Assert.That(result.Demands.Single().ReadyAtTick, Is.Not.Null, ReplayReport.Format(result));
        Assert.That(result.Interventions, Is.EqualTo(1), "the vessel measured, like its stock, and no decision of a player's");
        Assert.That(ReplayReport.Format(result), Does.Contain($"- Programs: factory_a {program}\n"));
    }

    /// <summary>And without one it stops, which is what the two are for.</summary>
    [Test]
    public void OnTheVesselsOwnPrograms_TheSameFrameWaitsForModulesNobodyIsMaking()
    {
        var result = Run(Script(OneFrame("")));

        Assert.That(result.Demands.Single().ReadyAtTick, Is.Null);
        Assert.That(result.Unfinished.Select(u => u.State), Has.Some.EqualTo("MissingMaterial: module 4000, nobody is making it"));
        Assert.That(ReplayReport.Format(result), Does.Not.Contain("- Programs:"));
    }

    [Test]
    public void AProgramOfTheCatalogs_IsSetByItsId_AndTheScriptsBatchReachesIt()
    {
        var result = Run(Script("""
            {
              "scenario": "default_vessel",
              "endTick": 2000,
              "batch": 2,
              "programs": { "factory_a": "full_load" },
              "stock": [ { "item": "basic_metals", "quantity": 40000000 } ],
              "demands": [ { "id": "c", "tick": 0, "item": "component", "quantity": 160000 } ]
            }
            """));

        Assert.That(result.Demands.Single().ReadyAtTick, Is.Not.Null);
    }

    [TestCase("""{ "factory_a": "fastest" }""", "programs.factory_a: no program 'fastest' in the catalog, and it is none of makes_its_parts, answers_needs.")]
    [TestCase("""{ "factory_z": "basic" }""", "programs.factory_z: no facility 'factory_z' in scenario 'default_vessel'.")]
    [TestCase("""{ "reactor_a": "makes_its_parts" }""", "programs.reactor_a: 'makes_its_parts' is for a Factory, and 'reactor_a' is a MatterReactor.")]
    [TestCase("""{ "extractor_01": "basic_reactor" }""", "programs.extractor_01: 'extractor_01' runs no program.")]
    [TestCase("""{ "factory_a": null }""", "programs.factory_a: missing.")]
    public void AProgramAFacilityCannotRun_IsReportedByPath(string programs, string error)
    {
        var result = Parse($$"""{ "scenario": "default_vessel", "endTick": 2, "programs": {{programs}}, "demands": [] }""");

        Assert.That(result.Errors, Is.EqualTo(new[] { error }));
    }

    /// <summary>
    /// The two programs the tool holds are the kernel tests' own, line for line: the design's text for the first, and the
    /// same with what the others lack for the second. They are held twice because a tool cannot take a test's.
    /// </summary>
    [Test]
    public void TheProgramsTheToolHolds_ReadAsTheDesignWritesThem()
    {
        string[] Text(string name) => RuleText.Lines(ScriptPrograms.Named(name)!, Catalog).Select(l => l.Text.TrimStart()).ToArray();

        Assert.That(Text("makes_its_parts"), Is.EqualTo(new[]
        {
            "QUEUE",
            "if this has no job",
            "if this has queued work",
            "job = next queued work, 1 full run",
            "MODULES",
            "if job lacks material",
            "if need Robot Modules > 0",
            "job = Robot Modules, min(need, 5 full runs)",
            "COMPONENTS",
            "if job lacks material",
            "if need Components > 0",
            "job = Components, min(need, 5 full runs)",
            "LOAD FOR IT",
            "if job needs material",
            "load what job needs",
        }));
        Assert.That(Text("answers_needs"), Is.EqualTo(new[]
        {
            "QUEUE",
            "if this has no job",
            "if this has queued work",
            "job = next queued work, 1 full run",
            "MODULES",
            "if job lacks material",
            "if need Robot Modules > 0",
            "job = Robot Modules, min(need, 5 full runs)",
            "if this has no job",
            "if need Robot Modules > 0",
            "job = Robot Modules, min(need, 5 full runs)",
            "COMPONENTS",
            "if job lacks material",
            "if need Components > 0",
            "job = Components, min(need, 5 full runs)",
            "if this has no job",
            "if need Components > 0",
            "job = Components, min(need, 5 full runs)",
            "LOAD FOR IT",
            "if job needs material",
            "load what job needs",
        }));
    }

    [TestCase("smoke.json")]
    [TestCase("situation-a.json")]
    [TestCase("situation-b.json")]
    [TestCase("situation-b-alone.json")]
    [TestCase("situation-b-contested.json")]
    [TestCase("situation-b-hold.json")]
    [TestCase("e1-a-sustained.json")]
    [TestCase("e1-b-urgent.json")]
    [TestCase("e1-b-alone.json")]
    [TestCase("e1-c-held-out.json")]
    public void EveryShippedScript_StillParsesAgainstTheShippedContent(string file)
    {
        // A content rename would otherwise surface as a baseline nobody can rerun.
        var result = Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "scripts", file)));

        Assert.That(result.Errors, Is.Empty);
    }

    [Test]
    public void AConstructionDemand_DeliversIntoTheSlot_AndTheSlotBuilds()
    {
        // BUILD sends the unit to the slot's own buffer. Without that the unit lands in the hold, the
        // order still reads complete, and the facility never builds — which is
        // exactly the silent difference between a harness and the game this test exists to stop.
        // The hold is stocked, because the opening's 6,200 kg of metal does not pay for a 10,000 kg unit.
        var result = Run(Script("""
            {
              "scenario": "default_vessel",
              "readyHull": true,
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

    /// <summary>
    /// A changeover lasts the room's whole switch-over time, once per change of recipe (room programs
    /// spec, Decision 2), and the report counts and times it by that rule. The test once held
    /// <c>Changeovers.Ticks</c> to the switching column of the facility's time, which is the same array
    /// read twice and could not fail (Task 12, F). The smoke script holds and cancels nothing, so no
    /// changeover is taken over or given up, and it runs long past its last one.
    /// </summary>
    [Test]
    public void EveryChangeover_LastsTheRoomsWholeSwitchOverTime()
    {
        var result = Run(Smoke());
        var scenario = Content.Scenarios.Single(s => s.Id == Smoke().Scenario);

        Assert.That(result.Changeovers.Any(c => c.Count > 0), Is.True, "fixture: nothing changed over");
        foreach (var changeover in result.Changeovers)
        {
            var archetype = scenario.Facilities.Single(f => f.Id == changeover.Facility).Archetype;
            var whole = Catalog.Facility(archetype)!.SwitchOverTicks;
            Assert.That(changeover.Ticks, Is.EqualTo(changeover.Count * whole), changeover.Facility.Value);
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
            (ScriptedCommandKind.Rank, true),
            (ScriptedCommandKind.Hold, true),
            (ScriptedCommandKind.Release, true),
        }));
        Assert.That(result.Interventions, Is.EqualTo(script.Demands.Count + 3));
        var report = ReplayReport.Format(result);
        Assert.That(report, Does.Contain("| 600 | rank | expedition_frames | to place 0 | accepted |"));
        Assert.That(report, Does.Contain("| 600 | hold | upgrade_components | — | accepted |"));
    }

    [Test]
    public void EveryScriptCommand_GoesThroughTheKernel_AndARefusalCountsForNothing()
    {
        // One of each kind accepted, then the same kind again where the kernel refuses it with its
        // own sentence. A refusal changes nothing, so the interventions are the two demands and the
        // six accepted commands.
        var result = Run(Script("""
            {
              "scenario": "default_vessel",
              "endTick": 2000,
              "stock": [ { "item": "matter_mix", "quantity": 100000000 }, { "item": "basic_metals", "quantity": 40000000 } ],
              "demands": [
                { "id": "first", "tick": 0, "item": "component", "quantity": 320000 },
                { "id": "second", "tick": 0, "item": "component", "quantity": 16000 }
              ],
              "commands": [
                { "tick": 0, "command": "program", "facility": "factory_a", "program": "full_load" },
                { "tick": 0, "command": "program", "facility": "factory_a", "program": "basic_reactor" },
                { "tick": 1, "command": "rank", "demand": "second", "place": 0 },
                { "tick": 1, "command": "rank", "demand": "second", "place": 7 },
                { "tick": 2, "command": "hold", "demand": "first" },
                { "tick": 3, "command": "hold", "demand": "first" },
                { "tick": 4, "command": "release", "demand": "first" },
                { "tick": 5, "command": "release", "demand": "first" },
                { "tick": 6, "command": "eject", "item": "matter_mix", "quantity": 1000000 },
                { "tick": 6, "command": "eject", "item": "robot_frame", "quantity": 1000 },
                { "tick": 7, "command": "cancel", "demand": "first" },
                { "tick": 8, "command": "cancel", "demand": "first" }
              ]
            }
            """));

        Assert.That(result.Commands.Select(c => (c.Command.Kind, c.Accepted)), Is.EqualTo(new[]
        {
            (ScriptedCommandKind.Program, true), (ScriptedCommandKind.Program, false),
            (ScriptedCommandKind.Rank, true), (ScriptedCommandKind.Rank, false),
            (ScriptedCommandKind.Hold, true), (ScriptedCommandKind.Hold, false),
            (ScriptedCommandKind.Release, true), (ScriptedCommandKind.Release, false),
            (ScriptedCommandKind.Eject, true), (ScriptedCommandKind.Eject, false),
            (ScriptedCommandKind.Cancel, true), (ScriptedCommandKind.Cancel, false),
        }), string.Join("\n", result.Commands.Select(c => $"{c.Command.Kind}: {c.Refusal}")));
        Assert.That(result.Commands.Where(c => !c.Accepted).Select(c => c.Refusal), Has.All.Not.Empty);
        Assert.That(result.Interventions, Is.EqualTo(2 + 6));
        Assert.That(result.Demands.Single(d => d.Demand.Id == "first").ReadyAtTick, Is.Null, "cancelled");
        Assert.That(result.Demands.Single(d => d.Demand.Id == "second").ReadyAtTick, Is.Not.Null, "made");
        var report = ReplayReport.Format(result);
        Assert.That(report, Does.Contain("| 0 | program | — | factory_a: full_load | accepted |"));
        Assert.That(report, Does.Contain("| 6 | eject | — | 1000000 matter_mix | accepted |"));
        Assert.That(report, Does.Contain("| 8 | cancel | first | — | refused: "));
    }

    [TestCase("priority")]
    [TestCase("amend")]
    [TestCase("move")]
    [TestCase("relinquish")]
    [TestCase("reassign")]
    public void ARemovedCommand_IsAParseError(string removed)
    {
        // Priority levels, amending, moving work and handing stock between plans went with the old
        // plans (room programs spec, "What goes away"); a script that names one is told what is left.
        var result = Parse($$"""
            {
              "scenario": "default_vessel",
              "endTick": 100,
              "demands": [ { "id": "a", "tick": 0, "item": "component", "quantity": 1000 } ],
              "commands": [ { "tick": 1, "command": "{{removed}}", "demand": "a" } ]
            }
            """);

        Assert.That(result.Errors, Is.EqualTo(new[]
        {
            $"commands[0].command: '{removed}' is not one of hold, release, cancel, rank, eject, program.",
        }));
    }

    [Test]
    public void AHeldOrder_IsReportedHeld_InTheUnfinishedWork_AndInTheRoomsTime()
    {
        var result = Run(Script("""
            {
              "scenario": "default_vessel",
              "endTick": 400,
              "stock": [ { "item": "matter_mix", "quantity": 100000000 }, { "item": "basic_metals", "quantity": 40000000 } ],
              "demands": [ { "id": "held", "tick": 0, "item": "component", "quantity": 320000 } ],
              "commands": [ { "tick": 10, "command": "hold", "demand": "held" } ]
            }
            """));

        Assert.That(result.Demands.Single().ReadyAtTick, Is.Null, "fixture: the hold kept it from finishing");
        Assert.That(result.Unfinished.Where(u => u.Demand == "held").Select(u => u.State), Is.Not.Empty.And.All.EqualTo("held"));
        Assert.That(
            result.FacilityTime.Single(f => f.Facility.Value == "factory_a").TicksByCategory[(int)UtilizationCategory.Held],
            Is.GreaterThan(0), "the hold reached Factory Alpha's time");
    }

    [Test]
    public void AStaleCommand_IsReportedRefused_AndCountsForNothing()
    {
        // The order completes long before tick 900, so cancelling it is a command against a world
        // that moved on: the kernel answers, and the run goes on.
        var result = Run(Script("""
            {
              "scenario": "default_vessel",
              "endTick": 1000,
              "demands": [ { "id": "small", "tick": 0, "item": "component", "quantity": 1000 } ],
              "commands": [
                { "tick": 0, "command": "rank", "demand": "small", "place": 0 },
                { "tick": 900, "command": "cancel", "demand": "small" }
              ]
            }
            """));

        Assert.That(result.Demands.Single().ReadyAtTick, Is.Not.Null, "fixture: the order should finish first");
        Assert.That(result.Commands[0].Accepted, Is.True);
        Assert.That(result.Commands[1].Refusal, Is.Not.Empty);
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
                { "tick": 20, "command": "rank", "demand": "a" },
                { "tick": 20, "command": "eject", "item": "unobtainium", "quantity": 5 },
                { "tick": 20, "command": "eject", "demand": "a", "item": "component", "quantity": 5 },
                { "tick": 20, "command": "program", "facility": "nowhere", "program": "basic" },
                { "tick": 20, "command": "program", "facility": "factory_a", "program": "fastest" },
                { "tick": 20, "command": "cancel" }
              ]
            }
            """);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors, Is.EqualTo(new[]
        {
            "commands[0].demand: demand 'a' is not placed until tick 10.",
            "commands[1].demand: no demand 'nobody' in this script.",
            "commands[2].command: 'pause' is not one of hold, release, cancel, rank, eject, program.",
            "commands[3].quantity: the 'hold' command takes no quantity.",
            "commands[4].place: missing; the 'rank' command needs one.",
            "commands[5].item: no item 'unobtainium' in the catalog.",
            "commands[6].demand: the 'eject' command takes no demand.",
            "commands[7].facility: no facility 'nowhere' in scenario 'default_vessel'.",
            "commands[8].program: no program 'fastest' in the catalog.",
            "commands[9].demand: missing; the 'cancel' command needs one.",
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
                  { "schematic": "temper_plates", "facility": "reactor_b" },
                  { "schematic": "separate_basic", "facility": "factory_b" },
                  { "schematic": "press_components", "facility": "nowhere" },
                  { "schematic": "press_components", "facility": "factory_a" },
                  { "facility": "factory_a" }
                ] }
              ]
            }
            """);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors, Is.EqualTo(new[]
        {
            "demands[0].assign: empty. A demand that assigns nothing leaves the field out.",
            "demands[1].assign[0].schematic: no schematic 'temper_plates' in the catalog.",
            "demands[1].assign[1].facility: 'factory_b' is a Factory, and 'separate_basic' runs at a MatterReactor.",
            "demands[1].assign[2].facility: no facility 'nowhere' in scenario 'default_vessel'.",
            "demands[1].assign[3].schematic: 'press_components' is assigned twice in one demand.",
            "demands[1].assign[4].schematic: missing.",
        }));
    }

    /// <summary>
    /// A demand for a bot names a frame and a purpose, and is ordered as ASSEMBLE orders it: the purpose's basic set on that
    /// frame, sent to the hangar.
    /// </summary>
    [Test]
    public void AScript_OrdersABotByFrameAndPurpose()
    {
        var script = Script("""
            {
              "scenario": "default_vessel",
              "endTick": 600,
              "stock": [ { "item": "basic_metals", "quantity": 1000000 } ],
              "demands": [ { "id": "miner", "tick": 5, "bot": { "frame": "hauler", "purpose": "mining" } } ]
            }
            """);

        var asked = script.Demands.Single();
        Assert.That(asked.Goal, Is.EqualTo(new ItemAmount(new ItemId("hauler"), 1_000)));
        Assert.That(asked.Design, Is.EqualTo(
            new BotDesign(Catalog.Purpose(new PurposeId("mining"))!.BasicSet(new ItemId("hauler"))!, null)));

        var made = Run(script).Demands.Single();
        Assert.That((made.Refusal, made.PlacedAtTick, made.Delivered), Is.EqualTo(((string?)null, (long?)5, 1_000L)));

        var early = Run(script with { EndTick = 10 });
        Assert.That(early.Unfinished.Select(u => u.Work), Has.Some.Contains("hauler to hangar"), "it is on its way to the hangar and to no storage");
    }

    /// <summary>A purpose need not have a set for every frame, and what the script asks for could then not be built.</summary>
    [Test]
    public void AScript_NamingAFrameWithNoSetForThePurpose_IsRefusedAtItsPath()
    {
        var hauler = new ItemId("hauler");
        var catalog = Catalog with
        {
            Purposes = Catalog.Purposes
                .Select(p => p.Id == new PurposeId("evidence") ? p with { BasicSets = p.BasicSets.Where(s => s.Frame != hauler).ToList() } : p)
                .ToList(),
        };

        var result = ReplayScript.Parse(OneBot("""{ "frame": "hauler", "purpose": "evidence" }"""), catalog, Content.Scenarios);

        Assert.That(result.Script, Is.Null);
        Assert.That(result.Errors, Is.EqualTo(new[] { "demands[0].bot.frame: 'evidence' has no basic set for 'hauler'." }));
    }

    [TestCase("""{ "purpose": "mining" }""", "demands[0].bot.frame: missing.")]
    [TestCase("""{ "frame": "hauler" }""", "demands[0].bot.purpose: missing.")]
    [TestCase("""{ "frame": "component", "purpose": "mining" }""", "demands[0].bot.frame: no frame 'component' in the catalog.")]
    [TestCase("""{ "frame": "hauler", "purpose": "salvage" }""", "demands[0].bot.purpose: no purpose 'salvage' in the catalog.")]
    public void ABotAScriptCannotName_IsReportedByPath(string bot, string error) =>
        Assert.That(Parse(OneBot(bot)).Errors, Is.EqualTo(new[] { error }));

    /// <summary>A bot is one, it goes to the hangar, and its frame says what it is, so none of these could be obeyed.</summary>
    [Test]
    public void ABotsDemand_TakesNoOtherWordOnWhatIsMade_OrWhereItGoes()
    {
        var result = Parse("""
            {
              "scenario": "default_vessel",
              "endTick": 10,
              "demands": [ {
                "id": "miner", "tick": 0, "bot": { "frame": "hauler", "purpose": "mining" },
                "item": "hauler", "quantity": 1000, "destination": "hangar", "assemble": "dock_a",
                "assign": [ { "schematic": "press_components", "facility": "factory_a" } ]
              } ]
            }
            """);

        Assert.That(result.Errors, Is.EqualTo(new[] { "item", "quantity", "destination", "assemble", "assign" }
            .Select(field => $"demands[0].{field}: a demand for a bot takes no {field}.")));
    }

    /// <summary>Replenishment keeps goods in the main storage, where no bot is kept: it would order the bot again for good.</summary>
    [Test]
    public void Replenishment_DoesNotStockABotAScriptOrdered()
    {
        var script = Script(OneBot("""{ "frame": "hauler", "purpose": "mining" }"""));

        var result = Replay.Run(Catalog, Content.Scenarios.Single(s => s.Id == script.Scenario), script, Policies.Create("replenishment"));

        Assert.That(result.ControllerOrders, Is.Empty);
    }

    private static string OneBot(string bot) =>
        $$"""{ "scenario": "default_vessel", "endTick": 200, "demands": [ { "id": "bot", "tick": 0, "bot": {{bot}} } ] }""";

    [Test]
    public void AnAssignmentToAnUnbuiltFacility_IsRefusedByPlanning_AndCountsForNothing()
    {
        // Factory Beta is a slot on a new campaign. The picker would not offer it, and planning
        // refuses the order that names it, so the choice changed nothing.
        var result = Run(Script("""
            {
              "scenario": "default_vessel",
              "endTick": 10,
              "demands": [ { "id": "b", "tick": 0, "item": "bulkhead", "quantity": 250, "destination": "dock_a_hold",
                             "assign": [ { "schematic": "press_components", "facility": "factory_b" } ] } ]
            }
            """));

        Assert.That(result.Demands.Single().PlacedAtTick, Is.Null);
        Assert.That(result.Demands.Single().Refusal, Is.Not.Empty);
        Assert.That((result.Interventions, result.Assignments), Is.EqualTo((0, 0)));
        Assert.That(ReplayReport.Format(result), Does.Contain("| refused: "));
        Assert.That(ReplayReport.Format(result), Does.Not.Contain("Room picks"));
    }

    [Test]
    public void AScriptsStock_ReplacesTheHoldsOpeningStock()
    {
        // The shipped hold opens with matter mix. A script that lists only void dust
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
    [TestCase("""{ "item": "hauler", "quantity": 1000 }""", "stock[0].item", "hauler")]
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
