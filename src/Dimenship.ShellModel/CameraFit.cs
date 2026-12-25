using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;

namespace Dimenship.ShellModel;

/// <summary>
/// Whether the evidence bot may be ordered yet (<c>docs/superpowers/specs/2026-12-17-evidence-drone-design.md</c>,
/// Decision 8): it arrives with a gripper in its tool socket, and until the player puts the camera there it has nothing
/// to film with.
/// <para>
/// <b>Robotics' ASSEMBLE is the one place that asks</b>, because it is the one way to a bot: MAKE HERE offers none
/// (<see cref="MakeTargets"/>) and no program may name one. Give a bot a second way in and it has to ask this too, or a
/// player refused at one button would find the other open.
/// </para>
/// <para>
/// It is the shell's rule and not the kernel's, because a fitting is not in the kernel: no save, order or trip knows
/// what a bot carries.
/// </para>
/// </summary>
public static class CameraFit
{
    /// <summary>The fitting that satisfies the rule, by its id in the loadout catalog.</summary>
    public const string Fitting = "high_res_evidence_camera";

    /// <summary>What the bot arrives with in the same socket.</summary>
    public const string Gripper = "precision_manipulator";

    /// <summary>The frame the evidence bot is ordered as: a rule about an order, which names an item, and not about what a bot is for.</summary>
    public static readonly ItemId Bot = new("surveyor");

    /// <summary>Whether <paramref name="item"/> may be ordered with <paramref name="tool"/> in the evidence bot's tool socket, null for an empty one. Anything but that bot always may.</summary>
    public static bool Allows(ItemId item, string? tool) => item != Bot || tool == Fitting;

    /// <summary>
    /// What the socket holds as a world is opened, since the fit is kept for the session and never saved: the camera if
    /// an evidence bot is anywhere in it or being made, and the gripper if not. A player back from a save with the bot in the
    /// hangar has fitted it once, and asking again would say that bot has no camera.
    /// <para>
    /// A trip counts whatever its phase, so a bot is found in the tick between its craft landing and the hangar taking it.
    /// </para>
    /// </summary>
    public static string OpensWith(WorldSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var known = snapshot.Storages.Any(s => s.Items.Any(i => i.Id == Bot && i.Amount > 0))
            || snapshot.Missions.Any(m => m.Manifest.Any(a => a.Item == Bot))
            || snapshot.Orders.Any(o => o.State == OrderState.Active && o.Goal.Item == Bot)
            || snapshot.Executors.Any(e => e.RunOutput?.Item == Bot)
            || snapshot.Transports.Any(t => t.Cargo.Any(c => c.Id == Bot && c.Amount > 0));
        return known ? Fitting : Gripper;
    }
}

/// <summary>
/// What is in the evidence bot's tool socket, by fitting id, null for nothing: what <see cref="CameraFit.Allows"/> is
/// asked with. Parked because Robotics is freed on every view change and the demo asks the same question. It is parked as
/// a world opens and not when first read, because <see cref="CameraFit.OpensWith"/> is about the world as it opened: read
/// after a bot was ordered, it would say the camera had been fitted.
/// </summary>
public sealed class EvidenceSocket(string? tool) : IParked
{
    public static ParkedLifetime Lifetime => ParkedLifetime.World;

    public string? Tool { get; } = tool;
}
