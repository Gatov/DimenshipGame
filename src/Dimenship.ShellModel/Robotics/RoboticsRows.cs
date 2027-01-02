using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Missions;

namespace Dimenship.ShellModel.Robotics;

/// <summary>
/// One line of the roster: a bot by name, an order for a new one (<paramref name="Order"/>), or the draft, which is neither.
/// <paramref name="Where"/> is where it is in words, <paramref name="Progress"/> an order's own progress, and
/// <paramref name="Frame"/> and <paramref name="Glyph"/> what it is built on and its small picture (<see cref="BotArt.Glyph"/>). <paramref name="Damage"/> is how much of a bot is broken, or null: a crew comes home
/// under its old names, and without a word here each would have to be opened to find the one to mend. Only a bot and the draft can be picked: an ordered bot is nobody yet.
/// </summary>
public sealed record RosterRow(BotId? Bot, OrderId? Order, ItemId Frame, string Glyph, string Name, string Where, string? Progress, bool Picked, string? Damage = null)
{
    public bool IsDraft => Bot is null && Order is null;
}

/// <summary>Where a bot is, in the words the roster, the card and the strip share.</summary>
public static class BotPlace
{
    public const string InHangar = "IN HANGAR";
    public const string AtFactory = "AT FACTORY";
    public const string BeingBuilt = "BEING BUILT";
    public const string Draft = "DRAFT";

    /// <summary>
    /// A bot in the hangar whose refit is ordered. The launch screen's rail says it too, as why the bot stays behind: with no reason on it
    /// it would read as free while no bay takes it.
    /// </summary>
    public const string WaitingForRefit = "WAITING FOR REFIT";

    /// <summary>
    /// Where <paramref name="bot"/> is. Its factory is asked before its refit's order, which can be gone for a few ticks while
    /// the bot is still on its way home and would then have it read as in the hangar.
    /// </summary>
    public static string Of(BotState bot, WorldSnapshot snapshot) =>
        bot.Factory is not null ? AtFactory
        : bot.Mission is { } trip ? $"AWAY · {Pad(trip, snapshot)}"
        : bot.RefitOrder is not null ? WaitingForRefit
        : InHangar;

    /// <summary>The pad a trip flew from, <c>PAD 1</c>.</summary>
    internal static string Pad(MissionId trip, WorldSnapshot snapshot) =>
        LaunchPads.NameOf(snapshot, snapshot.Missions.First(m => m.Id == trip).Dock);
}

/// <summary>One reading under the drawing: <c>HOLD</c>, <c>1,600 kg</c>.</summary>
public sealed record BotFigure(string Label, string Value);

/// <summary>One reading as the bot is drawn and as it would be with a fitting, <paramref name="Label"/> being the same as the card's.</summary>
public sealed record FigureChange(string Label, string Now, string With)
{
    public bool Changes => Now != With;
}

/// <summary>
/// What a build comes to, in words, in one order, so two builds can be set side by side. What a bot fights with is read only of one that has a weapon or
/// armour, and what it cuts only of one with no weapon: a miner's card has no row of nothings about a fight.
/// </summary>
public static class BotFigures
{
    /// <summary>
    /// The readings of a build. The hold is what the bot carries, said once and not again as what it does. A tick is a
    /// simulated second, so a cut and an acceleration are given by the second.
    /// </summary>
    public static IReadOnlyList<BotFigure> Of(BotReading reading)
    {
        ArgumentNullException.ThrowIfNull(reading);
        return Of(reading, cuts: Cuts(reading), fights: Fights(reading));
    }

    private static bool Cuts(BotReading reading) => reading.Weapon is null;

    private static bool Fights(BotReading reading) => reading.Weapon is not null || reading.Armour > 0;

    private static IReadOnlyList<BotFigure> Of(BotReading reading, bool cuts, bool fights)
    {
        var figures = new List<BotFigure>
        {
            new("SPACE", $"{ItemQuantity.Digits(reading.Used)} / {ItemQuantity.Digits(reading.Volume)}"),
            new("HOLD", ItemQuantity.Kilograms(reading.Hold)),
            new("POWER", (reading.Power > 0 ? "+" : string.Empty) + Units.FormatCompact(reading.Power)),
            new("MASS", ItemQuantity.Kilograms(reading.Mass)),
        };
        if (cuts)
        {
            figures.Add(new("CUTS", $"{ItemQuantity.Kilograms(reading.CutsPerTick)}/s"));
        }

        figures.Add(new("ACCELERATION", $"{OneDecimal(reading.Acceleration)} m/s²"));
        if (fights)
        {
            // A broken weapon keeps its range, at which its bot still circles, and fires nothing.
            var gun = reading.Weapon;
            figures.Add(new("DAMAGE", gun is null || reading.ToolIsBroken ? "0" : $"{gun.Damage} EVERY {gun.FireTicks} s"));
            figures.Add(new("RANGE", gun is null ? "0 m" : $"{Metres(gun.BestRange)} TO {Metres(gun.FarRange)} m"));
            figures.Add(new("ARMOUR", ItemQuantity.Digits(reading.Armour * 1000)));
        }

        return figures;
    }

