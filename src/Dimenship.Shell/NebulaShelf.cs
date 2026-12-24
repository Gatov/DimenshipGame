namespace Dimenship.Shell;

/// <summary>
/// The nebulas made lately, by the seed they are of, so a feed, its card and a replay of one trip share a picture that is
/// made once (seeded rock field spec, Decision 11). <paramref name="render"/> makes a picture's bytes on a worker thread, and
/// <paramref name="develop"/> turns them into what a view draws, on the thread that asks for it: a texture must be made on
/// Godot's main thread, and this is what keeps the worker's half free of any Godot type.
/// <para>
/// Everything here is called from one thread. <b>Nothing is ever told that a picture is ready</b>: a view holds the
/// <see cref="Print"/> it asked for and looks at it while it waits. A worker that called back would find views that had been
/// freed or bound to another trip since; a view that looks holds the print of its own trip and no other.
/// The price is that a render which fails after the last view holding its print is gone fails in silence, since nobody is left
/// to look.
/// </para>
/// </summary>
public sealed class NebulaShelf<T>(Func<ulong, byte[]> render, Func<byte[], T> develop)
    where T : class
{
    /// <summary>How many are kept: the feed, its cards and a replay, with room to go back to the last one watched.</summary>
    public const int Kept = 4;

    /// <summary>The prints kept, the one asked for last at the end.</summary>
    private readonly List<Print> _prints = new();

    /// <summary>The picture of <paramref name="seed"/>, being made if it is not one of the last <see cref="Kept"/>.</summary>
    public Print Ask(ulong seed)
    {
        var print = _prints.Find(p => p.Seed == seed);

        if (print is null)
        {
            print = new Print(seed, Task.Run(() => render(seed)), develop);
        }
        else
        {
            _prints.Remove(print);
        }

        _prints.Add(print);

        if (_prints.Count > Kept)
        {
            // Let go of and not disposed: a view may hold it, drawing it or waiting for it.
            _prints.RemoveAt(0);
        }

        return print;
    }

    /// <summary>
    /// Lets go of every picture, disposing of those that can be. For the end of the process, when no view is left to draw
    /// one: what is still held then is what the engine reports as leaked.
    /// </summary>
    public void Clear()
    {
        foreach (var print in _prints)
        {
            print.Drop();
        }

        _prints.Clear();
    }

    /// <summary>One seed's picture, made or on its way. A view keeps it for as long as it shows that trip.</summary>
    public sealed class Print
    {
        private readonly Func<byte[], T> _develop;
        private Task<byte[]>? _work;
        private T? _picture;

        internal Print(ulong seed, Task<byte[]> work, Func<byte[], T> develop)
        {
            Seed = seed;
            _work = work;
            _develop = develop;
        }

        public ulong Seed { get; }

        /// <summary>Whether <see cref="Picture"/> has still to come. False as well for one that failed, which never will.</summary>
        public bool IsWaiting => _work is not null;

        /// <summary>
        /// The picture, or null while it is being made. The first look after it is made develops it, and if making it failed
        /// that look throws what went wrong, once.
        /// </summary>
        public T? Picture
        {
            get
            {
                if (_work is { IsCompleted: true } done)
                {
                    _work = null;
                    _picture = _develop(done.GetAwaiter().GetResult());
                }

                return _picture;
            }
        }

        internal void Drop()
        {
            _work = null;
            (_picture as IDisposable)?.Dispose();
            _picture = null;
        }
    }
}
