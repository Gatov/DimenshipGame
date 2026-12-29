namespace Dimenship.Core.Content;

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