    /// <summary>
    /// To the nearest tenth, a whole number without one. <see cref="Units.FormatCompact"/> keeps every digit there is, which an
    /// amount needs: a force over a mass seldom divides evenly, and its thousandths tell the player nothing.
    /// </summary>
    private static string OneDecimal(long milli)
    {
        var tenths = (milli + 50) / 100;
        return tenths % 10 == 0 ? $"{tenths / 10}" : $"{tenths / 10}.{tenths % 10}";
    }

    private static string Metres(long millimetres) => OneDecimal(millimetres);

    /// <summary>The same rows of both, those of either: a laser taken out for a gun is read by what it cut and by what the gun does.</summary>
    public static IReadOnlyList<FigureChange> Between(BotReading now, BotReading with)
    {
        var (cuts, fights) = (Cuts(now) || Cuts(with), Fights(now) || Fights(with));
        return Of(now, cuts, fights).Zip(Of(with, cuts, fights), (a, b) => new FigureChange(a.Label, a.Value, b.Value)).ToList();
    }

    /// <summary>Why a bot read so cannot do its work, in words, or null when it can.</summary>
    public static string? Lack(BotReading reading, ContentCatalog catalog) => Words(reading.LackAtItsWork(catalog), reading);

    /// <summary>The same of the work at one site, which may ask less of a bot than another: <see cref="BotReading.Lack(StratumDefinition)"/>.</summary>
    public static string? LackAt(StratumDefinition site, BotReading reading) => Words(reading.Lack(site), reading);

    private static string? Words(BotLack lack, BotReading reading) => lack == BotLack.None ? null : BotLackText.Of(lack, reading);
}

/// <summary>
/// One thing the picked socket could hold, a null <paramref name="Fitting"/> being nothing at all. <paramref name="InBox"/> is the
/// one the box beside the drawing shows, which on a bot with a refit planned is not the one it carries, and
/// <paramref name="Mark"/> says which of the two it is (<see cref="FittingWords.MarkOf"/>). A broken part in the box is not that part in the box: the row
/// is a new one to put in its place, which is how one socket is mended by itself. <paramref name="Figures"/> and <paramref name="LackWith"/> are what the bot would be with it, so a view
/// highlights a choice without asking the model for anything. <paramref name="Refusal"/> is why it may not go in, and
/// <see cref="RoboticsScreen.Take"/> will not take it then.
/// </summary>
public sealed record FittingChoice(
    FittingId? Fitting, string Label, bool InBox, string? Mark, IReadOnlyList<FigureChange> Figures, string? LackWith, string? Refusal)
{
    /// <summary>What the fitting can pass for (<see cref="FittingWords.Patterns"/>), or null for one that hides nothing.</summary>
    public string? Patterns { get; init; }
}

/// <summary>What the screen says beside the socket picked, and where there is nothing to pick one on.</summary>
public static class FittingWords
{
    public const string NoBots = "NO BOTS YET";
    public const string NoBotToFit = "NO BOT TO FIT";
    public const string PickABox = "PRESS A BOX BESIDE THE DRAWING TO SEE WHAT FITS IT";
    public const string Fitted = "FITTED";

