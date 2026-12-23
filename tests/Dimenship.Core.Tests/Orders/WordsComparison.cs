using System.Text;
using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// The words of every wait read both ways, from the snapshot as the screen has them and from the kernel's own reading
/// of the help (<see cref="RoomState.Help"/>), and each pair that differs. It goes with the old words (one reading of a
/// room's wait plan, Task 6). It counts and never fails a session, because which of two sentences is right is for a
/// person to say.
/// <para>
/// Asked for by <see cref="Asked"/> in the environment, and off without it: reading every room twice after every tick
/// would push the Medium suite toward the two minutes CI allows.
/// </para>
/// </summary>
internal sealed class WordsComparison
{
    /// <summary>The environment variable that turns it on, set to anything.</summary>
    public const string Asked = "DIMENSHIP_COMPARE_WORDS";

    private const int Kept = 10;

    private readonly Dictionary<(string Old, string New), int> _kinds = new();
    private readonly List<string> _first = new();
    private long _read;

    public static WordsComparison? IfAsked() =>
        Environment.GetEnvironmentVariable(Asked) is { Length: > 0 } ? new WordsComparison() : null;

    /// <summary>
    /// Compares every room that lacks material, and every order whose goods for a slot are made and not in storage.
    /// Such a room with no help read is a difference too: worded by the new way alone, it would have nothing to say.
    /// </summary>
    public void Compare(int seed, WorldSnapshot snapshot, ContentCatalog catalog, string after)
    {
        foreach (var executor in snapshot.Executors)
        {
            if (executor.Room is not { } room)
            {
                continue;
            }

            if ((room.Wait == RoomWait.MissingMaterial) != (room.Help is not null))
            {
                Differs(seed, snapshot, after, executor.Id.Value, $"reads {room.Wait}", $"help {room.Help?.Kind.ToString() ?? "none"}");
            }

            if (room.Wait == RoomWait.MissingMaterial)
            {
                var old = WaitText.Reading(snapshot, catalog, executor.Id);
                var now = WaitText.FromHelp(snapshot, catalog, executor.Id);
                _read++;
                if (old != now)
                {
                    Differs(seed, snapshot, after, executor.Id.Value, $"{old.Text} [{old.Subject}]", $"{now.Text} [{now.Subject}]");
                }
            }
        }

        foreach (var order in snapshot.Orders)
        {
            if (order.Help is not null)
            {
                _read++;
                var (old, now) = (WaitText.Undelivered(order, snapshot, catalog), WaitText.FromHelp(order, catalog));
                if (old != now)
                {
                    Differs(seed, snapshot, after, $"order {order.Id}", old, now);
                }
            }
            else if (order is { State: Core.State.OrderState.Active, Held: false, Delivering: false }
                && order.Delivered < order.Goal.Quantity
                && (order.AssemblyTarget is not null || order.Destination is not null)
                && OrderList.For(snapshot, catalog).Single(r => r.Id == order.Id).Status is var status
                && status.StartsWith("WAITING: NONE IN STORAGE", StringComparison.Ordinal))
            {
                Differs(seed, snapshot, after, $"order {order.Id}", status, "help none");
            }
        }
    }

    private void Differs(int seed, WorldSnapshot snapshot, string after, string who, string old, string now)
    {
        var kind = (Tail(old), Tail(now));
        _kinds[kind] = _kinds.GetValueOrDefault(kind) + 1;
        if (_first.Count < Kept)
        {
            _first.Add($"seed {seed} t{snapshot.Tick} after {after}, {who}: {old} | {now}");
        }
    }

    /// <summary>What a sentence says of the help, without the item and the amount, so that one kind counts as one.</summary>
    private static string Tail(string sentence) =>
        sentence.LastIndexOf('·') is >= 0 and var at ? sentence[(at + 2)..] : sentence;

    public static string Report(IEnumerable<WordsComparison> sessions)
    {
        var all = sessions.ToList();
        var text = new StringBuilder();
        text.AppendLine($"words: {all.Sum(s => s._read):N0} waits read both ways in {all.Count} sessions, {all.Sum(s => s._kinds.Values.Sum()):N0} differ");
        foreach (var kind in all.SelectMany(s => s._kinds).GroupBy(k => k.Key).OrderByDescending(g => g.Sum(k => k.Value)))
        {
            text.AppendLine($"  {kind.Sum(k => k.Value):N0} x  {kind.Key.Old}  |  {kind.Key.New}");
        }

        foreach (var first in all.SelectMany(s => s._first).Take(4 * Kept))
        {
            text.AppendLine("  " + first);
        }

        return text.ToString();
    }
}
