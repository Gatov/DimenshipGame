using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;

namespace Dimenship.Ui;

/// <summary>One contributor to the totals: the frame's baseline, or one fitted fitting.</summary>
/// <param name="Source">What contributed — a frame label, or a fitting label with its socket.</param>
/// <param name="SocketIndex">Null for the frame's own baseline row.</param>
public sealed record Contribution(string Source, int? SocketIndex, StatBlock Stats);

/// <summary>
/// What the composer reads out: the totals, who contributed what to them, the summed cost, and
/// where the template stands.
/// <para>
/// <see cref="Supply"/> and <see cref="Draw"/> split the net power total into its two halves —
/// every positive contribution, and every negative one made positive — because the power bar
/// reads draw against supply and a single net figure cannot be drawn as a bar with a capacity.
/// Both come from the same contributions as <see cref="Totals"/>, so
/// <c>Totals.Power == Supply - Draw</c> always.
/// </para>
/// </summary>
public sealed record Rollup(
    FrameDef Frame,
    StatBlock Totals,
    IReadOnlyList<Contribution> Contributions,
    IReadOnlyList<ItemCost> Cost,
    Verdict Verdict,
    int EmptySockets,
    long Supply,
    long Draw);

/// <summary>
/// The composer's arithmetic: sum the frame's baseline and every fitted fitting, keep who
/// contributed what, add up the bill, and say where the template stands.
/// <para>
/// Attribution is kept rather than discarded because the question the composer exists to make
/// answerable is <i>which fitting is costing me this</i>. A single total column makes the player
/// derive that by pulling fittings out one at a time, which is the interface this mock is trying to
/// avoid shipping.
/// </para>
/// <para>
/// This could have lived in <c>Dimenship.Shell</c>, where it would be unit-tested. It does not,
/// because <see cref="LoadoutCatalog"/> would have to travel with it and would then be shipped,
/// tested content describing a subsystem that does not exist — a stronger claim than a mock is
/// entitled to make.
/// </para>
/// <para>
/// One draft kind does reach beyond the mock: a recipe-bound one (the two bots a factory makes) is
/// priced from its <see cref="RecipeOrder"/>, because the factory
/// charges its schematic's inputs and nothing a frame or fitting would add. A second copy of those
/// inputs authored here would drift from the schematic and show a bill the order never spends.
/// The caller resolves that order and hands it in, so this stays a pure function of its arguments; it once
/// read the process-wide catalog itself.
/// </para>
/// </summary>
public static class LoadoutRollup
{
    /// <summary>
    /// Rolls <paramref name="draft"/> up. <paramref name="recipe"/> is what a recipe-bound draft is priced from, and
    /// only a reader of <see cref="Rollup.Cost"/> has to give it: without it such a draft shows no cost, and every
    /// other reading is the same.
    /// </summary>
    public static Rollup Of(LoadoutDraft draft, RecipeOrder? recipe = null)
    {
        var frame = LoadoutCatalog.Frame(draft.FrameId);
        var contributions = new List<Contribution> { new(frame.Label, null, frame.Baseline) };
        var totals = frame.Baseline;
        var cost = new List<ItemCost>(draft.RecipeBound ? RecipeCost(recipe) : frame.Cost);
        var empty = 0;

        for (var i = 0; i < frame.Sockets.Count; i++)
        {
            var fitting = i < draft.Fitted.Count ? LoadoutCatalog.Fitting(draft.Fitted[i]) : null;

            if (fitting is null)
            {
                empty++;
                continue;
            }

            contributions.Add(new Contribution(fitting.Label, i, fitting.Delta));
            totals += fitting.Delta;

            if (!draft.RecipeBound)
            {
                cost.AddRange(fitting.Cost);
            }
        }

        var supply = contributions.Where(entry => entry.Stats.Power > 0).Sum(entry => entry.Stats.Power);
        var draw = -contributions.Where(entry => entry.Stats.Power < 0).Sum(entry => entry.Stats.Power);

        return new Rollup(
            frame, totals, contributions, Sum(cost), Judge(totals, empty), empty, supply, draw);
    }

    /// <summary>
    /// A recipe-bound draft's bill: the inputs of the one schematic that makes its item, read from
    /// the catalog the factory runs on. The frame and fitting costs are not added, because the
    /// factory does not charge them; summing both would show a bill the order never spends. A
    /// recipe that resolves to nothing (no schematic, or two) shows no cost, and the view hides
    /// ASSEMBLE with it.
    /// </summary>
    private static IEnumerable<ItemCost> RecipeCost(RecipeOrder? recipe) =>
        recipe is not null
            ? recipe.Recipe.Inputs.Select(input => new ItemCost(input.Item.Value, input.Quantity))
            : Enumerable.Empty<ItemCost>();

    /// <summary>
    /// Over-budget outranks incomplete. Both keep a template from being built, but an empty socket
    /// is a step not yet taken and a negative budget is a choice already made wrongly — reporting
    /// the missing fitting first would let a player fill it and then discover the real problem.
    /// </summary>
    private static Verdict Judge(StatBlock totals, int empty) =>
        totals.Power < 0 ? Verdict.OverBudget
        : empty > 0 ? Verdict.Incomplete
        : Verdict.Complete;

    /// <summary>
    /// Merges the lines naming the same item, in first-appearance order. Sorting them would put
    /// the frame's own cost somewhere other than the top of its own bill, and ordering a readout
    /// by id teaches the player nothing about the thing they are building.
    /// </summary>
    private static IReadOnlyList<ItemCost> Sum(IEnumerable<ItemCost> lines)
    {
        var totals = new Dictionary<string, long>();
        var order = new List<string>();

        foreach (var line in lines)
        {
            if (!totals.ContainsKey(line.ItemId))
            {
                order.Add(line.ItemId);
                totals[line.ItemId] = 0;
            }

            totals[line.ItemId] += line.Amount;
        }

        return order.Select(id => new ItemCost(id, totals[id])).ToList();
    }
}
