using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Computing;

namespace Dimenship.ShellModel.Inspector;

/// <summary>
/// What the inspector shows for one selection (<see cref="InspectorModel"/>): its heading, its rows and, for a slot
/// nothing is built in, what there is to press. The panel draws it and decides nothing, so what a selection shows can be
/// tested without Godot.
/// </summary>
/// <param name="Subject">Which section draws it: the controls that go with the rows.</param>
/// <param name="Title">The heading, upper-cased where it is drawn.</param>
/// <param name="Rows">The rows above the section's own controls.</param>
/// <param name="Tail">
/// The rows under them: a room's LOCAL STORAGE under its time, the main hold's ELSEWHERE ABOARD under its EJECT, and what uses the
/// computer under its chart.
/// </param>
public sealed record InspectorView(
    InspectorSubject Subject,
    string Title,
    string Subtitle,
    StageIcon? Icon,
    IReadOnlyList<InspectorRow> Rows,
    IReadOnlyList<InspectorRow> Tail)
{
    /// <summary>What an unbuilt slot offers to press, or null: nothing is owed, or <see cref="Order"/> is under way.</summary>
    public SlotAction? Action { get; init; }

    /// <summary>The order an unbuilt slot waits on, whose card stands in the place of its <see cref="Action"/>.</summary>
    public OrderId? Order { get; init; }

    /// <summary>A room's tasks in the order they get material, those its program made among them. Empty for anything else.</summary>
    public IReadOnlyList<QueueLine> Queue { get; init; } = Array.Empty<QueueLine>();

    /// <summary>How to get a room going that waits for a part nobody makes (<c>WaitText.WayOut</c>), or null.</summary>
    public string? WayOut { get; init; }

    /// <summary>
    /// What the vessel's computer says, for <see cref="InspectorSubject.Computing"/>, and null for anything else. Beside its rows and
    /// not in them: its figures are drawn as tiles and its services as boxes with a button each, which a row cannot be.
    /// </summary>
    public ComputingReport? Computing { get; init; }
}

/// <summary>
/// One task in a facility's queue (<c>docs/superpowers/specs/2026-12-25-tasks-book-their-material-design.md</c>, Decision 7).
/// An order's is drawn as its card, which <paramref name="Standing"/> goes on. One a program made is a reading and has nothing
/// to press: only its program can take it back, and a button that did nothing would say otherwise.
/// </summary>
/// <param name="Order">The order the task is of, or null for one the program made.</param>
/// <param name="What">What is still to make of it: <c>ROBOT MODULE ×4</c>.</param>
/// <param name="Standing">
/// <c>BY PROGRAM · NEEDS 16 COMPONENTS</c> or <c>BY PROGRAM · NOW</c>; for an order's, what it lacks, or empty.
/// </param>
public sealed record QueueLine(OrderId? Order, string What, string Standing);

/// <summary>What is selected, by the controls it needs. A subject is a section of the panel, and each section is one.</summary>
public enum InspectorSubject
{
    /// <summary>Nothing selected: every unfinished order, in the vessel's one ranking.</summary>
    Orders,

    /// <summary>A facility's slot with nothing built in it: bare, being prepared, or ready to build in.</summary>
    Slot,

    /// <summary>A built Launch Pad.</summary>
    Pad,

    /// <summary>A built facility that runs a program.</summary>
    Room,

    /// <summary>The vessel's main hold, the one storage that ejects.</summary>
    MainHold,

    /// <summary>
    /// Anything that is readings and no controls: a passive source, a line, another storage, the energy pool, and
    /// something no longer there.
    /// </summary>
    Readings,

    /// <summary>The vessel's computer: how busy it is and on what, and a button a service (<see cref="InspectorView.Computing"/>).</summary>
    Computing,
}

/// <summary>
/// One line of the inspector. Its value is a reading, drawn in the fixed-width face, unless <paramref name="IsProse"/>
/// says it is a sentence.
/// </summary>
/// <param name="Fill">How full the bar under the row is, from 0 to 1, or null for a row with no bar.</param>
/// <param name="IsHeading">A heading over the rows after it. It has no value.</param>
public readonly record struct InspectorRow(
    string Name,
    string Value,
    RowColour Colour = RowColour.Primary,
    float? Fill = null,
    StageIcon? Icon = null,
    bool IsProse = false,
    bool IsHeading = false);

/// <summary>
/// What a row's colour means. The palette's own colour for each is the view's (<c>Conditions.Colour</c>). It is wider than
/// <see cref="Tone"/>, which ranks how a facility stands: a row also tells an absent value from a present one, and a
/// reading with a bar from one without.
/// </summary>
public enum RowColour
{
    Primary,
    Dim,

    /// <summary>Nothing there: an empty hold, an item at zero.</summary>
    Faint,

    /// <summary>A reading whose bar takes the accent.</summary>
    Accent,
    Good,
    Warn,
    Fault,
}

/// <summary>
/// The one button of an unbuilt slot. It names what a press sends and sends nothing: exactly one of
/// <paramref name="Prepare"/> and <paramref name="Request"/> is set.
/// </summary>
/// <param name="Confirm">What the second press reads, or null for a button that takes one press.</param>
/// <param name="Enabled">False for a BUILD the kernel would refuse. The rows say why.</param>
public sealed record SlotAction(
    string Text, string? Confirm, bool Enabled, PrepareSpace? Prepare = null, OrderRequest? Request = null);
