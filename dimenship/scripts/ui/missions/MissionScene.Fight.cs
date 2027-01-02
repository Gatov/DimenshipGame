using System;
using Dimenship.Core.Content;
using Dimenship.Shell;
using Dimenship.ShellModel.Missions;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// What a trip to a swarm adds to the stage (drone swarm spec, Decision 16): the ring round the ship, both crews, each shot, each break and fall, and
/// the scrap left drifting. It draws a <see cref="FightPose"/> and works nothing out: who shot, who was hit and when anything broke is the run's.
/// </summary>
public sealed partial class MissionScene
{
    private readonly FightLayer _fight;

    /// <summary>The bound trip's fight, or null where none is or where the craft has yet to arrive and find it.</summary>
    private FightStage? Fight => _presented is { FieldSeen: true } ? _timeline?.Fight : null;

    /// <summary>The lane a viewer is on in a fight, a drone's too when the player picked it, and null in any other trip.</summary>
    private int? FightLane => Fight is { } fight && Canvas is { } canvas ? fight.LaneOn(Picked, _sinceArrival, canvas) : null;

    /// <summary>
    /// The fight at the presented moment, over the scene and the craft. It goes by the time since the craft arrived and not by the work alone: the
    /// last fall of a trip ends its work, and its ring would never be seen.
    /// </summary>
    private void PlaceFight()
    {
        _fight.Visible = Fight is not null;
        if (Fight is not { } fight)
        {
            return;
        }

        _fight.Stage = fight;
        _fight.Pose = fight.At(_sinceArrival);
        _fight.Fit = _fit;
        _fight.RasterPermille = _laid;
        _fight.Reads = Live;
        _fight.Simple = Simple;
        _fight.FlamePermille = _presented is { } moment ? StageMarks.FlamePermille(moment.PhasePermille) : 1000;
        _fight.QueueRedraw();
    }

    /// <summary>
    /// The layer a fight is drawn on, in its own colours and with no projection material, which paints everything one tint a node: which crew a
    /// flier and a shot are of is told by colour. The ring and the heaps are under the fliers, and shots and flashes over them.
    /// </summary>
    private sealed partial class FightLayer : Control
    {
        /// <summary>The sides of a bot and of a drone in scene units, the smaller one the drone's, so that a crew of two is found among eight.</summary>
        private const float BotSide = MissionGlyphs.MinerSide, DroneSide = 20f;

        /// <summary>The ring's dashes round the ship, and how much of each is drawn.</summary>
        private const int RingDashes = 72;

        private const float RingDrawn = 0.45f;

        /// <summary>How long the line of a shot is seen, in permille of its tick, and how wide it is and a wasted one is, in scene units.</summary>
        private const int ShotPermille = 700;

        private const float ShotWidth = 1.6f, WastedWidth = 0.8f;

        /// <summary>How far a flash's ring spreads, in scene units: from the flier's own edge to twice that for a break, and wider for a fall.</summary>
        private const float FlashFrom = 9f, BreakTo = 20f, FallTo = 34f;

        private Font? _font;

        public FightStage? Stage { get; set; }

        public FightPose? Pose { get; set; }

        public SceneFit Fit { get; set; }

        /// <summary>The scale the scene was last laid out at, which the glyphs are rasterised at: asked for at the scale of each frame, a zoom would make them anew all the way.</summary>
        public int RasterPermille { get; set; }

        /// <summary>Whether each drone's number and each bot's cargo are written: in a feed, whose report names them, and not on a card.</summary>
        public bool Reads { get; set; }

        /// <summary>Whether who still flies is a dot, and no shot or flash is drawn (<see cref="MissionScene.Simple"/>).</summary>
        public bool Simple { get; set; }

        /// <summary>How long a flame at full thrust is this moment, in permille of its full reach (<see cref="StageMarks.FlamePermille"/>).</summary>
        public int FlamePermille { get; set; } = 1000;

        private float PerUnit => Fit.Scale;

        private bool Close => DrawnClose(BotSide * RasterPermille / 1000f);

