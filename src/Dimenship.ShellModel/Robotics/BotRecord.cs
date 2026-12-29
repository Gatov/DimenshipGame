using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.ShellModel.Robotics;

/// <summary>
/// What a bot has done: the trips it flew and the kilograms it landed itself, added up from the trips the world keeps and
/// stored nowhere. Its own share and not the craft's, or the two bots of a crew would each be credited with the whole hold.
/// <para>
/// <b>A trip counts once its craft is home and unloaded.</b> Until the craft arrives the snapshot withholds what a field
/// trip will bring, and from then on it has the whole of it, so a trip counted while the bots still fly would tell how it
/// ends. One called back before it left was never flown. A trip that lost its crew counts for whoever stayed aboard, as any trip does.
/// </para>
/// </summary>
public sealed record BotRecord(int Trips, long Landed)
{
    public const string None = "NO TRIPS YET";

    public static BotRecord Of(WorldSnapshot snapshot, ContentCatalog catalog, BotId bot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);
        var trips = 0;
        long landed = 0;
        foreach (var mission in snapshot.Missions)
        {
            var place = MissionPhases.IsHome(mission.Phase) ? mission.Bots.ToList().IndexOf(bot) : -1;
            if (place < 0)
            {
                continue;
            }

            trips++;
            if (mission.Run is { } run && catalog.Item(run.Item) is { } item)
            {
                landed += item.WeightOf(run.LandedBy(place));
            }
        }

        return new BotRecord(trips, landed);
    }

    /// <summary><c>12 TRIPS · 28,400 kg</c>.</summary>
    public string Words => Trips == 0 ? None : $"{(Trips == 1 ? "1 TRIP" : $"{Trips} TRIPS")} · {ItemQuantity.Kilograms(Landed)}";
}
