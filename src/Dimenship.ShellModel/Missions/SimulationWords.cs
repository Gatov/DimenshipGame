using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Trips;
using Dimenship.ShellModel.Computing;

namespace Dimenship.ShellModel.Missions;

/// <summary>
/// Every word a simulation is told apart by (trip simulation spec, Decisions 7 to 11), in one place: the setup, the
/// replay, the report and the doors that open them all read these, so no screen can call a simulation a launch or a
/// virtual bot a bot by wording it itself. A simulation changes nothing in the world, and a player who took one for a
/// trip would wait for cargo that never lands.
/// <para>
/// <b>The bot a simulation flies is a virtual bot, in every word the player reads</b> (the owner's choice of
/// 2026-12-27, <c>docs/art/trip-simulation/notes.md</c>): <see cref="Virtual"/> on a chip beside its name, and after
/// its name where no chip can stand. "Copy" is left to the band's sentences, which say "virtual" before it, since two words
/// for one thing read as two things.
/// </para>
/// </summary>
public static class SimulationWords
{
    /// <summary>The setup's confirming command, where a launch has <c>CONFIRM LAUNCH</c>.</summary>
    public const string Run = "RUN SIMULATION";

    /// <summary>The sentence the setup carries in place of what a launch says will leave the hangar.</summary>
    public const string NothingIsSent = "Nothing is sent. Virtual copies of your bots fly a field a past trip found.";

    /// <summary>
    /// The same over a fight. It says that the copies are repaired, because a bot home from a fight is often not whole, and a player who took its copy for
    /// a broken one would not believe what the twenty say.
    /// </summary>
    public const string NothingIsSentToFight = "Nothing is sent. Virtual copies of your bots, repaired, fight twenty swarms of this site.";

    /// <summary>The feed's source line, where a trip's reads <c>RECONSTRUCTED FROM BOT LOGS</c>.</summary>
    public const string Source = "SIMULATED · NO CRAFT WAS SENT";

    /// <summary>The one word that marks a simulation: in a title, a header and the replay's row of controls.</summary>
    public const string Mark = "SIMULATION";

    /// <summary>Back from a simulation's replay to its setup, with the crew as it was.</summary>
    public const string ChangeCrew = "CHANGE CREW";

    /// <summary>The door: the computer's service button, and a past trip's link.</summary>
    public const string Simulate = "SIMULATE";

    /// <summary>The service's state while no trip has come home from a rock field or a fight, and why its button is off.</summary>
    public const string NoFieldYet = "NO FIELD YET";

    /// <inheritdoc cref="NoFieldYet"/>
    public const string NoFieldYetTip = "Fly a trip to a rock field first.";

    /// <summary>The computer's command while a simulation is open, wherever its trip is on screen.</summary>
    public const string Close = "CLOSE SIMULATION";

    /// <summary>The service's state while one is open.</summary>
    public const string Running = "RUNNING";

    /// <summary>
    /// What a trip's line in the log says in place of <see cref="Simulate"/> while the computer has no room for one. It gives no figures:
    /// they change every few ticks, and a log whose text is set again scrolls to its end and drops the link under the pointer.
    /// </summary>
    public const string Busy = "SIMULATE · COMPUTER BUSY";

    /// <summary>What a player can do to free some micro-cores, wherever something lacks them.</summary>
    public const string HoldAnOrder = "HOLD AN ORDER TO FREE SOME.";

    /// <summary>
    /// Why the buttons are off while the computer has no room for a simulation, with what would make some:
    /// <c>NEEDS 8 MICRO-CORES, 3.1 FREE. HOLD AN ORDER TO FREE SOME.</c>
    /// </summary>
    public static ServiceHold NoCoresFree(long needs, long free) => new(
        $"NEEDS {CoreText.Figure(needs)}, {CoreText.Reading(free)} FREE",
        $"NEEDS {CoreText.Figure(needs)} MICRO-CORES, {CoreText.Reading(free)} FREE. {HoldAnOrder}");

    /// <summary>The sentence under the setup's title, where a launch reads <c>Send the craft to the Shallow Rift</c>.</summary>
    public const string Headline = "Try a crew on a field you have seen";

    /// <summary>The same over a fight.</summary>
    public const string HeadlineOfAFight = "Try a crew against twenty swarms";

    /// <summary>The caption over how many of the twenty were won, where a rock field's reads <see cref="ThisField"/>.</summary>
    public const string FightsWon = "FIGHTS WON";

    /// <summary>How one fight came out, with every drone down.</summary>
    public const string Won = "WON";

    /// <summary>With somebody home and a drone left flying.</summary>
    public const string NotWon = "NOT WON";

    /// <summary>With nobody home of those that left.</summary>
    public const string CrewLost = "CREW LOST";