        public override void _Draw()
        {
            if (Stage is not { } stage || Pose is not { } pose || Fit.Scale <= 0f)
            {
                return;
            }

            DrawRing(On(stage.Ship), stage.Ring * PerUnit / 1000f);

            // Under every flier and every shot, so a flame hides nobody and no hit. None on a card, whose bots are dots.
            foreach (var bot in pose.Bots)
            {
                if (!Simple && bot.PushPermille > 0 && BotSide * PerUnit >= LocatorPx)
                {
                    DrawFlame(this, On(bot.At), Heading(bot.Nose), BotSide * PerUnit / 1000f, bot.PushPermille * FlamePermille / 1000f, strength: 1f);
                }
            }

            for (var i = 0; i < pose.Drones.Count; i++)
            {
                DrawDrone(pose.Drones[i], i + 1);
            }

            for (var i = 0; i < pose.Bots.Count; i++)
            {
                if (pose.Bots[i].Doing != FlierDoing.Aboard)
                {
                    DrawBot(pose.Bots[i], stage.WeaponOf(i));
                }
            }

            if (Simple)
            {
                return;
            }

            foreach (var shot in pose.Shots)
            {
                DrawShot(shot);
            }

            foreach (var flash in pose.Flashes)
            {
                DrawFlash(flash);
            }
        }

        /// <summary>
        /// The flier of <paramref name="lane"/> as it is drawn, in scene units and its own colour: the bots' lanes and then the drones', as a replay counts them. Null for a lane the
        /// trip has not, a bot aboard and a heap taken whole, which are not drawn at all.
        /// </summary>
        public (Vector2 At, float Side, Color Colour)? Flier(int lane)
        {
            if (Pose is not { } pose || lane < 0 || lane >= pose.Bots.Count + pose.Drones.Count)
            {
                return null;
            }

            var drone = lane >= pose.Bots.Count;
            var flier = drone ? pose.Drones[lane - pose.Bots.Count] : pose.Bots[lane];
            var down = flier.Doing == FlierDoing.Down;
            return flier.Doing == FlierDoing.Aboard || (drone && down && flier.FullPermille <= 0)
                ? null
                : (new Vector2(flier.At.X / 1000f, flier.At.Y / 1000f), drone ? DroneSide : BotSide,
                    down ? ShellPalette.Wreck : drone ? ShellPalette.Drone : ShellPalette.Projection);
        }

        /// <summary>How far the drones see everybody, broken into dashes: a border somebody watches and nothing that stands there.</summary>
        private void DrawRing(Vector2 ship, float radius)
        {
            const float step = Mathf.Tau / RingDashes;
            for (var i = 0; i < RingDashes; i++)
            {
                DrawArc(ship, radius, i * step, (i + RingDrawn) * step, 4, ShellPalette.DroneRing, 1f, antialiased: true);
            }
        }

        private void DrawDrone(FlierPose drone, int number)
        {
            // A heap goes as it is taken, and one taken whole is gone.
            var down = drone.Doing == FlierDoing.Down;
            if (down && drone.FullPermille <= 0)
            {
                return;
            }

            var colour = down ? ShellPalette.Wreck : ShellPalette.Drone;
            DrawFlier("drone", drone, down ? DroneSide * (0.5f + (drone.FullPermille / 2000f)) : DroneSide, colour);
            Write($"{number}", On(drone.At), DroneSide, colour);
        }

        private void DrawBot(FlierPose bot, FittingId? weapon)
        {
            var down = bot.Doing == FlierDoing.Down;
            var colour = down ? ShellPalette.Wreck : ShellPalette.Projection;
            var close = Close && DrawGlyph("hauler_body", On(bot.At), Heading(bot.Nose), BotSide * PerUnit, ShellPalette.BotBody);
            DrawFlier(close ? "hauler_lines" : "hauler", bot, BotSide, colour);

            if (Simple && !down)
            {
                return;
            }

            // The gun is over the hull and turns by itself, since the hull points where it is pushed. One with no drawing of its own is any gun.
            var turned = bot.Aim is { } aim ? (float)Math.Atan2(aim.Y, aim.X) : Heading(bot.Nose);
            if (!close || weapon is not { } gun || !DrawGlyph($"{gun}", On(bot.At), turned, BotSide * PerUnit, colour))
            {
                DrawGlyph("turret", On(bot.At), turned, BotSide * PerUnit, colour);
            }

            if (down || !Reads || bot.FullPermille <= 0 || BotSide * PerUnit < LocatorPx)
            {
                return;
            }

            var (width, height) = (BotSide * 0.83f * PerUnit, Math.Max(2f, 1.7f * PerUnit));
            var corner = On(bot.At) + new Vector2(-width / 2f, BotSide * 0.65f * PerUnit);
            DrawRect(new Rect2(corner, width, height), ShellPalette.BorderCard);
            DrawRect(new Rect2(corner, width * bot.FullPermille / 1000f, height), bot.FullPermille >= 1000 ? ShellPalette.StateOk : ShellPalette.Projection);
        }

