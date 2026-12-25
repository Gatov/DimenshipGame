using System.Collections.Generic;
using Dimenship.ShellModel;

namespace Dimenship.Ui;

/// <summary>
/// The templates the mock opens with. Between them they put every state the composer can show on
/// screen before the player has touched anything: a complete template, one that draws more than it
/// supplies, and one with an empty socket.
/// <para>
/// The first two are the demo's bots, and unlike the rest they are <b>recipe-bound</b>: locked, with
/// a cost read from the factory recipe that makes them and an ASSEMBLE that orders it
/// (<see cref="LoadoutDraft.Recipe"/>). Their fittings are chosen so each reads <c>COMPLETE</c>,
/// because a bot that stood <c>INCOMPLETE</c> or over budget beside a button that builds it would
/// contradict itself. The Extraction Bot is a Hauler frame with the Mining Laser Mk1,
/// Electrostatic Collector, Power Core Mk1, Ablative Plating and Basic Sensor Array: −220, −120
/// and −90 against +600, every socket filled. The Evidence Bot is a Surveyor frame with the Precision Manipulator, Basic
/// Sensor Array, Power Core Mk1 and Active Camouflage: −120, −90 and −180 against +600, and −150 for the first once it is
/// the High-Res Evidence Camera, which is the one thing about it the player changes. The
/// fittings shape the stats only; the stock they would cost in a composed template is not charged.
/// </para>
/// <para>
/// None of the rest are built, queued, or persisted. They exist so the composer has something to be
/// judged against that is not an empty canvas — a composer is easy to like when there is nothing
/// in it.
/// </para>
/// </summary>
public static class LoadoutLibrary
{
    public static List<LoadoutDraft> Create() => new()
    {
        Hauler(),
        Surveyor(),
        SurveyPattern(),
        DeepProspector(),
        SalvageHauler(),
    };

    /// <summary>
    /// An empty template for <c>+ NEW TEMPLATE</c>: the lighter frame, every socket unfilled. It
    /// opens <c>INCOMPLETE</c> on purpose, so the first thing the player learns about the verdict
    /// chip is what it looks like when there is work left.
    /// </summary>
    public static LoadoutDraft Empty(int ordinal)
    {
        var frame = LoadoutCatalog.Frame(LoadoutCatalog.Surveyor);

        return new LoadoutDraft
        {
            Name = $"Untitled Template {ordinal}",
            Description = "No description yet.",
            FrameId = frame.Id,
            Fitted = Unfilled(frame),
        };
    }

    /// <summary>
    /// The mining bot: the shipped <c>hauler</c> on the Hauler frame, a space miner that cuts
    /// rock with its laser and draws the spall in with its collector. Every socket filled and +170
    /// in the budget, so its verdict is <c>COMPLETE</c>.
    /// </summary>
    private static LoadoutDraft Hauler() => new()
    {
        Name = "Extraction Bot",
        Description = "Mines the Shallow Rift. Built by the factory from its recipe.",
        FrameId = LoadoutCatalog.Hauler,
        Recipe = "hauler",
        Purpose = "mining",
        Fitted = new List<string?>
        {
            "mining_laser_mk1",
            "electrostatic_collector",
            "power_core_mk1",
            "ablative_plating",
            "basic_sensor_array",
        },
    };

    /// <summary>
    /// The investigation bot: the shipped <c>surveyor</c> on the Surveyor frame. Every socket
    /// filled and +210 in the budget, so its verdict is <c>COMPLETE</c> with the gripper it arrives with too, and
    /// ASSEMBLE has to say what is missing. The view puts the session's fit in its tool socket
    /// (<see cref="EvidenceSocket"/>).
    /// </summary>
    private static LoadoutDraft Surveyor() => new()
    {
        Name = "Evidence Bot",
        Description = "Hangs from a ceiling as one more light and films what passes. Built by the factory from its recipe.",
        FrameId = LoadoutCatalog.Surveyor,
        Recipe = CameraFit.Bot.Value,
        Purpose = "evidence",
        OpenSocket = "tool",
        Fitted = new List<string?>
        {
            CameraFit.Gripper,
            "basic_sensor_array",
            "power_core_mk1",
            "active_camouflage",
        },
    };

    /// <summary>Every socket filled, and the core supplies more than the fittings spend.</summary>
    private static LoadoutDraft SurveyPattern() => new()
    {
        Name = "Survey Pattern A",
        Description = "The standard prospecting fit: one tool, cheap eyes, room in the budget.",
        FrameId = LoadoutCatalog.Surveyor,
        Fitted = new List<string?>
        {
            "precision_manipulator",
            "basic_sensor_array",
            "power_core_mk1",
            "ablative_plating",
        },
    };

    /// <summary>
    /// Three hungry fittings over the smaller core: −220, −340 and −180 against +600, and the mock's only
    /// invented constraint is what says so.
    /// </summary>
    private static LoadoutDraft DeepProspector() => new()
    {
        Name = "Deep Prospector",
        Description = "Sees everything, on a core that cannot pay for it.",
        FrameId = LoadoutCatalog.Surveyor,
        Fitted = new List<string?>
        {
            "mining_laser_mk1",
            "phase_resonance_probe",
            "power_core_mk1",
            "countermeasure_pod",
        },
    };

    /// <summary>
    /// Defense left empty, so the rollup has to show a frame baseline for a stat nothing is
    /// contributing to. GDD §5.10: the hauler runs at its unequipped rating, and that is a reading
    /// rather than an error.
    /// </summary>
    private static LoadoutDraft SalvageHauler() => new()
    {
        Name = "Salvage Hauler",
        Description = "Cuts, carries, and goes out unarmoured until the plating is built.",
        FrameId = LoadoutCatalog.Hauler,
        Fitted = new List<string?>
        {
            "salvage_cutter",
            "expanded_hold_pod",
            "endurance_cell",
            null,
            "basic_sensor_array",
        },
    };

    private static List<string?> Unfilled(FrameDef frame)
    {
        var fitted = new List<string?>();

        for (var i = 0; i < frame.Sockets.Count; i++)
        {
            fitted.Add(null);
        }

        return fitted;
    }
}
