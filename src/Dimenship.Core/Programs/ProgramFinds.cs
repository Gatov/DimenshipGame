using Dimenship.Core.Content;

namespace Dimenship.Core.Programs;

/// <summary>
/// Identifier for one thing a program can say that a vessel has to find first: a tactic, a property of a kind, or a word of the language. It says which of the
/// three it is (<c>tactic:circle</c>), so that a tactic and a property content gives one id are still two finds, and no loader rule has to keep them apart.
/// </summary>
public readonly record struct FindId(string Value)
{
    public override string ToString() => Value;
}

/// <summary>
/// What a program uses that has to be found (<c>docs/superpowers/specs/2026-12-29-fighter-programs-worth-writing-design.md</c>, Decision 20). A vessel finds a
/// word or a tactic in the program of drones it beat, so the one question here, what a program uses, is asked of the drones' program for what a trip brings and
/// of the player's for what may be written. Asked twice in two places, a word would one day be found that no program could then be written with.
/// <para>
/// Content says of a tactic and of a kind's property that it is <c>find</c>; the four words are the language's own, so they are named here. <b>What no swarm of a site
/// uses is not to be found</b> and may be used from the start: closed, nothing in the campaign could ever open it. The loader refuses content that marks such a thing.
/// </para>
/// </summary>
public static class ProgramFinds
{
    /// <summary>The question <c>if any &lt;kind&gt;</c>.</summary>
    public static readonly FindId IfAny = new("word:if_any");

    /// <summary>The question <c>target distance</c>.</summary>
    public static readonly FindId TargetDistance = new("word:target_distance");

    /// <summary>The action <c>drop target</c>.</summary>
    public static readonly FindId DropTarget = new("word:drop_target");

    /// <summary>The number on a tactic that holds a range, <c>at 110 % of best range</c>. Apart from the tactic, which is said without it.</summary>
    public static readonly FindId TacticRange = new("word:tactic_range");

    private static readonly (FindId Id, string Label)[] Words =
    {
        (IfAny, "if any"), (TargetDistance, "target distance"), (DropTarget, "drop target"), (TacticRange, $"at {RuleText.OfBestRange}"),
    };

    public static FindId Of(TacticId tactic) => new($"tactic:{tactic.Value}");

    public static FindId Of(TargetKindId kind, string property) => new($"property:{kind.Value}.{property}");

    /// <summary>
    /// Everything there is to find, in the order every list of finds is told in: the tactics, the kinds' properties, both in file order, and the words. An order of the
    /// catalog's and not of the finding, so that two reports of the same finds read alike.
    /// </summary>
    public static IReadOnlyList<FindId> All(ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var taught = Taught(catalog);
        return taught.Count == 0
            ? Array.Empty<FindId>()
            : Marked(catalog).Select(m => m.Id).Concat(Words.Select(w => w.Id)).Where(taught.Contains).ToList();
    }

    /// <summary>What content marks as to be found, with where it does: the tactic, or the kind and its property. For the loader, which holds each to be in some swarm's program.</summary>
    internal static IEnumerable<(FindId Id, TacticId? Tactic, TargetKindId? Kind, string? Property)> Marked(ContentCatalog catalog) =>
        catalog.Tactics.Where(t => t.ToFind).Select(t => (Of(t.Id), (TacticId?)t.Id, (TargetKindId?)null, (string?)null))
            .Concat(catalog.TargetKinds.SelectMany(k => k.Properties.Where(p => p.ToFind).Select(p => (Of(k.Id, p.Id), (TacticId?)null, (TargetKindId?)k.Id, (string?)p.Id))));

    /// <summary>What these rules use of <see cref="All"/>, in its order, each once however often they say it.</summary>
    public static IReadOnlyList<FindId> UsedBy(IReadOnlyList<ProgramRule> rules, ContentCatalog catalog)
    {
        var said = Said(rules);
        return said.Count == 0 ? Array.Empty<FindId>() : All(catalog).Where(said.Contains).ToList();
    }

    /// <summary>What these rules use that is not among <paramref name="found"/>. Empty for a program that may be written, listed and kept.</summary>
    public static IReadOnlyList<FindId> Lacking(IReadOnlyList<ProgramRule> rules, IReadOnlyCollection<FindId> found, ContentCatalog catalog) =>
        UsedBy(rules, catalog).Where(id => !found.Contains(id)).ToList();

    /// <summary>What is to be found in the drones of <paramref name="site"/>: what their program uses. Empty for a site with no swarm, and for none.</summary>
    public static IReadOnlyList<FindId> TaughtBy(StratumDefinition? site, ContentCatalog catalog) =>
        site?.Field?.Swarm is { } swarm && catalog.SwarmProgram(swarm.Program) is { } program ? UsedBy(program.Rules, catalog) : Array.Empty<FindId>();

    /// <summary>What the player reads for one, as the program prints it: <c>circle</c>, <c>aims</c>, <c>if any</c>.</summary>
    public static string Label(FindId id, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return Array.Find(Words, w => w.Id == id).Label
            ?? catalog.Tactics.FirstOrDefault(t => Of(t.Id) == id)?.Label
            ?? catalog.TargetKinds.SelectMany(k => k.Properties.Where(p => Of(k.Id, p.Id) == id)).FirstOrDefault()?.Label
            ?? id.Value;
    }

    /// <summary>What a command that uses one not found yet is refused with.</summary>
    public static string Refusal(FindId id, ContentCatalog catalog) =>
        $"'{Label(id, catalog)}' has not been found yet. Beat drones that use it and bring their scrap home.";

    /// <summary>What the swarms of the sites use, which is all a vessel can ever find.</summary>
    private static HashSet<FindId> Taught(ContentCatalog catalog)
    {
        var taught = new HashSet<FindId>();
        foreach (var site in catalog.Strata)
        {
            if (site.Field?.Swarm is { } swarm && catalog.SwarmProgram(swarm.Program) is { } program)
            {
                taught.UnionWith(Said(program.Rules));
            }
        }

        return taught;
    }

    /// <summary>Every tactic, property and word the rules say, those that need no finding with them.</summary>
    private static HashSet<FindId> Said(IReadOnlyList<ProgramRule> rules)
    {
        var said = new HashSet<FindId>();
        ProgramPath.Any(rules, step =>
        {
            switch (step)
            {
                case SetTactics tactics:
                    said.Add(Of(tactics.Tactic));
                    if (tactics.RangePercent is not null)
                    {
                        said.Add(TacticRange);
                    }

                    break;
                case Programs.DropTarget:
                    said.Add(DropTarget);
                    break;
                case Branch { If: AnyMatches }:
                    said.Add(IfAny);
                    break;
                case Branch { If: TargetDistanceIs }:
                    said.Add(TargetDistance);
                    break;
            }

            if (ProgramPath.Weighs(step) is { } weighs)
            {
                foreach (var stage in weighs.Stages)
                {
                    var property = stage switch
                    {
                        WhereNumber number => number.Property,
                        WhereTag tag => tag.Property,
                        SortBy sort => sort.Property,
                        _ => throw new ArgumentOutOfRangeException(nameof(rules), stage, "A stage that asks nothing."),
                    };
                    said.Add(Of(weighs.Kind, property));
                }
            }

            return false;
        });
        return said;
    }
}
