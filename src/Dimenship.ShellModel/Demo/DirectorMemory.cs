namespace Dimenship.ShellModel.Demo;

/// <summary>
/// The only shell-side state a checkpoint needs: where the director stands and when the lead went to
/// Mara. The kernel save answers for the world and this is the rest. The objective ticks and the hint
/// are not kept: a restored beat opens on its briefing with nothing ticked, because a checkpoint is
/// taken at a beat's start.
/// </summary>
/// <param name="Index">The position of the current beat in the director's beat list.</param>
/// <param name="LeadSubmittedAt">The tick the lead went to Mara, or null before it did. Kept because her reply is timed from it: a jump that forgot it would restart her clock from the jump, and the reply would come at a tick the recording never reached.</param>
public sealed record DirectorMemory(int Index, long? LeadSubmittedAt = null);
