using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Trips;
using Dimenship.Shell;
using Dimenship.ShellModel.Demo;
using Dimenship.ShellModel.Missions;
using Dimenship.Ui;
using Godot;

namespace Dimenship.Rehearsal;

/// <summary>
/// Saves the evidence trip as pictures, the feed over a card, so how it looks can be judged and compared without playing the
/// demo to it. Started only by <c>-- --trip-stills DIR [EVERY [FROM TO [HEIGHT]]]</c>, the first three in
/// permille of the work and the last the feed's height in pixels, as a dragged console would have it.
/// <para>
/// The trip is written here and not played: a mission under way is a record, and the feed draws whatever record it is handed.
/// It needs a window, because a headless Godot draws nothing.
/// </para>
/// </summary>
public sealed partial class TripStills : Control
{
    public const string Argument = "--trip-stills";

    private const int DefaultFeedHeight = 260, CardSide = 180;

    private static readonly StratumId Site = new("native_day_behind");
    private static readonly ItemId Frame = new("surveyor");

    private readonly string _folder;
    private readonly int _every, _from, _to, _feedHeight;

    /// <summary>A run from the words after the switch: the folder, then the numbers, any of which may be left off.</summary>
    public TripStills(IReadOnlyList<string> words)
    {
        int Word(int at, int otherwise) => at < words.Count && int.TryParse(words[at], out var value) && value >= 0 ? value : otherwise;
        (_folder, _every, _from, _to) = (words[0], Math.Max(1, Word(1, 10)), Word(2, 0), Math.Min(1000, Word(3, 1000)));
        _feedHeight = Math.Max(1, Word(4, DefaultFeedHeight));
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    public override async void _Ready()
    {
        Directory.CreateDirectory(_folder);
        Theme = ShellTheme.Build();
        AddChild(new ColorRect { Color = ShellPalette.BgPanel, Size = GetViewportRect().Size });

        var site = ShellContent.Catalog.Stratum(Site)!;
        var feed = new MissionFeedView(ShellContent.Catalog);
        AddChild(feed);

        // Sized once it is in the tree and not before: its strips have no height until the theme reaches them.
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        feed.Size = new Vector2(GetViewportRect().Size.X, _feedHeight);
        var card = new MissionScene { Traced = false, Position = new Vector2(0, _feedHeight + 10), Size = new Vector2(CardSide, CardSide) };
        AddChild(card);

        // The story's own set, as AUTO FIT fits it, or the stills would be of a bot with nothing to hide it.
        var build = ShellContent.Catalog.Purpose(site.Purpose!.Value)!.BasicSets.Single(set => set.Frame == Frame);
        card.Bind(site, DemoTimelines.For(Site, null, BotReading.Of(ShellContent.Catalog, build).HasCamouflage)!, null);

        var work = SiteWork.Of(site, null);
        var moments = new[] { (MissionPhase.Outbound, 500), (MissionPhase.Outbound, 900) }
            .Concat(Enumerable.Range(0, Math.Max(0, (_to - _from) / _every) + 1).Select(i => (MissionPhase.Working, Math.Min(_from + (i * _every), 999))))
            .Append((MissionPhase.Inbound, 150)).Append((MissionPhase.Delivered, 999));

        var number = 0;
        foreach (var (phase, permille) in moments)
        {
            var length = phase == MissionPhase.Working ? work.WorkTicks : site.TransitTicks;
            const long ends = 10_000;
            var mission = new MissionState(
                new MissionId(1), Site, new ExecutorId("dock_a"), default, phase, ends - length - site.TransitTicks, ends,
                Array.Empty<ItemAmount>(), new[] { 1 }, new StorageId("main_hold"), work) { Builds = new[] { build } };
            var milli = ((ends - length) * 1000) + (length * permille);
            feed.Show("DOCK A", mission, Array.Empty<ReportLine>(), null, null);
            for (var i = 0; i < 12; i++)
            {
                feed.Frame(0.1, milli / 1000, (int)(milli % 1000), 0);
            }

            if (TripClock.Of(mission, site, milli / 1000, (int)(milli % 1000)) is { } moment)
            {
                card.Present(moment, CraftShift.Of(moment), 0);
                card.Crop = card.WindowFor(card.Size);
            }

            for (var i = 0; i < (number == 0 ? 40 : 2); i++)
            {
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            }

            GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_folder, $"{number++:000}-{phase}-{permille:0000}.png"));
        }

        GD.Print($"{number} stills in {_folder}");
        GetTree().Quit();
    }
}