    /// <summary>The caption over the setup's list of bots, where a launch reads <c>IN HANGAR</c>: they are listed wherever they are.</summary>
    public const string YourBots = "YOUR BOTS";

    /// <summary>The chip beside a bot's name wherever a simulation names one: in a bay, a picker's row and the list of bots.</summary>
    public const string Virtual = "VIRTUAL";

    /// <summary>An empty bay that a bot could fill, where a launch reads <c>ADD A BOT</c>.</summary>
    public const string AddAVirtualBot = "ADD A VIRTUAL BOT";

    /// <summary>The setup's reading while no bay holds a bot: there is no trip to show yet.</summary>
    public const string NoBotAboard = "NO BOT ABOARD · FILL A BAY TO RUN";

    /// <summary>A bay's picker with nobody to list, and the list itself when the vessel has no bot for the work.</summary>
    public const string NoBotLeft = "NO BOT LEFT";

    /// <summary>Why a picker is empty while every bot for the work sits in a bay: a virtual bot is one of the player's, one each.</summary>
    public const string OneBotOneBay = "ONE BOT FILLS ONE BAY";

    /// <summary>The list of bots when the vessel has none for the field's work.</summary>
    public const string NoBotForTheField = "NO BOT FOR THIS FIELD";

    /// <summary>The caption over the setup's exact trip length, where a launch reads <c>TYPICAL TRIP</c>.</summary>
    public const string ThisField = "THIS FIELD";

    /// <summary>A program picker's note on the program the bay's virtual bot flies, when the real bot keeps another.</summary>
    public const string VirtualBotFlies = "THE VIRTUAL BOT FLIES THIS";

    /// <summary>The setup's title, <c>SIMULATION · SHALLOW RIFT</c>, where a launch names its pad.</summary>
    public static string Title(string site) => $"{Mark} · {site.ToUpperInvariant()}";

    /// <summary>
    /// A bot's virtual copy by name in running text, <c>HM-K8 (VIRTUAL)</c>, where no chip can stand: a report's line, a
    /// scene's reading. Nothing in a simulation is named as the bot itself.
    /// </summary>
    public static string Copy(string name) => $"{name} ({Virtual})";

    /// <summary>How many fly: <c>1 VIRTUAL BOT</c>, <c>2 VIRTUAL BOTS</c>.</summary>
    public static string Crew(int bots) => bots == 1 ? "1 VIRTUAL BOT" : $"{bots} VIRTUAL BOTS";

    /// <summary>The trip as flown, beside the simulation's own length: <c>AS FLOWN 3:37</c>.</summary>
    public static string AsFlown(long flown) => $"AS FLOWN {TripClock.Text(flown)}";

    /// <summary>
    /// The setup's line over the trip bar (Decision 8): who flies, how long they work, and what lands beside what the
    /// flown trip landed. <c>2 VIRTUAL BOTS · 1:39 AMONG THE ROCKS · LANDS 8,000 KG · AS FLOWN 8,000 KG</c>.
    /// </summary>
    public static string Line(int bots, long work, long landed, long flownLanded) =>
        $"{Crew(bots)} · {TripClock.Text(work)} AMONG THE ROCKS · LANDS {ItemQuantity.Digits(landed)} KG · AS FLOWN {ItemQuantity.Digits(flownLanded)} KG";

    /// <summary>The caption over the setup's list of fields: <c>FIELD · 2 PAST TRIPS</c>.</summary>
    public static string Fields(int trips) => trips == 1 ? "FIELD · 1 PAST TRIP" : $"FIELD · {trips} PAST TRIPS";

    /// <summary>A site's second detail line, where a launch gives the range a field may have: <c>9 ROCKS, AS FOUND</c>.</summary>
    public static string RocksAsFound(int rocks) => rocks == 1 ? "1 ROCK, AS FOUND" : $"{rocks} ROCKS, AS FOUND";

    /// <summary>The site's name over its drawing, which says whose field it is: <c>SHALLOW RIFT · THE FIELD OF T+04:31:02</c>.</summary>
    public static string FieldOf(string site, string launched) => $"{site.ToUpperInvariant()} · THE FIELD OF {launched}";

    /// <summary>Whose craft the bays are, in the craft's caption: <c>AS PAD 1 FLEW IT</c>.</summary>
    public static string FlewIt(string pad) => $"AS {pad} FLEW IT";

    /// <summary>A bay's second picker, which gives the real bot nothing: <c>BAY 2 · CHOOSE A PROGRAM FOR THE VIRTUAL BOT</c>.</summary>
    public static string ProgramPickerTitle(int bay) => $"BAY {bay} · CHOOSE A PROGRAM FOR THE VIRTUAL BOT";

    /// <summary>A program picker's note on the program the real bot keeps: <c>HM-K8 KEEPS THIS</c>.</summary>
    public static string Keeps(string bot) => $"{bot} KEEPS THIS";

