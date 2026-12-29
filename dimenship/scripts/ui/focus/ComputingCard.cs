using System;
using Dimenship.Core.Simulation;
using Dimenship.Shell;
using Dimenship.ShellModel.Computing;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The vessel's computer: how busy it is, now and over the last ten minutes, what that draws, and what it offers
/// (<c>docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md</c>, Decision 9, on the card of
/// <c>docs/superpowers/specs/2026-12-26-central-computing-card-design.md</c>). Placed like every other card and edgeless as the power core is, since
/// no line carries anything to or from it. It is never unbuilt, and never fades.
/// <para>
/// Every word on it is <see cref="ComputingReport"/>'s, which the inspector's panel reads too, so the two cannot name a figure or a
/// service differently, and both are read again on every snapshot. <b>The figure moves while the game is paused and the chart does not</b>:
/// a simulation opened then is in use at once, and has been for no time yet.
/// </para>
/// <para>
/// A header and four rows, which is all a cell has room for: a card that outgrew its cell would stand on the ends of the lines
/// under it. A third service needs another answer.
/// </para>
/// </summary>
public sealed partial class ComputingCard : NodeCard
{
    /// <summary>Wide enough for "104%" at <see cref="ShellPalette.FontMicro"/>, so the chart keeps its length when the figure gains a digit.</summary>
    private const int PercentWidth = 30;

    private readonly Func<WorldSnapshot, ComputingReport?> _read;
    private readonly Func<BusyChart> _busy;
    private ComputingReport _report;
    private BusyChartView _chart = null!;
    private Label _percent = null!;
    private Label _power = null!;
    private IconRow[] _services = [];

    /// <param name="read">The report as a snapshot has it.</param>
    /// <param name="busy">The chart of the world in play, asked each time because another world has another.</param>
    public ComputingCard(ComputingReport report, string badge, Func<WorldSnapshot, ComputingReport?> read, Func<BusyChart> busy)
        : base(
            new GraphSelection(GraphNodeKind.Computing, ComputingServices.NodeId),
            ComputingReport.Title,
            badge,
            ComputingServices.Icon.Name)
    {
        _report = report;
        _read = read;
        _busy = busy;
    }

    protected override void BuildBody(VBoxContainer column)
    {
        // As a facility's card stands its rows: at the resting gap four of them make the frame outgrow its cell.
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);

        // The chart is as tall as the figure beside it, and asks for nothing: a row's height is all the cell can spare.
        var busy = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        busy.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        column.AddChild(busy);
        _chart = new BusyChartView();
        busy.AddChild(_chart);
        _percent = new Label
        {
            CustomMinimumSize = new Vector2(PercentWidth, 0),
            HorizontalAlignment = HorizontalAlignment.Right,
            ThemeTypeVariation = ShellTheme.Value,
        };
        _percent.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        busy.AddChild(_percent);

        _power = Row(column, ShellPalette.TextDim, reading: true);

        // A service that can do nothing now is there to be seen and not to be read as working: faint, as an absent
        // value is everywhere else, and in ordinary text while it can be pressed or is at work.
        _services = new IconRow[_report.Services.Count];
        for (var i = 0; i < _services.Length; i++)
        {
            var service = _report.Services[i];
            _services[i] = Row(column, service.Icon.Domain, Colour(service));
        }
    }

    /// <summary>
    /// Writes the report onto the rows. Written here and not in <see cref="BuildBody"/>, because a row's label exists only
    /// once the row is ready; a text or an icon set again to what it is costs nothing.
    /// </summary>
    public override void Refresh(WorldSnapshot snapshot)
    {
        // A vessel's services are a fixed list, so the rows stay as they were built.
        _report = _read(snapshot) ?? _report;

        // A figure in the title colour, as the power card's draw is, and in the warning colour with more in use than there is: rooms
        // are then waiting for it.
        var level = _report.IsOver ? ShellPalette.StateWarn : ShellPalette.TextTitle;
        Status(ComputingReport.UseCaption, _report.CardUse, level);
        _chart.Show(_busy());
        _percent.Text = _report.Percent;
        ShellTheme.Tint(_percent, _report.IsOver ? ShellPalette.StateWarn : ShellPalette.TextPrimary);
        _power.Text = _report.CardPower;

        var services = _report.Services;
        for (var i = 0; i < _services.Length; i++)
        {
            _services[i].Set(services[i].Icon.Name, services[i].CardLine);
            _services[i].Tint(Colour(services[i]));
        }
    }

    private static Color Colour(ComputingService service) => service.IsLit ? ShellPalette.TextPrimary : ShellPalette.TextFaint;
}
