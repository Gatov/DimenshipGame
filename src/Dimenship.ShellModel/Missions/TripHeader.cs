using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.State;

namespace Dimenship.ShellModel.Missions;

/// <summary>
/// A field trip's progress as words, <c>LANDED 2,400 kg · ABOARD 800 kg</c>, from <see cref="MissionProgress"/>: one wording
/// for the pad's card and the Missions feed's header, so the two never count a trip differently (seeded rock field spec,
/// Decision 10). The phase word is the caller's.
/// <para>
/// It counts kilograms and not rocks cut out of a total: a bot takes what it can carry, so a rock may be cut three times
/// or left half there, and is no longer a unit of the work. What is aboard the bots is said beside what has landed, because
/// the first load is a minute in coming and a trip that read 0 until then would look stuck.
/// </para>
/// </summary>
public static class TripHeader
{
    /// <summary>What has landed in the craft, and what its bots have aboard.</summary>
    public static string Progress(RunProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);
        return $"{Landed(progress)} · ABOARD {ItemQuantity.Kilograms(progress.Carried)}";
    }

    /// <summary>
    /// What has landed alone, for a line too narrow for both, such as the pad's graph card: cut to fit, the whole reading
    /// lost the kilograms, <c>LANDED 5…</c>, which were all it was there to say.
    /// </summary>
    public static string Landed(RunProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);
        return $"LANDED {ItemQuantity.Kilograms(progress.Landed)}";
    }

    /// <summary>The words before a countdown's time: <c>SITE IN</c> 0:24 on the way to an unseen field, <c>HOME IN</c> 3:20 after.</summary>
    public static string Caption(TripCountdown countdown) => countdown.Home ? "HOME IN" : "SITE IN";

    /// <summary>
    /// The word where a countdown stood, for a trip with nothing left to count: a lost crew's craft docks as any other does, and LANDED over
    /// it would say that its bots came home.
    /// </summary>
    public static string Over(MissionPhase phase) => phase == MissionPhase.Lost ? "LOST" : "LANDED";
}
