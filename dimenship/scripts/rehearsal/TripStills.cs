using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Trips;
using Dimenship.Shell;
using Dimenship.ShellModel.Missions;
using Dimenship.Ui;
using Godot;

namespace Dimenship.Rehearsal;

/// <summary>
/// Saves a trip as pictures, the feed over a card, so how it looks can be judged and compared without playing the
/// game to it. Started only by <c>-- --trip-stills DIR [SITE] [EVERY [FROM TO [HEIGHT]]]</c>: the site's id, or the evidence
/// trip's with none, then three numbers in permille of the work, and the feed's height in pixels, as a dragged console would have it.
/// <para>
/// The trip is written here and not played: a mission under way is a record, and the feed draws whatever record it is handed. A
/// field's is flown by two bots on the first field there is, and its run is on the record from its arrival only, as a snapshot has it:
/// handed over before, the picture of the flight out would be one the game never shows.
/// It needs a window, because a headless Godot draws nothing.
/// </para>
/// </summary>
public sealed partial class TripStills : Control
{
    public const string Argument = "--trip-stills";

    private const int DefaultFeedHeight = 260, CardSide = 180;

    /// <summary>Frames enough, at sixty a second or fewer, for the feed's scene to come up and cool: the first picture is not of its reveal.</summary>
    private const int RevealFrames = (ScanReveal.Ms + ScanReveal.CoolMs) * 60 / 1000 + 10;

    /// <summary>The seed of the field, and how many bots fly it.</summary>
    private const ulong Seed = 1;
    private const int Crew = 2;

    private static readonly StratumId Corridor = new("native_day_behind");
    private static readonly ItemId Surveyor = new("surveyor"), Hauler = new("hauler");
    private static readonly ExecutorId Dock = new("dock_a");

    private readonly string _folder;
    private readonly StratumId _site;
    private readonly int _every, _from, _to, _feedHeight;

    /// <summary>A run from the words after the switch: the folder, a site if the next is no number, then the numbers, any of which may be left off.</summary>
    public TripStills(IReadOnlyList<string> words)
    {
        int Word(int at, int otherwise) => at < words.Count && int.TryParse(words[at], out var value) && value >= 0 ? value : otherwise;
        var named = words.Count > 1 && !int.TryParse(words[1], out _);
        var first = named ? 2 : 1;
        _folder = words[0];
        _site = named ? new StratumId(words[1]) : Corridor;
        (_every, _from, _to) = (Math.Max(1, Word(first, 10)), Word(first + 1, 0), Math.Min(1000, Word(first + 2, 1000)));
        _feedHeight = Math.Max(1, Word(first + 3, DefaultFeedHeight));
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    public override async void _Ready()
    {
        Directory.CreateDirectory(_folder);
        Theme = ShellTheme.Build();
        AddChild(new ColorRect { Color = ShellPalette.BgPanel, Size = GetViewportRect().Size });

        var site = ShellContent.Catalog.Stratum(_site);
        if (site is null)
        {
            GD.PrintErr($"{Argument}: there is no site {_site}");
            GetTree().Quit(2);
            return;
        }

        var feed = new MissionFeedView(ShellContent.Catalog);
        AddChild(feed);

        // Sized once it is in the tree and not before: its strips have no height until the theme reaches them.
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        feed.Size = new Vector2(GetViewportRect().Size.X, _feedHeight);

        // A purpose's own set, as AUTO FIT fits it, or the corridor's stills would be of a bot with nothing to hide it.
        var purpose = ShellContent.Catalog.Purpose(site.Purpose!.Value)!;
        var frame = site.Field is null ? Surveyor : Hauler;
        var build = purpose.BasicSets.Single(set => set.Frame == frame);
        var run = site.Field is null ? null : Fly(site, purpose.Id, build);
        var work = SiteWork.Of(site, run);
        var moments = new[] { (MissionPhase.Outbound, 500), (MissionPhase.Outbound, 900) }
            .Concat(Enumerable.Range(0, Math.Max(0, (_to - _from) / _every) + 1).Select(i => (MissionPhase.Working, Math.Min(_from + (i * _every), 999))))
            .Append((MissionPhase.Inbound, 150)).Append((MissionPhase.Delivered, 999));

        var number = 0;
        foreach (var (phase, permille) in moments)
        {
            var length = phase == MissionPhase.Working ? work.WorkTicks : site.TransitTicks;
            const long ends = 10_000;
            var mission = new MissionState(
                new MissionId(1), _site, Dock, site.Kind, phase, ends - length - site.TransitTicks, ends,
                Array.Empty<ItemAmount>(), run?.Bays.ToArray() ?? new[] { 1 }, new StorageId("main_hold"), work,
                Run: MissionPhases.HasArrived(phase) ? run : null)
            {
                Builds = Enumerable.Repeat(build, run?.Bots.Count ?? 1).ToArray(),
                FieldSeed = run is null ? null : Seed,
            };
            var milli = ((ends - length) * 1000) + (length * permille);
            feed.Show("DOCK A", mission, Array.Empty<ReportLine>(), null, null);

            // Until the camera is where it is going: fewer, and the picture is of the way there.
            for (var i = 0; i < 60; i++)
            {
                feed.Frame(0.1, milli / 1000, (int)(milli % 1000), 0, 0);
            }

            // A new one for each moment, since a card is drawn again only a step of real time later.
            var card = new MissionCard(ShellContent.Catalog, new FeedKey(Dock), "DOCK A")
            {
                Position = new Vector2(0, _feedHeight + 10), Size = new Vector2(CardSide, CardSide),
            };
            AddChild(card);
            card.SetSide(CardSide);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            card.Show(new MonitorFeed(new FeedKey(Dock), mission, FeedAttention.None), milli / 1000);

            for (var i = 0; i < (number == 0 ? RevealFrames : 2); i++)
            {
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            }

            GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_folder, $"{number++:000}-{phase}-{permille:0000}.png"));
            card.QueueFree();
        }

        GD.Print($"{number} stills in {_folder}");
        GetTree().Quit();
    }

    /// <summary>The trip of a crew of <paramref name="build"/>s on the catalog's first program for <paramref name="purpose"/>.</summary>
    private static FieldRun Fly(StratumDefinition site, PurposeId purpose, BotBuild build)
    {
        var catalog = ShellContent.Catalog;
        var program = catalog.FirstProgramFor(ProgramFor.OfPurpose(purpose))!;
        return FieldRun.Of(
            site, catalog.Facility(new FacilityArchetypeId("mission_dock")), Enumerable.Repeat(new CrewMember(build, program), Crew).ToList(), catalog, Seed);
    }
}
