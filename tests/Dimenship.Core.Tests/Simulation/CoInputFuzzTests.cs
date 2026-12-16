using Dimenship.Core.Planning.Draft;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// A seeded fuzz over the commands the shell offers a plan (fix round 2 of the co-input room work,
/// <c>docs/superpowers/specs/2026-12-16-co-input-room-design.md</c>): two or three orders of
/// bulkheads, modules and frames at random sizes up to ten units on the shipped vessel, then cancel,
/// amend up or down, hold and release, priority and move at random ticks. Every room rule holds on
/// every tick (<see cref="RoomWatch"/>), and every plan that is neither cancelled nor out of work
/// completes within a generous horizon.
/// <para>
/// Reviewers kept finding the waits this catches by hand: a cancel beside two orders (fix round 1),
/// an amend down and a cancel (fix round 2). The randomness is <see cref="Random"/>, seeded, in the
/// test only; the kernel never sees it, and a seed reproduces its run exactly. A seed that fails is
/// copied into <see cref="CoInputRoomTests"/> as a named test before it is fixed.
/// </para>
/// <para>
/// A plan left active with no unfinished task (an order the hold already covers, or an amend down to
/// what the hold holds) is not waited for: that plan never completing is a separate defect, logged for
/// the final review and out of this test's scope.
/// </para>
/// </summary>
[Category("Slow")]
public class CoInputFuzzTests
{
    /// <summary>Fixed seeds: as many as run in about a minute.</summary>
    private static IEnumerable<int> Seeds() => Enumerable.Range(1, 24);

    /// <summary>The tick no run may still be waiting at: several times the slowest single order.</summary>
    private const long Horizon = 60_000;

    private static readonly ItemId[] Goods =
    {
        new("bulkhead"),
        DefaultVessel.Module,
        DefaultVessel.RobotFrame,
    };

    [TestCaseSource(nameof(Seeds))]
    public void ShellCommandsAtRandom_KeepEveryRoomRule_AndEveryOrderLeftStandingCompletes(int seed)
    {
        var random = new Random(seed);
        var engine = Shipped.Engine();
        var log = new List<string>();

        var plans = new List<CommittedPlan>();
        var orders = random.Next(2, 4);
        for (var i = 0; i < orders; i++)
        {
            var goal = new ItemAmount(Goods[random.Next(Goods.Length)], Quantity(random));
            if (Order(engine, goal) is { } plan)
            {
                plans.Add(plan);
                log.Add($"order p{plan.Id} {goal}");
            }
        }

        // The commands, at random ticks inside the first stretch of the run; every hold gets its
        // release, or a held plan would wait by the player's own choice.
        var commands = new List<(long Tick, int Kind, int Plan, long Arg)>();
        var count = random.Next(1, 7);
        for (var i = 0; i < count; i++)
        {
            var tick = random.Next(1, 4_000);
            var kind = random.Next(5);
            var plan = random.Next(plans.Count);
            commands.Add((tick, kind, plan, random.Next(1, 1_000_000)));
            if (kind == 2)
            {
                commands.Add((tick + random.Next(50, 1_500), 5, plan, 0));
            }
        }

        commands.Sort((a, b) => a.Tick.CompareTo(b.Tick));
        var watch = new RoomWatch(engine);
        var broken = new List<string>(watch.AfterTick());
        var next = 0;

        while (engine.State.Clock.Tick < Horizon && broken.Count < 20
            && (next < commands.Count || plans.Any(p => Waiting(engine, p))))
        {
            while (next < commands.Count && commands[next].Tick <= engine.State.Clock.Tick)
            {
                var (_, kind, index, arg) = commands[next++];
                var plan = plans[index];
                var command = Command(engine, plan, kind, arg);
                if (command is null)
                {
                    continue;
                }

                var result = engine.Execute(command);
                log.Add($"tick {engine.State.Clock.Tick}: {command} -> {result.GetType().Name}");
            }

            engine.Advance(1);
            broken.AddRange(watch.AfterTick());
        }

        var stuck = plans.Where(p => Waiting(engine, p)).Select(p => $"p{p.Id} {p.Goal}").ToList();
        TestContext.Out.WriteLine($"seed {seed} at tick {engine.State.Clock.Tick}:\n  {string.Join("\n  ", log)}");
        Assert.That(broken, Is.Empty, $"seed {seed}: a room rule broke");
        Assert.That(stuck, Is.Empty, $"seed {seed}: still waiting at tick {Horizon}");
    }

    /// <summary>From a quarter of a unit to ten units, in quarters.</summary>
    private static long Quantity(Random random) => random.Next(1, 41) * 250L;

    /// <summary>An active plan with an unfinished task: one the run should still be waiting for.</summary>
    private static bool Waiting(SimulationEngine engine, CommittedPlan plan) =>
        plan.State == PlanState.Active
        && plan.SpawnedTasks.Any(id => engine.State.Tasks.Task(id) is { IsFinished: false });

    /// <summary>
    /// One of the shell's plan commands for a plan: 0 cancel, 1 amend, 2 hold, 3 priority, 4 move,
    /// 5 release. Null where the plan is no longer active, or has nothing a move could take.
    /// </summary>
    private static Command? Command(SimulationEngine engine, CommittedPlan plan, int kind, long arg)
    {
        if (plan.State != PlanState.Active)
        {
            return null;
        }

        switch (kind)
        {
            case 0:
                return new CancelPlan(plan.Id);
            case 1:
                return new AmendPlan(plan.Id, (arg % 40 + 1) * 250);
            case 2:
                return new HoldPlan(plan.Id);
            case 3:
                return new SetPlanPriority(plan.Id, (Priority)(arg % 4));
            case 4:
                var schematics = plan.SpawnedTasks
                    .Select(id => engine.State.Tasks.Task(id))
                    .Where(t => t is { IsFinished: false, IsProduce: true })
                    .Select(t => t!.Produce.Schematic)
                    .Distinct()
                    .ToList();
                var facilities = engine.State.Vessel.Facilities.Where(f => f.Built).ToList();
                if (schematics.Count == 0 || facilities.Count == 0)
                {
                    return null;
                }

                return new MoveWork(
                    plan.Id,
                    schematics[(int)(arg % schematics.Count)],
                    facilities[(int)(arg / 7 % facilities.Count)].Id);
            default:
                return new ReleasePlan(plan.Id);
        }
    }

    /// <summary>An order committed as the composer commits it, or null where the draft is refused.</summary>
    private static CommittedPlan? Order(SimulationEngine engine, ItemAmount goal)
    {
        var approval = PlanDraftEditor.Approve(PlanDraftEditor.Create(goal, engine), engine);
        if (approval is not PlanApprovalCommitted { Plan: var plan }
            || engine.Execute(new CommitPlan(plan)) is not CommandAccepted { Plan: { } id })
        {
            return null;
        }

        return engine.State.Plans.Plans.Single(p => p.Id == id);
    }
}
