using Dimenship.Core.Simulation;

namespace Dimenship.Core.Presentation;

/// <summary>
/// Where a node sits on the base graph's grid, and what the player calls it.
/// <para>
/// The badge is authored rather than derived from the cell. It names a tier and a sibling within
/// it — the concept's <c>2A</c> and <c>3B</c> — and no grid coordinate encodes that: two facilities
/// of one tier can sit anywhere on the grid, and moving a card must not rename it.
/// </para>
/// <para>
/// <paramref name="Span"/> is how many columns the card covers, from <paramref name="Column"/>
/// rightwards. It exists for a hub: the storage every facility trades with, drawn as wide as the
/// facilities standing against it, so each link is a short straight stub where one cell-wide card
/// took nine lines on its four sides. It is authored and never worked out from who uses the card,
/// so a layout stays content an author can read off the file, and the loader refuses a card that
/// stands against a spanning one outside its span rather than drawing that link sideways.
/// </para>
/// </summary>
public sealed record NodePlacement(int Column, int Row, string Badge, int Span = 1);

/// <summary>
/// Where every node of a world is drawn. Grid cells, not pixels: pixel geometry belongs to the
/// view and changes with zoom, while "the reactors sit left of the storage" is content.
/// <para>
/// This lives beside the world definition rather than in the shell for two reasons. The shell
/// cannot name an <see cref="ExecutorId"/> — it knows panels as identifiers and nothing else, and
/// that reference direction is load-bearing. And putting placements here makes "every executor is
/// placed, no two share a cell, every route endpoint is drawn somewhere" a test assertion rather
/// than a bug found by looking at the screen. It carries no rendering type and no float.
/// </para>
/// <para>
/// Transport executors are absent by design: they are edges, drawn between the nodes their route
/// joins. Facility buffers are absent for a different reason — they are drawn inside the card of
/// the facility that works them, which <see cref="BaseGraphNodes"/> resolves.
/// </para>
/// </summary>
public sealed record BaseGraphLayout(
    IReadOnlyDictionary<ExecutorId, NodePlacement> Producers,
    IReadOnlyDictionary<StorageId, NodePlacement> Storages,
    NodePlacement Power)
{
    /// <summary>
    /// The cell of the vessel's computer, or null on a vessel that has none. An init property with a default, so a
    /// layout written out in a test need not name a card it does not draw. Edgeless, as power is: no line carries
    /// anything to or from it.
    /// </summary>
    public NodePlacement? Computing { get; init; }

    /// <summary>
    /// The layout of one world: every authored slot the scenario holds, including ones nothing has
    /// been built in yet.
    /// <para>
    /// Projected rather than authored in code. The scenario is retained precisely so this can be:
    /// it holds every slot the campaign will ever show, including the ones nothing stands in yet,
    /// which is what a layout that reveals facilities as they are built requires. An unbuilt slot
    /// stays here so its hold lines still have somewhere to land; the view dims it rather than
    /// omitting it.
    /// </para>
    /// <para>
    /// The power cell is the scenario's too. It is authored like every other cell rather than
    /// pinned by the view, because a layout whose coordinates are fixed everywhere except for one
    /// node is a layout with a node nobody can move. It is still edgeless: energy is a global pool,
    /// and drawing power lines to the facilities that draw from it would be a lie about how it
    /// works — which is also why it can sit in a corner without stranding anything.
    /// </para>
    /// <para>
    /// The scenario is the whole input, and there is deliberately no world beside it. A layout that
    /// took state would invite filtering the unbuilt out of it, which is the one thing it must not
    /// do: built-ness changes during play and the layout does not, so the view reads it from the
    /// snapshot and dims the card. A parameter the body ignores says the opposite in the signature.
    /// </para>
    /// </summary>
    public static BaseGraphLayout For(Content.Scenario scenario)
    {
        var producers = new Dictionary<ExecutorId, NodePlacement>();
        foreach (var slot in scenario.Facilities)
        {
            producers[slot.Id] = slot.Placement;
        }

        var storages = new Dictionary<StorageId, NodePlacement>();
        foreach (var slot in scenario.Storages)
        {
            if (slot.Placement is { } placement)
            {
                storages[slot.Id] = placement;
            }
        }

        return new BaseGraphLayout(producers, storages, scenario.Power)
        {
            Computing = scenario.Computing?.Placement,
        };
    }
}