        /// <summary>One flier turned to its nose, or a dot in its colour where the glyph would be too small to tell from another, and on a card.</summary>
        private void DrawFlier(string glyph, FlierPose flier, float side, Color colour)
        {
            var at = On(flier.At);
            if (Simple && flier.Doing != FlierDoing.Down)
            {
                DrawCircle(at, 2.4f, colour, antialiased: true);
            }
            else if (!DrawGlyph(glyph, at, Heading(flier.Nose), side * PerUnit, colour))
            {
                const float reach = 3f;
                DrawTextureRect(SoftDots.Speck, new Rect2(at - new Vector2(reach, reach), new Vector2(reach, reach) * 2f), false, colour);
            }
        }

        /// <summary>Draws a glyph <paramref name="pixels"/> across, and answers whether it did: one too small to be read, or with no drawing, is left out.</summary>
        private bool DrawGlyph(string glyph, Vector2 at, float heading, float pixels, Color colour)
        {
            if (pixels < LocatorPx || MissionArtLibrary.GlyphTexture(glyph, Raster(pixels)) is not { } texture)
            {
                return false;
            }

            DrawSetTransform(at, heading);
            DrawTextureRect(texture, new Rect2(-pixels / 2f, -pixels / 2f, pixels, pixels), false, colour);
            DrawSetTransform(Vector2.Zero);
            return true;
        }

        /// <summary>The scale to rasterise a glyph at that is now <paramref name="pixels"/> across, in permille of the square a bot is drawn in.</summary>
        private int Raster(float pixels) => Mathf.CeilToInt(pixels / PerUnit * RasterPermille / MissionGlyphs.MinerSide);

        /// <summary>The way a flier is turned, part way from one tick's thrust to the next by the shorter way round.</summary>
        private static float Heading(FlierNose nose) => (float)StageMarks.Turn(
            Math.Atan2(nose.From.Y, nose.From.X), Math.Atan2(nose.To.Y, nose.To.X), nose.Permille);

        /// <summary>A shot as a line that is there at once and thins out in its tick; one that did nothing is a thin one that ends in no flare.</summary>
        private void DrawShot(ShotPose shot)
        {
            if (shot.AgePermille >= ShotPermille)
            {
                return;
            }

            var left = 1f - (shot.AgePermille / (float)ShotPermille);
            var (from, to) = (On(shot.From), On(shot.To));
            var colour = shot.ByDrone ? ShellPalette.Drone : ShellPalette.CutBeam;
            var strength = left * (shot.Told ? 1f : 0.4f);
            DrawLine(from, to, new Color(colour, colour.A * strength), Mathf.Max(1f, (shot.Told ? ShotWidth : WastedWidth) * PerUnit), antialiased: true);

            if (shot.Told)
            {
                var reach = new Vector2(1f, 1f) * 5f * PerUnit;
                DrawTextureRect(SoftDots.Glow, new Rect2(to - reach, reach * 2f), false, new Color(colour, colour.A * left));
            }
        }

        private void DrawFlash(FlashPose flash)
        {
            var age = flash.AgePermille / 1000f;
            var colour = flash.Kind switch
            {
                FlashKind.Broken => ShellPalette.StateWarn,
                FlashKind.BotDown => ShellPalette.StateFault,
                _ => ShellPalette.CutSpark,
            };
            var reach = Mathf.Lerp(FlashFrom, flash.Kind == FlashKind.Broken ? BreakTo : FallTo, age) * PerUnit;
            DrawArc(On(flash.At), reach, 0f, Mathf.Tau, 32, new Color(colour, colour.A * (1f - age)), Mathf.Max(1f, 1.5f * PerUnit), antialiased: true);
        }

        /// <summary>A drone's number beside it, which the report and the lanes call it by; left off where it would be a smear.</summary>
        private void Write(string text, Vector2 at, float side, Color colour)
        {
            var letters = Math.Min(MostWeightPx, Mathf.RoundToInt(WeightSize * 1.4f * PerUnit));
            if (!Reads || letters < LeastWeightPx)
            {
                return;
            }

            _font ??= GetThemeFont("font", ShellTheme.Value);
            var foot = at + new Vector2(side * 0.55f * PerUnit, (-side * 0.35f * PerUnit) + (letters * 0.4f));
            DrawStringOutline(_font, foot, text, HorizontalAlignment.Left, -1, letters, 5, ShellPalette.RockBody);
            DrawString(_font, foot, text, HorizontalAlignment.Left, -1, letters, colour);
        }

        private Vector2 On(StagePoint point) => MissionScene.Stage(Fit, new Vector2(point.X / 1000f, point.Y / 1000f));
    }
}
