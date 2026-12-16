using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Planning.Draft;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel;

namespace Dimenship.Ui;

/// <summary>
/// The inspector's controls for an unfinished vessel
/// (<c>docs/superpowers/specs/2026-12-15-unfinished-vessel-design.md</c>, What the player sees and
/// Decisions 2, 3 and 7): PREPARE SPACE on a bare slot, ORDER for what a preparing slot still owes,
/// and a built reactor's EMERGENCY SYNTHESIS. Every reading comes from a kernel projection
/// (<see cref="SpacePreparation"/>, <see cref="EmergencySynthesis"/>) and every word naming the
/// material from the catalog, so this file decides only what to show and which command a press
/// sends. A part of the panel and not a panel of its own, because it shares the one action button,
/// the feedback line and the rows, and a second panel would have a second selection to disagree with.
/// </summary>
public sealed partial class FacilityInspectorPanel
{
    /// <summary>
    /// PREPARE fixes a price that cannot be undone (spec Decision 2), so it takes a second press, as
    /// BUILD does: <c>PREPARE SPACE · 6 BULKHEADS</c>, then <c>CONFIRM PREPARE</c>. Disarmed by any
    /// other selection.
    /// </summary>
    private readonly ConfirmGate _prepareGate = new();

    /// <summary>
    /// The slot whose PREPARE was just accepted, whose first batch is ordered on the next delivery.
    /// Not at the press: the batch is <see cref="SpacePreparation.Remainder"/>, which reads the
    /// space as preparing, and the panel sees that only in the snapshot the command rebuilt. Working
    /// the batch out at the press would be a second copy of the projection's rule, and one that
    /// forgot the batch limit would order the deadlock back. Cleared by a selection change, which
    /// leaves the slot preparing and offering ORDER, so no press is lost.
    /// </summary>
    private ExecutorId? _orderAfterPrepare;

    /// <summary>
    /// The scenario being played: the shell scene run on its own from the editor has no start
    /// screen, and plays the default vessel.
    /// </summary>
    private static Scenario Playing => ShellLaunch.Scenario ?? ShellContent.DefaultVessel;

    /// <summary>
    /// A bare or preparing slot's rows and action, and true when it drew them; false for a vessel
    /// with no preparation and for a ready slot, which the caller draws as today's unbuilt slot.
    /// </summary>
    private bool Space(WorldSnapshot snapshot, ExecutorState executor, FacilityArchetype? archetype)
    {
        if (SpacePreparation.For(snapshot, executor.Id, Playing.Hold) is not { } space
            || space.State == SpaceState.Ready)
        {
            return false;
        }

        if (space.State == SpaceState.Bare)
        {
            Bare(executor, archetype, space);
        }
        else
        {
            Preparing(executor, archetype, space);
        }

        return true;
    }

    private void Bare(ExecutorState executor, FacilityArchetype? archetype, SpacePreparation space)
    {
        Row("STATUS", "BARE HULL", ShellPalette.TextDim, null, new IconRef("status", "idle"));
        if (archetype is not null)
        {
            Row("PURPOSE", archetype.Purpose, prose: true);
        }

        // The one line of what happened to it, which the scenario authors and the kernel never reads.
        if (Playing.Unfinished?.Slots.FirstOrDefault(s => s.Facility == executor.Id) is { } slot)
        {
            Row("HISTORY", slot.History, prose: true);
        }

        var material = new IconRef("item", space.Material.Value);
        var price = Labels.Pieces(space.Price, space.Material);
        Row("PRICE", price, ShellPalette.TextPrimary, null, material);
        Row("IN STORAGE", Labels.Pieces(space.InHold, space.Material),
            space.InHold > 0 ? ShellPalette.TextPrimary : ShellPalette.TextFaint, null, material);

        _actionButton.Text = _prepareGate.Armed ? "CONFIRM PREPARE" : $"PREPARE SPACE · {price}";
        _actionButton.Visible = true;
        _pendingActionCommand = () => OnPreparePressed(executor.Id, price);
    }