    /// <summary>
    /// The report's first line: <c>SIMULATED 2:29 · AS FLOWN 3:37 · LANDED 8,000 KG · AS FLOWN 8,000 KG</c>. Both numbers
    /// of each pair and no verdict, as a trip's own comparison passes none (<see cref="MissionMonitorModel.Compared"/>).
    /// </summary>
    public static string Compared(long simulated, long flown, long landed, long flownLanded) =>
        $"SIMULATED {TripClock.Text(simulated)} · AS FLOWN {TripClock.Text(flown)}"
        + $" · LANDED {ItemQuantity.Digits(landed)} KG · AS FLOWN {ItemQuantity.Digits(flownLanded)} KG";

    /// <summary>How a fight came out, in one of three words.</summary>
    public static string Outcome(FieldRun run)
    {
        ArgumentNullException.ThrowIfNull(run);
        return run.Lost ? CrewLost : FightBill.IsWon(run) ? Won : NotWon;
    }

    /// <summary>How many drones were met: <c>1 DRONE</c>, <c>3 DRONES</c>.</summary>
    public static string Drones(int drones) => Plural(drones, "DRONE");

    /// <summary>How many of the twenty were won, the setup's reading: <c>14 OF 20</c>, or <c>– OF 20</c> with nobody aboard, when none was fought.</summary>
    public static string WonOf(int? won) => $"{(won is { } count ? $"{count}" : "–")} OF {SimulatedFights.Count}";

    /// <summary>The same of the crew as flown, beside it: <c>AS FLOWN 9</c>.</summary>
    public static string WonAsFlown(int won) => $"AS FLOWN {won}";

    /// <summary>
    /// A crew's twenty fights beside the crew as flown over the same twenty: <c>WON 14 OF 20, AS FLOWN 9 · 12 BOT PARTS BROKEN, AS FLOWN 18 · LANDED 9,600 KG,
    /// AS FLOWN 8,000 KG</c>. Both numbers and no verdict, as <see cref="Compared"/> has it, since which is worth more is the player's to say.
    /// </summary>
    public static string Totals(FightTotals crew, FightTotals flown) =>
        $"WON {crew.Won} OF {crew.Fights}, AS FLOWN {flown.Won} · {Cost(crew, flown)}";

    /// <summary>The same as the setup's line over the trip bar, whose reading beside it already says how many were won.</summary>
    public static string FightLine(int bots, FightTotals crew, FightTotals flown) => $"{Crew(bots)} · {Cost(crew, flown)}";

    /// <summary>
    /// One of the twenty, by its place from 0: <c>SWARM 4 OF 20 · 3 DRONES · WON, AS FLOWN CREW LOST · 2 BOT PARTS BROKEN, AS FLOWN 5 · …</c>.
    /// </summary>
    public static string OneOf(int swarm, int drones, string outcome, string asFlown, FightTotals crew, FightTotals flown) =>
        $"SWARM {swarm + 1} OF {SimulatedFights.Count} · {Drones(drones)} · {outcome}, AS FLOWN {asFlown} · {Cost(crew, flown)}";

    /// <summary>What fights broke, whom they lost and what they landed. Bots are left out where neither crew lost one: a zero beside a zero says nothing.
    /// The parts are said to be the bots', or a crew that is hurt more reads as one that did more to the drones.</summary>
    private static string Cost(FightTotals crew, FightTotals flown)
    {
        var lost = crew.BotsLost + flown.BotsLost > 0 ? $" · LOST {Plural(crew.BotsLost, "BOT")}, AS FLOWN {flown.BotsLost}" : "";
        return $"{Plural(crew.Broken, "BOT PART")} BROKEN, AS FLOWN {flown.Broken}{lost}"
               + $" · LANDED {ItemQuantity.Digits(crew.Landed)} KG, AS FLOWN {ItemQuantity.Digits(flown.Landed)} KG";
    }

    private static string Plural(int count, string one) => count == 1 ? $"1 {one}" : $"{count} {one}S";

    /// <summary>A fight's second detail line, where a rock field's gives its rocks: <c>20 SWARMS · 3 DRONES MET</c>. The rail cuts what is longer.</summary>
    public static string DronesMet(int drones) => $"{SimulatedFights.Count} SWARMS · {Drones(drones)} MET";

    /// <summary>The one real command a simulation offers: <c>GIVE BIG ROCKS FIRST TO HM-B3</c>.</summary>
    public static string Give(string program, string bot) => $"GIVE {program.ToUpperInvariant()} TO {bot}";

    /// <summary>Why a bot cannot be given a program now: <c>HM-B3 IS AWAY · PAD 1</c>.</summary>
    public static string IsAway(string bot, string place) => $"{bot} IS AWAY · {place}";
}
