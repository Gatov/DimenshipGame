namespace Dimenship.Core.Content;

/// <summary>
/// What a site that has to be found says of being found
/// (<c>docs/superpowers/specs/2026-12-29-computer-scans-for-sites-design.md</c>, Decision 5). A site with one can be launched to only with
/// coordinates a scan has found; a site without one is always there.
/// <para>
/// Said per site and not once for every scan, because how long coordinates last is what makes one place easy to take and another hard.
/// </para>
/// </summary>
/// <param name="GoodForTicks">
/// How long after the find a craft may still be launched at it. The length is the whole of it: the story's reason, a jump grown too
/// dangerous, is no number the kernel keeps.
/// </param>
/// <param name="After">
/// The site whose drones have to be learned from before a scan finds this one, or null when it can be found from the first scan
/// (<c>docs/superpowers/specs/2026-12-29-fighter-programs-worth-writing-design.md</c>, Decision 12; <see cref="Simulation.SiteLocation.Findable"/>). A harder fight
/// met before the easier one is won would be the first a player loses.
/// </param>
public sealed record SiteScan(long GoodForTicks, StratumId? After = null);
