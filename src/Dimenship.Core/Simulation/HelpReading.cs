using Dimenship.Core.Content;

namespace Dimenship.Core.Simulation;

/// <summary>What a room or an order waiting for goods can expect without the player; see <see cref="HelpReading"/>.</summary>
public enum HelpKind
{
    /// <summary>Nothing aboard means to bring it.</summary>
    Nobody,

    /// <summary>Something is making or gathering it, or means to and nothing more can be said.</summary>
    BeingMade,

    /// <summary>Nothing is making it, and some already made is going home to storage.</summary>
    OnTheWay,

    /// <summary>Whatever would bring it is stopped because storage is full.</summary>
    StorageFull,

    /// <summary>The rooms that would make it wait on each other, and nothing they do ends that.</summary>
    Loop,

    /// <summary>A room will come to it once it is done with something else.</summary>
    Behind,

    /// <summary>The reactors that would make it lack something themselves.</summary>
    Lacking,

    /// <summary>The reactors that would make it are stopped by a recipe the campaign has not opened.</summary>
    Locked,
}

/// <summary>
/// The help a room or an order can expect for what it waits for, and who the player should look at. The kernel answers
/// it because it takes the kernel's own tests of who makes what: worked out again from the snapshot by the words, the
/// two disagreed about a run or a program, and the screen named a room that was no help.
/// <para>
/// <paramref name="Facilities"/>: for <see cref="HelpKind.Loop"/> the rooms on it, in the order the sentence names them;
/// for <see cref="HelpKind.Behind"/>, <see cref="HelpKind.Lacking"/> and <see cref="HelpKind.Locked"/> the one the
/// reading is about; none otherwise. <paramref name="Items"/>: what the reactors make first (<see cref="HelpKind.Behind"/>;
/// none when it is one factory that is busy) or what they lack (<see cref="HelpKind.Lacking"/>); none otherwise.
/// </para>
/// <para>
/// Equal by what the lists hold and not by reference, so two snapshots of one world stay equal as records.
/// </para>
/// </summary>
public sealed record HelpReading(HelpKind Kind, IReadOnlyList<ExecutorId> Facilities, IReadOnlyList<ItemId> Items)
{
    internal HelpReading(HelpKind kind)
        : this(kind, Array.Empty<ExecutorId>(), Array.Empty<ItemId>())
    {
    }

    internal HelpReading(HelpKind kind, ExecutorId facility, IReadOnlyList<ItemId>? items = null)
        : this(kind, new[] { facility }, items ?? Array.Empty<ItemId>())
    {
    }

    /// <inheritdoc/>
    public bool Equals(HelpReading? other) =>
        other is not null && Kind == other.Kind && Facilities.SequenceEqual(other.Facilities) && Items.SequenceEqual(other.Items);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Kind);
        foreach (var facility in Facilities)
        {
            hash.Add(facility);
        }

        foreach (var item in Items)
        {
            hash.Add(item);
        }

        return hash.ToHashCode();
    }
}