    /// <summary>
    /// That a fitting is a disguise and what it can pass for, or null for any other (camouflage spec, Decision 6). Its readings alone
    /// would show what it costs a bot and nothing of what it is for.
    /// </summary>
    public static string? Patterns(ContentCatalog catalog, FittingId? fitting)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return fitting is { } id && catalog.Fitting(id) is { IsCamouflage: true }
            ? $"DISGUISE · PATTERNS: {string.Join(", ", catalog.Patterns.Select(p => p.Label.ToUpperInvariant()))}"
            : null;
    }

    /// <summary>
    /// The word on a choice's row: <see cref="Fitted"/> on the part the bot has, wherever its plan has got to, and
    /// <see cref="SocketBoxes.Planned"/> on what a refit is still to bring. A draft has what is in its boxes. An empty socket is
    /// no part and is never fitted, but it can be planned.
    /// </summary>
    /// <param name="broken">The box holds this very fitting, broken.</param>
    public static string? MarkOf(FittingId? fitting, bool inBox, bool carried, bool broken = false) =>
        broken ? SocketBoxes.IsBroken
        : inBox && !carried ? SocketBoxes.Planned
        : carried && fitting is not null ? Fitted
        : null;

    /// <summary>
    /// What the side panel says where it has no choices to list, or null when it has: how to get some, or why there are none.
    /// A bot nothing can be planned for says where it is, as its strip does, whether or not a box of it is picked.
    /// </summary>
    public static string? Hint(BotCard? card, IReadOnlyList<FittingChoice> choices) =>
        card is null ? NoBotToFit
        : choices.Count > 0 ? null
        : card.CanFit ? PickABox
        : card.Strip.Headline;

    /// <summary>What stands in the card's place when there is none: no bots, or how many are on their way.</summary>
    public static string NoCard(IReadOnlyList<RosterRow> roster)
    {
        ArgumentNullException.ThrowIfNull(roster);
        return roster.Count(row => row.Order is not null) switch
        {
            0 => NoBots,
            1 => "1 BOT IS BEING BUILT",
            var building => $"{building} BOTS ARE BEING BUILT",
        };
    }

    /// <summary>The command that takes a choice. The part the bot has is kept and not fitted: taking it drops the plan for its socket.</summary>
    public static string Command(FittingChoice choice) =>
        choice.Fitting is null ? "EMPTY THE SOCKET"
        : choice.Mark == SocketBoxes.IsBroken ? "REPLACE THE BROKEN ONE"
        : $"{(choice.Mark == Fitted ? "KEEP" : "FIT")} {choice.Label.ToUpperInvariant()}";

    /// <summary>
    /// Why a choice has no command, or null when it can be taken, exactly as <see cref="RoboticsScreen.Take"/> decides it: a
    /// command shown for any other would be a press that does nothing.
    /// </summary>
    public static string? Standing(FittingChoice choice) =>
        !choice.InBox ? choice.Refusal
        : choice.Mark == SocketBoxes.Planned ? choice.Fitting is null ? "PLANNED EMPTY" : SocketBoxes.Planned
        : choice.Fitting is null ? "THE SOCKET IS EMPTY" : "FITTED NOW";

    /// <summary><c>1,600 kg → 1,200 kg</c>, or the one value where the choice does not move it.</summary>
    public static string Reading(FigureChange figure) => figure.Changes ? $"{figure.Now} → {figure.With}" : figure.Now;
}

/// <summary>The words on the card's own controls, here because the demo's hints name them and its rehearsal presses them.</summary>
public static class CardWords
{
    public const string AutoFit = "AUTO FIT";
    public const string Frame = "FRAME";
    /// <summary>A bot's own button: a new bot like this one.</summary>
    public const string CreateCopy = "CREATE COPY";

    /// <summary>The same button's second press, asked for only where the first would lose a design the player has begun.</summary>
    public const string ReplaceDraft = "REPLACE THE DRAFT";

    /// <summary>The card's list of bots to be like: a draft becomes a copy of one, and a bot is refitted to be like it. Not <see cref="CreateCopy"/>, which starts another bot.</summary>
    public const string CopyFrom = "COPY FROM";

    /// <summary>Why a bot cannot be made like one on the other frame: a factory changes what is fitted and never the frame.</summary>
    public const string AnotherFrame = "ANOTHER FRAME";
    public const string Repair = "REPAIR";

    /// <summary><c>1 BROKEN PART</c>, or null for a bot with none.</summary>
    public static string? Damage(BotBuild build)
    {
        ArgumentNullException.ThrowIfNull(build);
        return build.Sockets.Count(s => s.Broken) switch
        {
            0 => null,
            1 => "1 BROKEN PART",
            var parts => $"{parts} BROKEN PARTS",
        };
    }
}

/// <summary>One program the bot on the card could keep.</summary>
public sealed record ProgramChoice(ProgramId Id, string Name, bool Kept);

/// <summary>
/// The card's program. <paramref name="Label"/> always has words, for a bot that keeps none too. CHANGE is offered while
/// <paramref name="CanChange"/>, among <paramref name="Choices"/>, and <paramref name="Why"/> says why not where the player
/// could expect it.
/// </summary>
public sealed record CardProgram(ProgramId? Id, string Label, bool CanChange, string? Why, IReadOnlyList<ProgramChoice> Choices);

/// <summary>One frame a draft can be built on.</summary>
public sealed record FrameChoice(ItemId Frame, string Label, bool Picked);

