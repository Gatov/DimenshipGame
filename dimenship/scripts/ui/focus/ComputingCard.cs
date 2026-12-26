using Dimenship.Core.Simulation;
using Dimenship.Shell;
using Dimenship.ShellModel.Computing;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The vessel's computer, as a nameplate: what the machine is and what it offers
/// (<c>docs/superpowers/specs/2026-12-26-central-computing-card-design.md</c>, Decision 4). Placed like every other card
/// and edgeless as the power core is, since no line carries anything to or from it.
/// <para>
/// Every word on it is <see cref="ComputingReport"/>'s, which the inspector's panel reads too, so the two cannot name a
/// figure or a service differently. Nothing on it is read from a snapshot: no tick knows the computer is there, so it
/// carries no meter, no gauge and nothing that would promise a reading that moves. It is never unbuilt, and never fades.
/// </para>
/// <para>
/// A header and three rows, one fewer than the power card: a cell has room for a header and four, and a card that outgrew
/// its cell would stand on the ends of the lines under it. A third service takes the last row; a fourth needs another answer.
/// </para>
/// </summary>
public sealed partial class ComputingCard : NodeCard
{
    private readonly ComputingReport _report;
    private Label _power = null!;
    private IconRow[] _services = [];

    public ComputingCard(ComputingReport report, string badge)
        : base(
            new GraphSelection(GraphNodeKind.Computing, ComputingServices.NodeId),
            ComputingReport.Title,
            badge,
            ComputingServices.Icon.Name)
    {
        _report = report;
    }

    protected override void BuildBody(VBoxContainer column)
    {
        _power = Row(column, ShellPalette.TextDim, reading: true);

        // A service that is not installed is there to be seen and not to be read as working: faint, as an absent
        // value is everywhere else, and in ordinary text the day it is ready.
        _services = new IconRow[_report.Services.Count];
        for (var i = 0; i < _services.Length; i++)
        {
            var service = _report.Services[i];
            _services[i] = Row(
                column, service.Icon.Domain, service.Installed ? ShellPalette.TextPrimary : ShellPalette.TextFaint);
        }
    }

    /// <summary>
    /// Writes the report onto the rows. The snapshot is not read: the card is told to refresh with every other, and what
    /// it shows is the scenario's. Written here and not in <see cref="BuildBody"/>, because a row's label exists only
    /// once the row is ready; a text or an icon set again to what it is costs nothing.
    /// </summary>
    public override void Refresh(WorldSnapshot snapshot)
    {
        // A figure in the title colour, as the power card's draw: a reading, and nothing here is a state.
        Status(ComputingReport.ComputeCaption, _report.CardCompute, ShellPalette.TextTitle);
        _power.Text = _report.CardPower;

        for (var i = 0; i < _services.Length; i++)
        {
            var service = _report.Services[i];
            _services[i].Set(service.Icon.Name, service.CardLine);
        }
    }
}
