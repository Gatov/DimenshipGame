using Dimenship.Core.Content;

namespace Dimenship.ShellModel.Story;

/// <summary>
/// The story's plates that the shell shows outside a scenario's intro, written once (launch
/// holoscreen spec, step C). The lawyer's plate plays in two places: the publisher demo's
/// <c>lawyer</c> beat, and the Introduction once its first mining trip is home. Both read it from
/// here, because a sentence copied into each would be two copies of the story that a rewrite of one
/// leaves telling a publisher and a player two different messages from Mara.
/// <para>
/// It is a <see cref="ScenarioIntro"/> because a plate is what an intro is, a kicker, a title and
/// paragraphs each beside a drawing, and the campaign intro's glass already draws that shape. The
/// drawing is named and not a path (<see cref="StoryArt.PathOf"/>), as an intro's is. The sentence
/// is the story's, from <c>docs/Story v0.1.md</c> section 2, Beat 4, and a change to it starts there.
/// </para>
/// </summary>
public static class StoryPlates
{
    /// <summary>
    /// The lawyer's request: Mara Quell asks for evidence, which is what opens the Native Strata
    /// a day behind in a campaign with story locks (<see cref="LawyerRequest"/>).
    /// </summary>
    public static ScenarioIntro Lawyer { get; } = new(
        "A MESSAGE FROM HOME",
        "Mara Quell",
        new[]
        {
            new IntroParagraph(
                "A message, stretched thin across the strata, from Mara Quell, my lawyer: \u201cThey close the case at dawn, home time. Bring me something real.\u201d",
                "lawyer"),
        });
}