/// <summary>
/// One bot to copy: what a draft can be made, or a bot on the card be refitted to. <paramref name="Purpose"/> stands beside the name in
/// <see cref="Words"/>, because a name alone does not say which of three bots is the fighter. <paramref name="Refusal"/> is why the bot on the card
/// cannot be made like it, and null for a draft, which can be any of them.
/// </summary>
public sealed record CopyChoice(BotId Bot, string Name, string Purpose, string? Refusal = null)
{
    /// <summary><c>HM-K8 · MINING ROCKS</c>, and after it why not, where it cannot be taken.</summary>
    public string Words => Refusal is null ? $"{Name} · {Purpose}" : $"{Name} · {Purpose} · {Refusal}";
}

/// <summary>
/// One material an order takes: how much, and in <paramref name="Words"/> where it comes from, which <paramref name="Source"/>
/// gives the colour of.
/// </summary>
public sealed record SupplyLine(ItemId Item, string Amount, string Words, InputSource Source);

/// <summary>
/// The two-press button that places the order. <paramref name="Text"/> is what it reads at rest or while it is off, and
/// <paramref name="Confirm"/> once <paramref name="Armed"/>. <paramref name="Caution"/> stands under the confirming press and is
/// null at any other time.
/// </summary>
public sealed record OrderButton(string Text, string Confirm, bool Enabled, bool Armed, string? Caution);

/// <summary>
/// The strip under the drawing: the draft's cost, the refit planned, or why none can be.
/// <para>
/// <paramref name="Order"/> is the refit ordered and not done, drawn as any order's card is. Whether it can be held or cancelled
/// is that row's own to say (<see cref="OrderRow.Locked"/>). <paramref name="Button"/> is null with nothing to order, and
/// <paramref name="Refusal"/> why the order cannot be placed or was not, in the kernel's words.
/// </para>
/// <para>
/// <paramref name="Notes"/> say what will happen, what an ordered refit changes among it (<see cref="SocketBoxes.Changes"/>), and
/// <paramref name="Warnings"/> what may go wrong, the kernel's of its plan (<see cref="WaitText.Warnings"/>). Apart, because a warning is drawn in the colour it has at MAKE HERE and a note is not: in
/// one list, a factory that will never start the bot read as an aside about scrap.
/// </para>
/// <para>
/// <paramref name="CanRepair"/> is whether the build shown still has something broken that <see cref="RoboticsScreen.Repair"/> would plan whole.
/// </para>
/// </summary>
public sealed record CardStrip(
    string Headline, IReadOnlyList<SupplyLine> Takes, IReadOnlyList<string> Notes, IReadOnlyList<string> Warnings, string? Refusal,
    OrderButton? Button, OrderRow? Order, bool CanClear, bool CanRepair = false);

/// <summary>
/// Everything the card shows, of a bot or of the draft (<paramref name="Bot"/> null). The <paramref name="Picture"/>
/// (<see cref="BotArt.Picture(ContentCatalog, BotBuild)"/>), the boxes, the figures and <paramref name="Lack"/> are of the bot as planned; <paramref name="Purpose"/>, <paramref name="Program"/> and
/// <paramref name="Record"/> are of the bot as it is. <paramref name="Frames"/> is the draft's first row and empty for a bot, whose frame never
/// changes. <paramref name="Copies"/> are the bots a draft can be a copy of, and for a bot the others it can be refitted to be like, which is none
/// while nothing can be planned for it. <paramref name="CanFit"/> is false for a bot that is away or whose refit is
/// ordered: its boxes can be looked at, and nothing can be planned for it.
/// </summary>
public sealed record BotCard(
    BotId? Bot, string Name, ItemId Frame, string Picture, string FrameLabel, string Purpose, string Where, CardProgram Program, string? Record,
    IReadOnlyList<SocketBox> Boxes, IReadOnlyList<BotFigure> Figures, string? Lack,
    IReadOnlyList<FrameChoice> Frames, IReadOnlyList<CopyChoice> Copies, CardStrip Strip, bool CanFit)
{
    /// <summary>Whether <see cref="RoboticsScreen.CreateCopy"/> waits for its second press, which loses the draft.</summary>
    public bool CopyArmed { get; init; }

    public bool IsDraft => Bot is null;

    /// <summary>What COPY FROM does here. A draft takes everything of the other bot, and a refit its fittings alone.</summary>
    public string CopyFromHelp => IsDraft
        ? "Makes this new bot a copy of another one: its frame, fittings and program."
        : "Plans a refit that gives this bot another one's fittings.";

    /// <summary>What the next press of CREATE COPY does.</summary>
    public string CreateCopyHelp => CopyArmed
        ? "The new bot you were designing is lost."
        : "Starts a new bot with this one's frame, fittings and program.";
}
