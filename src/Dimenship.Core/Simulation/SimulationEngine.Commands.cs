using Dimenship.Core.Content;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

public sealed partial class SimulationEngine
{
    /// <summary>
    /// The one door through which anything outside the kernel changes the world, other than
    /// <see cref="Advance"/> (C0). Dispatches to the command's method and reports what became of it.
    /// <para>
    /// An <see cref="ArgumentException"/> is the kernel saying the command makes no sense against
    /// this world, and becomes a <see cref="CommandRefused"/>: a controller acting on a stale world,
    /// or a player cancelling a plan that finished a tick ago, is ordinary and must not fault the
    /// game. That is honest only because every command checks before it changes anything, so a
    /// refused command left the world as it found it. Any other exception is a broken invariant,
    /// not a refusal, and propagates as it does from <see cref="Advance"/>.
    /// </para>
    /// <para>
    /// An accepted command always leaves a fresh snapshot (R7), with every room read as it then is
    /// (<see cref="AfterCommand"/>, Task 12, D). Each command method rebuilds its
    /// own, because the kernel suite calls them directly and reads the snapshot straight after,
    /// and this rebuilds only when the method did not, so a command is never built twice. No
    /// method relies on it today; it is the net for a new one that forgets, as hand-queueing a task
    /// once did, which left the task off the snapshot until the next tick. A refusal changed
    /// nothing, so it keeps the snapshot it had, and the shell's reference test reads it as no change.
    /// </para>
    /// <para>
    /// The command methods are internal, so outside the kernel this is the only way in (issue #65, item 2).
    /// Public, they were a second door: a caller that used one directly got an <see cref="ArgumentException"/>
    /// where it should have had a <see cref="CommandRefused"/>, and skipped the snapshot net above. The shell,
    /// the replay and the shell models already sent commands, so closing it changed no behaviour. The kernel
    /// suite still calls them directly (<c>InternalsVisibleTo</c>), to assert the refusal a command would wrap.
    /// </para>
    /// </summary>
    public CommandResult Execute(Command command)
    {
        try
        {
            var before = Snapshot;
            var result = Dispatch(command);
            if (result is CommandAccepted && ReferenceEquals(Snapshot, before))
            {
                Snapshot = AfterCommand();
            }

            return result;
        }
        catch (ArgumentException refusal)
        {
            return new CommandRefused(command, refusal.Message);
        }
    }

    private CommandResult Dispatch(Command command)
    {
        CommandAccepted Done() => new(command, Array.Empty<TaskId>());

        switch (command)
        {
            case LaunchExpedition launch:
                Launch(launch.Dock, launch.Site, launch.Bots, launch.Bays);
                return Done();

            case SetBotProgram kept:
                SetBotProgram(kept.Bot, kept.Program);
                return Done();

            case RenameBot renamed:
                RenameBot(renamed.Bot, renamed.Name);
                return Done();

            case SetNewBotProgram set:
                SetNewBotProgram(set.Purpose, set.Program);
                return Done();

            case CancelExpedition cancel:
                CancelExpedition(cancel.Mission);
                return Done();

            case RecordStoryFlag record:
                RecordStoryFlag(record.Flag);
                return Done();

            case PrepareSpace prepare:
                PrepareSpace(prepare.Facility);
                return Done();

            case PlaceOrder place:
            {
                var order = PlaceOrder(place.Plan);
                return new CommandAccepted(command, order.Jobs, order.Id);
            }

            case RankOrder rank:
                RankOrder(rank.Order, rank.Place);
                return new CommandAccepted(command, Array.Empty<TaskId>(), rank.Order);

            case SetRoomProgram set:
                SetRoomProgram(set.Room, set.Program);
                return Done();

            case AddProgram add:
                return new CommandAccepted(command, Array.Empty<TaskId>()) { Program = AddProgram(add.For, add.Name, add.Rules) };

            case CloneProgram clone:
                return new CommandAccepted(command, Array.Empty<TaskId>()) { Program = CloneProgram(clone.Source, clone.Target) };

            case ChangeProgram change:
                ChangeProgram(change.Program, change.Rules);
                return Done();

            case RenameProgram rename:
                RenameProgram(rename.Program, rename.Name);
                return Done();

            case DeleteProgram delete:
                DeleteProgram(delete.Program);
                return Done();

            case HoldOrder hold:
                HoldOrder(hold.Order);
                return new CommandAccepted(command, Array.Empty<TaskId>(), hold.Order);

            case ReleaseOrder release:
                ReleaseOrder(release.Order);
                return new CommandAccepted(command, Array.Empty<TaskId>(), release.Order);

            case CancelOrder cancel:
                CancelOrder(cancel.Order);
                return new CommandAccepted(command, Array.Empty<TaskId>(), cancel.Order);

            case EjectStock eject:
                EjectStock(eject.Item, eject.Quantity);
                return Done();

            case UnloadPad unload:
                UnloadPad(unload.Pad);
                return Done();

            case Simulation.OpenSimulation:
                OpenSimulation();
                return Done();

            case Simulation.CloseSimulation:
                CloseSimulation();
                return Done();

            case Simulation.StartScan:
                StartScan();
                return Done();

            default:
                throw new ArgumentException($"Unknown command '{command.GetType().Name}'.", nameof(command));
        }
    }

    /// <summary>
    /// Records a story flag (<see cref="Simulation.RecordStoryFlag"/>): checks it, adds it to
    /// <see cref="WorldState.StoryFlags"/>, emits <see cref="EventCode.StoryFlagRecorded"/> and
    /// rebuilds the snapshot. Public, like the other command methods, for the kernel suite.
    /// <para>
    /// Every check runs before the first write, so a refusal leaves the world and its snapshot as
    /// they were. A flag must be one something waits for (<see cref="StoryLock.IsWaitedFor"/>), read
    /// off the catalog and not off <see cref="WorldState.StoryLocks"/>: a flag nothing waits for
    /// would be saved, then reported as drift on the next load, and a load that refuses a save the
    /// game just wrote is a campaign lost. An id outside the catalog's pattern can be waited for by nothing, and
    /// is refused in the same words before the catalog is searched, so a null or empty flag is an
    /// answer and not a fault.
    /// </para>
    /// </summary>
    internal void RecordStoryFlag(string flag)
    {
        if (flag is null
            || !System.Text.RegularExpressions.Regex.IsMatch(flag, ContentCatalog.IdPattern)
            || !StoryLock.IsWaitedFor(flag, Catalog))
        {
            throw new ArgumentException($"No site or scan waits for '{flag}'.");
        }

        if (State.StoryFlags.Contains(flag))
        {
            throw new ArgumentException($"'{flag}' is already recorded.");
        }

        State.StoryFlags.Add(flag);
        Emit(EventCategory.Planning, EventCode.StoryFlagRecorded, flag, SimEvent.NoData);
        Snapshot = AfterCommand();
    }
}