    /// <summary>
    /// A space being prepared: how much is fitted, then the plan bringing the rest, or the order for
    /// the next batch when none is under way (spec Decision 3). Neither takes a second press: VIEW
    /// PLAN changes nothing, and ORDER commits no more than the space still owes, which the kernel
    /// would refuse past anyway.
    /// </summary>
    private void Preparing(ExecutorState executor, FacilityArchetype? archetype, SpacePreparation space)
    {
        Row("STATUS", "PREPARING", ShellPalette.StateWarn, null, new IconRef("status", "time"));
        if (archetype is not null)
        {
            Row("PURPOSE", archetype.Purpose, prose: true);
        }

        // Whole units, rounded down, as the card's PREPARING 4/6: the space is ready only at the
        // whole price, and a count rounded up would read 6 / 6 over a slot that cannot be built in.
        Row(
            "FITTED",
            $"{space.Fitted / Units.MilliPerUnit} / {space.Price / Units.MilliPerUnit}",
            ShellPalette.TextPrimary,
            ShellMath.Fill(space.Fitted, space.Price),
            new IconRef("item", space.Material.Value));

        if (_orderAfterPrepare == executor.Id)
        {
            _orderAfterPrepare = null;
            if (space.Remainder is { } first)
            {
                OrderRemainder(first);

                // The order just rebuilt the snapshot, and the next delivery shows its plan; until
                // then the button would offer a second batch beside the first.
                return;
            }
        }

        if (space.Plan is { } plan)
        {
            _actionButton.Text = "VIEW PLAN";
            _actionButton.Visible = true;
            _pendingActionCommand = () =>
                _context?.Actions.OperationsRequested.Invoke(new PendingOperationsTarget(Plan: plan));
            return;
        }

        // No plan and nothing to order: what is owed is already on the line, so there is nothing to press.
        if (space.Remainder is not { } remainder)
        {
            return;
        }

        _actionButton.Text = $"ORDER {Labels.Plural(space.Material).ToUpperInvariant()}";
        _actionButton.Visible = true;
        _pendingActionCommand = () => OrderRemainder(remainder);
    }

    /// <summary>
    /// The first press arms; the second starts the space. Accepted, the first batch is ordered on
    /// the next delivery (<see cref="_orderAfterPrepare"/>); refused, the kernel's sentence shows
    /// and the slot stays bare.
    /// </summary>
    private void OnPreparePressed(ExecutorId slot, string price)
    {
        if (!_prepareGate.Press())
        {
            _actionButton.Text = "CONFIRM PREPARE";
            return;
        }

        _actionButton.Text = $"PREPARE SPACE · {price}";
        if (_context is null)
        {
            return;
        }

        if (_context.Actions.Execute(new PrepareSpace(slot)) is CommandRefused refused)
        {
            ShowRefusal(Labels.Refusal(refused));
            return;
        }

        ShowRefusal(null);
        _orderAfterPrepare = slot;
    }

    /// <summary>
    /// Orders one batch of what the space owes, through the composer's own door with no slot, so it
    /// is an ordinary plan for the material (spec Decision 3) and never reads as the slot's
    /// construction. A refusal leaves the space preparing and ORDER offered again.
    /// </summary>
    private void OrderRemainder(OrderGoal remainder)
    {
        if (_context is null)
        {
            return;
        }

        var draft = _context.ComposeDraft(remainder.Goal, remainder.Destination, null);
        ShowRefusal(_context.Actions.PlanApproved(draft) is PlanApprovalRefused refused
            ? Labels.Refusal(refused)
            : null);
    }

    /// <summary>
    /// A built reactor's EMERGENCY SYNTHESIS (spec Decision 7): hidden where the projection offers
    /// none, and otherwise a row saying what one press makes, or why it cannot be pressed. One press
    /// and no second: the order is cut to what the hold's free input covers, and a second press
    /// while it runs is disabled by the projection's own <see cref="EmergencySynthesis.UnderWay"/>.
    /// </summary>
    private void Synthesis(WorldSnapshot snapshot, ExecutorState executor)
    {
        if (EmergencySynthesis.For(ShellContent.Catalog, Playing, snapshot, executor.Id) is not { } synthesis)
        {
            return;
        }

        var (text, color) = synthesis.Reason switch
        {
            SynthesisReason.Available => (
                $"{Units.FormatCompact(synthesis.Takes.Quantity)} {Labels.Item(synthesis.Takes.Item)} → "
                + $"{Units.FormatCompact(synthesis.Makes.Quantity)} {Labels.Item(synthesis.Makes.Item)}",
                ShellPalette.TextPrimary),
            SynthesisReason.UnderWay => ("SYNTHESIZING", ShellPalette.TextPrimary),
            SynthesisReason.ShortOfARun => (
                $"NEEDS {Units.FormatCompact(synthesis.PerRun.Quantity)} {Labels.Item(synthesis.PerRun.Item)}",
                ShellPalette.StateWarn),
            SynthesisReason.LineNotBuilt => ("LINE NOT BUILT", ShellPalette.StateWarn),
            _ => ($"UNWORDED REASON ({synthesis.Reason.ToString().ToUpperInvariant()})", ShellPalette.StateWarn),
        };
        Row("SYNTHESIS", text, color, null, new IconRef("item", synthesis.Makes.Item.Value));

        _actionButton.Text = synthesis.UnderWay ? "SYNTHESIZING" : "EMERGENCY SYNTHESIS";
        _actionButton.Disabled = synthesis.Order is null;
        _actionButton.Visible = true;
        if (synthesis.Order is { } order)
        {
            _pendingActionCommand = () =>
                ShowRefusal(_context?.Actions.Execute(order) is CommandRefused refused ? Labels.Refusal(refused) : null);
        }
    }
}
