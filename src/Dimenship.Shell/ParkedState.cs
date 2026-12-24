namespace Dimenship.Shell;

/// <summary>What a piece of parked state speaks of, and so when it is dropped.</summary>
public enum ParkedLifetime
{
    /// <summary>The world being played: its ids, its missions, its programs. Dropped when another world takes its place.</summary>
    World,

    /// <summary>The player at the screen: a camera, a log's level. Kept until the shell closes.</summary>
    Session,
}

/// <summary>
/// State a view leaves behind because the view is freed when another takes its zone. Every kind states its lifetime, and
/// one that does not will not compile: a world's state kept past its world carries that world's ids into the next, where
/// a mission or an order of the same number is another one.
/// </summary>
public interface IParked
{
    static abstract ParkedLifetime Lifetime { get; }
}

/// <summary>
/// What the shell's views have parked, one entry a type. Replacing the world drops every entry that speaks of it without
/// naming one (<see cref="DropWorld"/>), so a new kind needs no second place to be remembered in. Never saved.
/// </summary>
public sealed class ParkedState
{
    private readonly Dictionary<Type, (ParkedLifetime Lifetime, object Value)> _entries = new();

    /// <summary>What is parked, or null when nothing of the kind is.</summary>
    public T? Find<T>() where T : class, IParked =>
        _entries.TryGetValue(typeof(T), out var entry) ? (T)entry.Value : null;

    /// <summary>What is parked, made and parked now when nothing is.</summary>
    public T Get<T>(Func<T> make) where T : class, IParked
    {
        ArgumentNullException.ThrowIfNull(make);
        if (Find<T>() is { } parked)
        {
            return parked;
        }

        var made = make();
        Park(made);
        return made;
    }

    /// <summary><see cref="Get{T}(Func{T})"/> for a kind that opens the same way every time.</summary>
    public T Get<T>() where T : class, IParked, new() => Get(static () => new T());

    /// <summary>Parks <paramref name="value"/> over whatever of its kind was there.</summary>
    public void Park<T>(T value) where T : class, IParked
    {
        ArgumentNullException.ThrowIfNull(value);
        _entries[typeof(T)] = (T.Lifetime, value);
    }

    /// <summary>What is parked, and nothing left behind: for a message one view leaves another to read once.</summary>
    public T? Take<T>() where T : class, IParked
    {
        var parked = Find<T>();
        _entries.Remove(typeof(T));
        return parked;
    }

    /// <summary>The world was replaced: everything that spoke of it goes, and what is the player's stays.</summary>
    public void DropWorld()
    {
        foreach (var (type, entry) in _entries)
        {
            if (entry.Lifetime == ParkedLifetime.World)
            {
                _entries.Remove(type);
            }
        }
    }
}
