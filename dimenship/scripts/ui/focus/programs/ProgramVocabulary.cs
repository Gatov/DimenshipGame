using System;
using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Programs;
using Dimenship.ShellModel.Demo;

namespace Dimenship.Ui;

/// <summary>One choice in a slot's dropdown: the value stored, and the word the player reads.</summary>
public sealed record VocabularyOption(string Id, string Label);

/// <summary>
/// One editable value in a block: what it offers, the words either side of it, and — for a number —
/// the range it clamps to. Bounds live on the slot rather than on the value, so a slot cannot be
/// left outside the range the vocabulary declares for it.
/// <para>
/// <see cref="Default"/> is a number slot's starting value and <see cref="DefaultId"/> a choice
/// slot's, null for the first option. A block's defaults are the reading a player most often wants
/// from it (CONTACT opens on <c>Nearest Hostile</c>, TARGET on <c>Nearest Objective</c>), because the
/// first option of a shared list is the right start for at most one of the blocks that offer it.
/// </para>
/// </summary>
public sealed record SlotSpec(
    SlotKind Kind,
    string Lead = "",
    string Trail = "",
    long Min = 0,
    long Max = 1_000_000,
    long Default = 0,
    string? DefaultId = null);

/// <summary>
/// One entry in the block vocabulary: the keyword cap the block wears, the words the palette lists
/// it under, and the slots it declares.
/// <para>
/// <see cref="Words"/> is a block's own sentence beside its keyword cap, for a block whose cap and
/// slots do not already say what it does (HOLD POSITION's <c>still, fittings paused</c>). Null on
/// most blocks, because the cap is the verb or the subject and the slots and their lead words read
/// as the rest of the sentence.
/// </para>
/// </summary>
public sealed record BlockSpec(
    string Keyword,
    string Summary,
    IReadOnlyList<SlotSpec> Slots,
    string? Words = null);

/// <summary>
/// The bot preview's condition and action vocabulary, and what each slot may name. Every choice comes from the
/// lists <see cref="CorridorWatch"/> reads, so a block can never offer a word the mission does not honour.
/// </summary>
public static class ProgramVocabulary
{
    /// <summary>
    /// The comparisons, from the list the demo's resolver words its trace with, so a block and the
    /// debrief cannot word one comparison two ways. Its ids are the kernel's <see cref="Comparison"/> names.
    /// </summary>
    public static readonly IReadOnlyList<VocabularyOption> Comparisons =
        CorridorWatch.Comparisons.Select(one => new VocabularyOption(one.Id.ToString(), one.Label)).ToList();

    /// <summary>
    /// The selectors, classes and cargo of the Mission domain, from the same lists the demo's resolver
    /// reads, so a program can never name a choice the resolver does not honour. The ids are the
    /// neutral enums' names, which is how <see cref="MissionDraftBridge"/> converts them.
    /// </summary>
    public static readonly IReadOnlyList<VocabularyOption> Selectors =
        CorridorWatch.Selectors.Select(one => new VocabularyOption(one.Id.ToString(), one.Label)).ToList();

    public static readonly IReadOnlyList<VocabularyOption> Classes =
        CorridorWatch.Classes.Select(one => new VocabularyOption(one.Id.ToString(), one.Label)).ToList();

    public static readonly IReadOnlyList<VocabularyOption> Cargo =
        CorridorWatch.Cargo.Select(one => new VocabularyOption(one.Id, one.Label)).ToList();

    public static readonly IReadOnlyList<ConditionKind> ConditionKinds =
        Enum.GetValues<ConditionKind>();

    public static readonly IReadOnlyList<ActionKind> ActionKinds = Enum.GetValues<ActionKind>();

    /// <summary>Every option a slot of this kind offers. Empty for a number, which has no list.</summary>
    public static IReadOnlyList<VocabularyOption> OptionsFor(SlotKind kind) => kind switch
    {
        SlotKind.Comparison => Comparisons,
        SlotKind.Selector => Selectors,
        SlotKind.ContactClass => Classes,
        SlotKind.Cargo => Cargo,
        _ => Array.Empty<VocabularyOption>(),
    };

    public static BlockSpec Spec(ConditionKind kind) => kind switch
    {
        // The Mission domain reads instruments: a contact chosen by a selector over a class, and the
        // bot's own cargo. Every slot is read by CorridorWatch and changes the outcome when it should.
        ConditionKind.ContactDistance => new BlockSpec(
            "CONTACT", "Mission : Contact Distance", new[]
            {
                new SlotSpec(SlotKind.Selector, DefaultId: nameof(MissionSelector.Nearest)),
                new SlotSpec(SlotKind.ContactClass, DefaultId: nameof(ContactClass.Hostile)),
                new SlotSpec(SlotKind.Comparison, Lead: "distance", DefaultId: nameof(Comparison.LessThan)),
                new SlotSpec(SlotKind.Number, Trail: "m", Max: 200, Default: 25),
            }),

        ConditionKind.SelfHolds => new BlockSpec(
            "SELF", "Mission : Self Holds", new[]
            {
                new SlotSpec(SlotKind.Cargo, Lead: "holds"),
                new SlotSpec(SlotKind.Comparison, DefaultId: nameof(Comparison.GreaterOrEqual)),
                new SlotSpec(SlotKind.Number, Max: 10, Default: 1),
            }),

        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown condition kind."),
    };

    public static BlockSpec Spec(ActionKind kind) => kind switch
    {
        // The Mission domain's verbs. None names what a fitting does: the bot's fittings work its
        // target by themselves, so the program's job is choosing the target and the exceptions.
        ActionKind.Target => new BlockSpec(
            "TARGET", "Mission : Target", new[]
            {
                new SlotSpec(SlotKind.Selector, DefaultId: nameof(MissionSelector.Nearest)),
                new SlotSpec(SlotKind.ContactClass, DefaultId: nameof(ContactClass.Objective)),
            }),

        ActionKind.MoveToward => new BlockSpec(
            "MOVE TOWARD", "Mission : Move Toward", new[]
            {
                new SlotSpec(SlotKind.Selector, DefaultId: nameof(MissionSelector.Nearest)),
                new SlotSpec(SlotKind.ContactClass, DefaultId: nameof(ContactClass.Cover)),
            }),

        ActionKind.HoldPosition => new BlockSpec(
            "HOLD POSITION", "Mission : Hold Position", Array.Empty<SlotSpec>(),
            Words: "still, fittings paused"),

        ActionKind.ReturnToCraft => new BlockSpec(
            "RETURN TO CRAFT", "Mission : Return To Craft", Array.Empty<SlotSpec>()),

        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown action kind."),
    };

    /// <summary>A condition with every slot at its declared default. Never a half-filled block.</summary>
    public static ConditionDraft NewCondition(ConditionKind kind) =>
        new(kind, Defaults(Spec(kind)).ToArray());

    /// <summary>A command with every slot at its declared default.</summary>
    public static CommandDraft NewCommand(ActionKind kind) =>
        new(kind, Defaults(Spec(kind)).ToArray());

    private static IEnumerable<SlotValue> Defaults(BlockSpec spec) =>
        spec.Slots.Select(slot => slot.Kind == SlotKind.Number
            ? new SlotValue(slot.Default)
            : new SlotValue(slot.DefaultId ?? OptionsFor(slot.Kind).FirstOrDefault()?.Id ?? string.Empty));
}
