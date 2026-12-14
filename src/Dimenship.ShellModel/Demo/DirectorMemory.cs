namespace Dimenship.ShellModel.Demo;

/// <summary>
/// One watch trip the director saw launch, and the program it launched with. A checkpoint keeps
/// this pair, and not the outcome, because a trip is judged by the program it flew and the
/// resolver is a pure function of that program: the outcome can be worked out again exactly,
/// while one stored beside it could disagree with the program that is supposed to explain it.
/// </summary>
/// <param name="Mission">The mission id's value. Ascending order of this is the order a checkpoint lists trips in.</param>
/// <param name="Program">The program in hand on the call that first saw the mission.</param>
public sealed record CapturedTrip(long Mission, MissionProgram Program);

/// <summary>
/// The only shell-side state a checkpoint needs besides the program on screen: where the director
/// stands and what it has learned. The kernel save answers for the world, the program is the
/// player's, and this is the rest. Leave any of it out and a restored demo goes wrong in a way no
/// test of the world would show: forget <see cref="Captured"/> and the next debrief judges the
/// program on screen rather than the one the craft flew, forget <see cref="Debriefed"/> and an
/// old trip is judged again, forget the counts and the fix hint is offered at the wrong failure.
/// <para>
/// <see cref="LastDebrief"/> is a mission id and not a <see cref="DebriefRecord"/>. The outcome is
/// re-resolved from the captured program on restore, so the file never carries a verdict that
/// could drift from the program behind it. The objective ticks and the hint are not kept either: a
/// restored beat opens on its briefing with nothing ticked, because a checkpoint is taken at a
/// beat's start.
/// </para>
/// </summary>
/// <param name="Visit">How many beats had been entered, a jump included. Unique per entry, where <paramref name="Index"/> repeats in a loop.</param>
/// <param name="Index">The position of the current beat in the director's beat list.</param>
/// <param name="Captured">Every trip seen, in ascending mission order.</param>
/// <param name="Debriefed">The trips already judged or retired, in ascending mission order. Each is among <paramref name="Captured"/>.</param>
/// <param name="Attempts">Trips judged so far.</param>
/// <param name="Failures">Trips judged that did not recover.</param>
/// <param name="LastDebrief">The mission of the latest trip judged, among <paramref name="Captured"/>, or null before the first debrief.</param>
/// <param name="LeadSubmittedAt">The tick the lead went to Mara, or null before it did. Kept because her reply is timed from it: a jump that forgot it would restart her clock from the jump, and the reply would come at a tick the recording never reached.</param>
public sealed record DirectorMemory(
    int Visit,
    int Index,
    IReadOnlyList<CapturedTrip> Captured,
    IReadOnlyList<long> Debriefed,
    int Attempts,
    int Failures,
    long? LastDebrief,
    long? LeadSubmittedAt = null);
