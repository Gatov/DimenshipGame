using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel.Missions;

namespace Dimenship.ShellModel.Robotics;

/// <summary>
/// The Robotics screen: the vessel's bots, what each is fitted with, the refits planned and the one bot being designed
/// (bot equipment spec, Decision 10).
/// <para>
/// <b>Nothing here changes the world but a second press of the button, a rename and a change of program.</b> A design and a
/// planned refit are the player's thoughts: they are kept here for the session, are never saved, and take no material until
/// they are ordered. The shell parks the screen by its world, since a bot's id is another bot's in the next one.
/// </para>
/// <para>
/// What may be ordered, what it takes and why it is refused are read off the kernel's plan and its answers. A second opinion
/// here would sooner or later offer a press that does nothing.
/// </para>
/// </summary>
public sealed class RoboticsScreen : IParked
{
    public const string NothingPlanned = "NOTHING PLANNED";
    public const string PlanIsKept = "ITS PLANNED REFIT IS KEPT UNTIL IT IS HOME";
    public const string LeavesAsScrap = "PARTS TAKEN OUT LEAVE AS SCRAP";
    public const string NoProgram = "NONE";

    /// <summary>A roster line for a bot that does not exist yet, whether on order or only drawn.</summary>
    public const string New = "NEW";

    /// <summary>The draft's name on its card, and the strip's headline over its cost.</summary>
    public const string NewBotName = "NEW BOT";

    private readonly ContentCatalog _catalog;
    private readonly CatalogWords _words;
    private readonly Func<Command, CommandResult> _execute;
    private readonly Func<OrderRequest, OrderPlan> _plan;
    private readonly ConfirmGate _gate = new();

    /// <summary>The two presses of <see cref="CreateCopy"/> where a design would be lost, armed for the bot that is to be copied.</summary>
    private readonly SubjectGate<BotId> _copyGate = new();

    /// <summary>What each bot is to be, by bot. One equal to what the bot has is no plan and is never held.</summary>
    private readonly Dictionary<BotId, BotBuild> _planned = new();

    private WorldSnapshot? _snapshot;
    private BotId? _picked;
    private bool _onDraft;
    private string? _socket;

    /// <summary>What the draft began as, which its boxes are marked against: the bot copied, or a bare frame.</summary>
    private BotDesign? _start;

    // Worked out when asked for and dropped at the next snapshot or press, so a view may read them freely and an order is
    // planned once a refresh.
    private IReadOnlyList<RosterRow>? _roster;
    private IReadOnlyList<FittingDefinition>? _onOffer;
    private IReadOnlyList<FittingChoice>? _choices;
    private BotCard? _card;

    public RoboticsScreen(ContentCatalog catalog, Func<Command, CommandResult> execute, Func<OrderRequest, OrderPlan> plan)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(execute);
        ArgumentNullException.ThrowIfNull(plan);
        _catalog = catalog;
        _words = new CatalogWords(catalog);
        _execute = execute;
        _plan = plan;
    }

    public static ParkedLifetime Lifetime => ParkedLifetime.World;

    /// <summary>The bots in roster order, then those on order as they were placed, then the draft.</summary>
    public IReadOnlyList<RosterRow> Roster => _roster ??= _snapshot is { } snapshot ? RosterOf(snapshot) : Array.Empty<RosterRow>();

    /// <summary>
    /// Whether there is no bot at all: none aboard, none on order and none being designed. NEW BOT is then the one thing to do
    /// here, and the view gives it the middle of the screen. An order is enough to end it, since the player has just done it.
    /// </summary>
    public bool NothingYet => _snapshot is not null && Roster.Count == 0;

    /// <summary><c>3 OF 6</c> (<see cref="HangarBots.Count"/>).</summary>
    public string HangarCount =>
        _snapshot is { } snapshot && HangarBots.Count(snapshot, _catalog) is var (bots, places) ? $"{bots} OF {places}" : string.Empty;

    /// <summary>The bot picked or the draft, and null only on a vessel with neither.</summary>
    public BotCard? Card => _card ??= _snapshot is { } snapshot ? CardOf(snapshot) : null;

    /// <summary>
    /// What the socket picked could hold, nothing at all first and then the catalog's fittings of its kind. Empty with no
    /// socket picked, for one there is nothing to fit in, and for a bot nothing can be planned for.
    /// </summary>
    public IReadOnlyList<FittingChoice> Choices => _choices ??= ChoicesNow();

    /// <summary>The purposes with a basic set for the frame on the card, or none where nothing can be changed. One the story keeps back is not named.</summary>
    public IReadOnlyList<PurposeDefinition> AutoFits =>
        Editable is { } build && _snapshot is { } snapshot
            ? _catalog.Purposes.Where(p => p.BasicSet(build.Frame) is not null && StoryLock.ClosedBy(p, snapshot.StoryLocks, snapshot.StoryFlags) is null).ToList()
            : Array.Empty<PurposeDefinition>();

    /// <summary>
    /// The fittings a player may order as the story stands (drone swarm spec, Decision 20), by the kernel's own question: one offered that the
    /// order is refused for would tell of a part the story has not come to.
    /// </summary>
    private IReadOnlyList<FittingDefinition> OnOffer => _onOffer ??=
        _snapshot is { } snapshot
            ? _catalog.Fittings.Where(f => StoryLock.ClosedBy(f, _catalog, snapshot.StoryLocks, snapshot.StoryFlags) is null).ToList()
            : Array.Empty<FittingDefinition>();

    /// <summary>The one bot being designed, kept while the player looks at others, or null.</summary>
    public BotDesign? Draft { get; private set; }

    /// <summary>The labels of the fittings the draft lost at its last change of frame, for want of their sockets or because they go on none of its size.</summary>
    public IReadOnlyList<string> Dropped { get; private set; } = Array.Empty<string>();

    /// <summary>Why the last press did nothing, until the next one. Its command says which control to show it by.</summary>
    public CommandRefused? Refused { get; private set; }

    /// <summary>The two seconds after an order is placed, in which no other is. The view outlines the order it names.</summary>
    public QueuingHold Queuing { get; } = new();

    private BotState? Bot => !_onDraft && _picked is { } id ? _snapshot?.Bot(id) : null;

    /// <summary>The build a press would change: the draft's, or the bot's as planned while it can be sent to a factory. Null otherwise.</summary>
    private BotBuild? Editable =>
        _onDraft ? Draft?.Build
        : Bot is { } bot && CanBePlanned(bot) ? PlannedFor(bot)
        : null;

    /// <summary>
    /// Takes the vessel as it is now. The first bot is picked while none is, and when the one picked was lost, whose plan goes with it:
    /// the card would otherwise stand empty with the hangar full. A press waiting for its second is taken back
    /// when what it would order cannot be ordered any more, or a bot come home would be sent off by one press.
    /// </summary>
    public void See(WorldSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        _snapshot = snapshot;
        if (_picked is not { } picked || snapshot.Bot(picked) is null)
        {
            _picked = snapshot.Bots.Count > 0 ? snapshot.Bots[0].Id : null;
            _socket = _onDraft ? _socket : null;
        }

        // A plan for a bot that is gone, or built so already, has nothing left to change.
        foreach (var (id, to) in _planned.ToList())
        {
            if (snapshot.Bot(id) is not { } bot || to == bot.Build)
            {
                _planned.Remove(id);
            }
        }

        Redraw();
        if (_gate.Armed && Card?.Strip.Button is not { Enabled: true })
        {
            _gate.Disarm();
            Redraw();
        }
    }

    /// <summary>Spends a frame's real time on <see cref="Queuing"/>. True on the call that ends it, when the view redraws.</summary>
    public bool Advance(long ms)
    {
        if (!Queuing.Advance(ms))
        {
            return false;
        }

        Redraw();
        return true;
    }

    /// <summary>Shows a bot. The draft is kept, and so is every refit planned.</summary>
    public void Pick(BotId bot)
    {
        Begin();
        if (_snapshot?.Bot(bot) is not null)
        {
            _picked = bot;
            _onDraft = false;
            _socket = null;
        }
    }

    /// <summary>Shows the draft, if there is one.</summary>
    public void PickDraft()
    {
        Begin();
        if (Draft is not null)
        {
            _onDraft = true;
            _socket = null;
        }
    }

    /// <summary>Opens the choices for a socket of the frame on the card, or closes them with null.</summary>
    public void PickSocket(string? socket)
    {
        Begin();
        var frame = _onDraft ? Draft?.Build : Bot?.Build;
        _socket = frame is not null && frame.Sockets.Any(s => s.Socket == socket) ? socket : null;
    }

    /// <summary>
    /// Puts one of <see cref="Choices"/> in the socket picked, in the draft or in the bot's planned refit. False when it is not
    /// among them, is refused or is there already.
    /// </summary>
    public bool Take(FittingId? fitting)
    {
        Begin();
        if (Choices.FirstOrDefault(c => c.Fitting == fitting) is not { Refusal: null, InBox: false })
        {
            return false;
        }

        Change(Editable!.With(_socket!, fitting));
        return true;
    }

    /// <summary>Puts a purpose's whole basic set in, emptying a socket the set leaves empty. False without one, or when it is in already.</summary>
    public bool AutoFit(PurposeId purpose)
    {
        Begin();
        if (Editable is not { } build || AutoFits.FirstOrDefault(p => p.Id == purpose)?.BasicSet(build.Frame) is not { } set || set == build)
        {
            return false;
        }

        Change(set);
        return true;
    }

    /// <summary>
    /// Plans a new part of the same make in every broken socket of the bot on the card (drone swarm spec, Decision 7), keeping whatever else is planned
    /// for it. The order is still the player's to send, as any refit's is. False with nothing broken in the plan.
    /// </summary>
    public bool Repair()
    {
        Begin();
        if (_onDraft || Editable is not { } build || !build.IsBroken())
        {
            return false;
        }

        Change(build.Repaired());
        return true;
    }

    /// <summary>
    /// Shows the draft, starting one on the catalog's first frame with nothing fitted if there is none. One already begun is
    /// never cleared by this: <see cref="Discard"/> is the press that loses it.
    /// </summary>
    public void NewBot()
    {
        Begin();
        if (Draft is null && _catalog.Items.FirstOrDefault(i => i.Frame is not null) is { } first)
        {
            Start(new BotDesign(BotBuilds.Empty(_catalog, first.Id), null));
        }

        _onDraft = Draft is not null;
        _socket = null;
    }

    /// <summary>
    /// Moves the draft to another frame with every fitting that may go in its socket there (<see cref="SocketBoxes.OnFrame"/>), and
    /// names the rest in <see cref="Dropped"/>. The frame it is on already changes nothing.
    /// </summary>
    public void UseFrame(ItemId frame)
    {
        Begin();
        if (!_onDraft || Draft is not { } draft || draft.Build.Frame == frame || _catalog.Item(frame)?.Frame is null)
        {
            return;
        }

        var (build, dropped) = SocketBoxes.OnFrame(_catalog, draft.Build, frame);
        Draft = draft with { Build = build };
        Dropped = dropped;
        if (build.Sockets.All(s => s.Socket != _socket))
        {
            _socket = null;
        }
    }

    /// <summary>
    /// Makes the draft a copy of a bot, wherever it is: its frame, its fittings and its program as they are, and not as a refit
    /// is planned. What is broken on the bot is whole in the copy, since no factory makes a broken part. It takes the place of what the draft was.
    /// </summary>
    public void CopyOf(BotId bot)
    {
        Begin();
        if (_snapshot?.Bot(bot) is { } source)
        {
            Start(new BotDesign(source.Build.Repaired(), source.Program));
            _onDraft = true;
            _socket = null;
        }
    }

    /// <summary>
    /// CREATE COPY on a bot's card: the draft becomes a copy of it, as <see cref="CopyOf"/> makes one. True when it did.
    /// <para>
    /// The draft is not on screen here, so a design the player has changed takes a second press to lose. One still as it began is replaced at once:
    /// nothing of the player's is in it.
    /// </para>
    /// </summary>
    public bool CreateCopy()
    {
        if (Bot is not { } bot)
        {
            return false;
        }

        var confirmed = Draft is null || Draft == _start || _copyGate.IsArmedFor(bot.Id);
        Begin();
        if (!confirmed)
        {
            _copyGate.Press(bot.Id);
            return false;
        }

        CopyOf(bot.Id);
        return true;
    }

    /// <summary>
    /// COPY FROM on the card. A draft becomes a copy of the bot, frame and program too (<see cref="CopyOf"/>). A bot has the refit planned that makes it
    /// like the other: every fitting of that one as it is, and whole where it is broken. Its program is not
    /// touched, as <see cref="AutoFit"/> leaves it. False for a bot not among the card's choices, one on another frame, and one it is planned like already.
    /// </summary>
    public bool CopyFrom(BotId bot)
    {
        Begin();
        if (Card?.Copies.FirstOrDefault(c => c.Bot == bot) is not { Refusal: null })
        {
            return false;
        }

        if (_onDraft)
        {
            CopyOf(bot);
            return true;
        }

        if (Editable is not { } build || _snapshot?.Bot(bot)?.Build.Repaired() is not { } like || like == build)
        {
            return false;
        }

        Change(like);
        return true;
    }

    /// <summary>Drops the draft. The card goes back to the bot picked before it.</summary>
    public void Discard()
    {
        Begin();
        DropDraft();
    }

    /// <summary>Drops the refit planned for the bot on the card, whether or not it is home.</summary>
    public void ClearPlan()
    {
        Begin();
        if (Bot is { } bot)
        {
            _planned.Remove(bot.Id);
        }
    }

    /// <summary>
    /// The strip's button. The first press arms it and the second places the order, planned again at that moment, since the
    /// snapshot shown may be a tick old. True when it was placed; the draft or the plan is then an order and no longer here.
    /// </summary>
    public bool Press()
    {
        Refused = null;
        _copyGate.Disarm();
        Redraw();
        if (Card?.Strip.Button is not { Enabled: true } || Request() is not { } request)
        {
            _gate.Disarm();
            Redraw();
            return false;
        }

        var confirmed = _gate.Press();
        Redraw();
        if (!confirmed || _plan(request) is not { Refusal: null } plan || !Send(new PlaceOrder(plan), out var accepted))
        {
            return false;
        }

        if (accepted!.Order is { } order)
        {
            Queuing.Start(order);
        }

        if (request.Refit is { } refit)
        {
            _planned.Remove(refit.Bot);
            _socket = null;
        }
        else
        {
            DropDraft();
        }

        return true;
    }

    /// <summary>
    /// Takes a first press back, the button's or CREATE COPY's, and nothing else: the plan, the draft, the socket picked and the last refusal stay.
    /// <para>
    /// The view calls it from BACK, and as it closes. The screen outlives its view and is handed no snapshot while closed, so
    /// <see cref="See"/> cannot tell that the bot left and came home meanwhile, and the next single press would send it off.
    /// </para>
    /// </summary>
    public void Back()
    {
        _gate.Disarm();
        _copyGate.Disarm();
        Redraw();
    }

    /// <summary>Names the bot on the card. False, with <see cref="Refused"/>, when the kernel will not; a draft has no name to give.</summary>
    public bool Rename(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        Begin();
        return Bot is { } bot && Send(new RenameBot(bot.Id, name), out _);
    }

    /// <summary>
    /// Gives the bot on the card a program, as the kernel allows it, or the draft one that its bot will start on. The draft's
    /// must be for the work its tool does; a bot's is the kernel's to refuse.
    /// </summary>
    public bool GiveProgram(ProgramId program)
    {
        Begin();
        if (Bot is { } bot)
        {
            return Send(new SetBotProgram(bot.Id, program), out _);
        }

        if (!_onDraft || Draft is not { } draft || ProgramsFor(BotReading.PurposeOf(_catalog, draft.Build)).All(p => p.Id != program))
        {
            return false;
        }

        Draft = draft with { Program = program };
        return true;
    }

    /// <summary>Every press but the order button's: it takes back the first press of either gate and the last refusal.</summary>
    private void Begin()
    {
        _gate.Disarm();
        _copyGate.Disarm();
        Refused = null;
        Redraw();
    }

    private void Redraw()
    {
        _roster = null;
        _onOffer = null;
        _choices = null;
        _card = null;
    }

    private bool Send(Command command, out CommandAccepted? accepted)
    {
        var result = _execute(command);
        accepted = result as CommandAccepted;
        Refused = result as CommandRefused;
        Redraw();
        return accepted is not null;
    }

    private void Start(BotDesign design)
    {
        Draft = design;
        _start = design;
        Dropped = Array.Empty<string>();
    }

    private void DropDraft()
    {
        Draft = null;
        _start = null;
        Dropped = Array.Empty<string>();
        _onDraft = false;
        _socket = null;
    }

    private void Change(BotBuild to)
    {
        if (_onDraft)
        {
            Draft = Draft! with { Build = to };
        }
        else if (Bot is { } bot)
        {
            if (to == bot.Build)
            {
                _planned.Remove(bot.Id);
            }
            else
            {
                _planned[bot.Id] = to;
            }
        }

        Redraw();
    }

    /// <summary>
    /// Whether a refit can be planned for the bot now. The order of a refit can be gone before its bot has landed, so no order
    /// does not say that the bot is home, and its hangar is asked too.
    /// </summary>
    private static bool CanBePlanned(BotState bot) => bot.Hangar is not null && bot.RefitOrder is null;

    private BotBuild PlannedFor(BotState bot) => _planned.TryGetValue(bot.Id, out var to) ? to : bot.Build;

    /// <summary>What the button would order, or null with nothing to order.</summary>
    private OrderRequest? Request() =>
        _snapshot is not { } snapshot ? null
        : _onDraft ? Draft is { } draft ? BotOrder.New(snapshot, draft) : null
        : Bot is { } bot && CanBePlanned(bot) && _planned.TryGetValue(bot.Id, out var to) ? BotOrder.Refit(snapshot, bot.Id, to)
        : null;

    private IReadOnlyList<FacilityProgram> ProgramsFor(PurposeId? purpose) =>
        purpose is { } work && _snapshot is { } snapshot
            ? snapshot.Programs.Where(p => p.For == ProgramFor.OfPurpose(work)).ToList()
            : Array.Empty<FacilityProgram>();

    private IReadOnlyList<RosterRow> RosterOf(WorldSnapshot snapshot)
    {
        var rows = snapshot.Bots
            .Select(b => new RosterRow(b.Id, null, b.Kind, GlyphOf(b.Build), b.Name, BotPlace.Of(b, snapshot), null, !_onDraft && b.Id == _picked, CardWords.Damage(b.Build)))
            .ToList();
        foreach (var order in snapshot.Orders)
        {
            if (BotOrder.Progress(snapshot, order.Id) is { } progress)
            {
                var design = ((Assemble)order.Jobs.First(job => job.Work is Assemble).Work).Design.Build;
                rows.Add(new RosterRow(null, order.Id, order.Goal.Item, GlyphOf(design), New, BotPlace.BeingBuilt, progress, false));
            }
        }

        if (Draft is { } draft)
        {
            rows.Add(new RosterRow(null, null, draft.Build.Frame, GlyphOf(draft.Build), New, BotPlace.Draft, null, _onDraft));
        }

        return rows;
    }

    private string GlyphOf(BotBuild build) => BotArt.Glyph(_catalog, build);

    private IReadOnlyList<FittingChoice> ChoicesNow()
    {
        if (_socket is not { } name || Editable is not { } build
            || SocketBoxes.Sockets(_catalog, build).FirstOrDefault(s => s.Name == name) is not { } socket)
        {
            return Array.Empty<FittingChoice>();
        }

        if (!SocketBoxes.IsAnythingFor(_catalog, OnOffer, build, socket))
        {
            return Array.Empty<FittingChoice>();
        }

        // One for a frame of another size is listed and refused, so that the player reads which frame it is for.
        var fittings = OnOffer.Where(f => f.Kind == socket.Kind).ToList();

        var now = BotReading.Of(_catalog, build);
        var (inBox, carried) = (SocketBoxes.In(_catalog, build, socket), SocketBoxes.In(_catalog, Bot?.Build ?? build, socket));

        // Taking a part out is never refused, even where what is left is still too much: it is the only way back.
        return fittings.Select(f => Choice(f.Id, f.Label, BotBuilds.Fault(_catalog, build.With(name, f.Id))))
            .Prepend(Choice(null, SocketBoxes.Empty, null))
            .ToList();

        FittingChoice Choice(FittingId? fitting, string label, string? refusal)
        {
            var with = BotReading.Of(_catalog, build.With(name, fitting));

            // By the socket whole: a new part of the make that is broken is another part, and is there to be chosen.
            var here = new SocketFitting(name, fitting) == inBox;
            var mark = FittingWords.MarkOf(fitting, here, new SocketFitting(name, fitting) == carried, inBox.Broken && inBox.Fitting == fitting);
            return new FittingChoice(fitting, label, here, mark, BotFigures.Between(now, with), BotFigures.Lack(with, _catalog), refusal)
            {
                Patterns = FittingWords.Patterns(_catalog, fitting),
            };
        }
    }

    private BotCard? CardOf(WorldSnapshot snapshot) =>
        _onDraft && Draft is { } draft ? DraftCard(snapshot, draft)
        : Bot is { } bot ? CardOf(snapshot, bot)
        : null;

    private BotCard DraftCard(WorldSnapshot snapshot, BotDesign draft)
    {
        var reading = BotReading.Of(_catalog, draft.Build);
        var lack = BotFigures.Lack(reading, _catalog);
        var notes = Dropped.Count == 0
            ? Array.Empty<string>()
            : new[] { $"THE {_words.Item(draft.Build.Frame)} TAKES NO: {string.Join(", ", Dropped)}".ToUpperInvariant() };
        return new BotCard(
            null, NewBotName, draft.Build.Frame, BotArt.Picture(_catalog, draft.Build), _words.Item(draft.Build.Frame), PurposeLabel(reading), BotPlace.Draft,
            Program(snapshot, reading.Purpose, BotOrder.StartsOn(snapshot, _catalog, draft), null), null,
            SocketBoxes.Of(_catalog, OnOffer, draft.Build, _start!.Build, SocketBoxes.Changed, _socket), BotFigures.Of(reading), lack,
            _catalog.Items.Where(i => i.Frame is not null)
                .Select(i => new FrameChoice(i.Id, _words.Item(i.Id), i.Id == draft.Build.Frame)).ToList(),
            snapshot.Bots.Select(b => CopyOfBot(b, null)).ToList(),
            OrderStrip(snapshot, NewBotName, notes, "ASSEMBLE", "CONFIRM ASSEMBLE", lack, canClear: false), true);
    }

    private BotCard CardOf(WorldSnapshot snapshot, BotState bot)
    {
        var shown = CanBePlanned(bot) ? PlannedFor(bot) : bot.Build;
        var reading = BotReading.Of(_catalog, shown);
        var lack = BotFigures.Lack(reading, _catalog);
        var where = BotPlace.Of(bot, snapshot);
        return new BotCard(
            bot.Id, bot.Name, bot.Kind, BotArt.Picture(_catalog, shown), _words.Item(bot.Kind), PurposeLabel(BotReading.Of(_catalog, bot.Build)), where,
            Program(snapshot, bot.Purpose, bot.Program, bot.Hangar is null ? $"{bot.Name} IS {where}" : null),
            BotRecord.Of(snapshot, _catalog, bot.Id).Words,
            SocketBoxes.Of(_catalog, OnOffer, shown, bot.Build, SocketBoxes.Planned, _socket), BotFigures.Of(reading), lack,
            Array.Empty<FrameChoice>(), CopiesFor(snapshot, bot), StripOf(snapshot, bot, shown, where, lack), CanBePlanned(bot))
        {
            CopyArmed = _copyGate.IsArmedFor(bot.Id),
        };
    }

    /// <summary>
    /// The other bots this one could be refitted to be like. One on another frame is listed with the reason, or the player looks for a bot that is there;
    /// one with a part the story keeps back is left out, as <see cref="AutoFits"/> leaves out its purpose.
    /// </summary>
    private IReadOnlyList<CopyChoice> CopiesFor(WorldSnapshot snapshot, BotState bot)
    {
        if (!CanBePlanned(bot))
        {
            return Array.Empty<CopyChoice>();
        }

        var offered = OnOffer.Select(f => f.Id).ToHashSet();
        return snapshot.Bots
            .Where(other => other.Id != bot.Id && other.Build.Sockets.All(s => s.Fitting is not { } fitting || offered.Contains(fitting)))
            .Select(other => CopyOfBot(other, other.Kind == bot.Kind ? null : CardWords.AnotherFrame))
            .ToList();
    }

    private CopyChoice CopyOfBot(BotState bot, string? refusal) =>
        new(bot.Id, bot.Name, bot.Purpose is { } work ? WorkLabel(work) : PurposeLabel(BotReading.Of(_catalog, bot.Build)), refusal);

    private CardStrip StripOf(WorldSnapshot snapshot, BotState bot, BotBuild shown, string where, string? lack)
    {
        var planned = _planned.ContainsKey(bot.Id);
        if (!CanBePlanned(bot))
        {
            var order = bot.RefitOrder is { } id ? OrderList.For(snapshot, _catalog).FirstOrDefault(row => row.Id == id) : null;
            var notes = new[] { Ordered(snapshot, bot), planned ? PlanIsKept : null }.OfType<string>().ToList();
            return Plain($"{bot.Name} IS {where}", notes, order, planned);
        }

        if (!planned)
        {
            var damage = new[] { CardWords.Damage(bot.Build) }.OfType<string>().ToList();
            return Plain(NothingPlanned, damage, null, false) with { CanRepair = bot.Build.IsBroken() };
        }

        var changes = shown.Sockets.Count(socket => !bot.Build.Sockets.Contains(socket));
        return OrderStrip(
            snapshot, $"PLANNED REFIT · {changes} {(changes == 1 ? "CHANGE" : "CHANGES")}", Array.Empty<string>(),
            "SEND TO FACTORY", "CONFIRM SEND", lack, canClear: true) with { CanRepair = shown.IsBroken() };

        static CardStrip Plain(string headline, IReadOnlyList<string> notes, OrderRow? order, bool canClear) =>
            new(headline, Array.Empty<SupplyLine>(), notes, Array.Empty<string>(), null, null, order, canClear);
    }

    /// <summary>
    /// What the refit ordered for a bot has still to change, or null: read off the order, since the plan it was made from is gone
    /// with the press that placed it and was never saved. Null once the factory has changed the bot, though it is not home yet.
    /// </summary>
    private string? Ordered(WorldSnapshot snapshot, BotState bot) =>
        bot.RefitOrder is { } id && snapshot.Order(id)?.Jobs.Select(job => job.Work).OfType<Refit>().FirstOrDefault() is { } refit
            ? SocketBoxes.Changes(_catalog, bot.Build, refit.To)
            : null;

    /// <summary>
    /// The strip of something that can be ordered, read off the kernel's plan for it. A hangar with no place is said by the
    /// button and by no line under it; any other refusal is the line, with the button off.
    /// </summary>
    private CardStrip OrderStrip(
        WorldSnapshot snapshot, string headline, IReadOnlyList<string> said, string text, string confirm, string? lack, bool canClear)
    {
        var plan = _plan(Request()!);
        var full = plan.Refusal == OrderPlanner.NoHangarPlace;
        var notes = said.ToList();
        if (plan.Work is Refit refit && JobRecipe.ScrapOf(_catalog, refit) > 0)
        {
            notes.Add(LeavesAsScrap);
        }

        var button = new OrderButton(
            Queuing.Active ? "QUEUING" : full ? "HANGAR FULL" : text, confirm,
            Enabled: !Queuing.Active && plan.Refusal is null, _gate.Armed, _gate.Armed ? lack : null);
        var refusal = Refused is { Command: PlaceOrder } refused ? refused.Reason : full ? null : plan.Refusal;
        return new CardStrip(headline, Supplies(plan), notes, WaitText.Warnings(plan, snapshot, _catalog), refusal, button, null, canClear);
    }

    /// <summary>What the plan takes, a line each. One that no factory can do has none, though the plan counts what it would take.</summary>
    private IReadOnlyList<SupplyLine> Supplies(OrderPlan plan) => plan.Work is null
        ? Array.Empty<SupplyLine>()
        : plan.Takes
            .Select(taken => new SupplyLine(
                taken.Item, _words.Quantity(taken.Item, taken.Asked), WaitText.Takes(taken, _catalog), RecipeSupply.Of(taken)))
            .ToList();

    /// <summary>
    /// The card's program. A purpose with no program to choose is the story's, whose mission is uploaded, and a bot with no tool
    /// has no work to run one for. <paramref name="away"/> says where a bot is that is not in a hangar.
    /// </summary>
    private CardProgram Program(WorldSnapshot snapshot, PurposeId? purpose, ProgramId? kept, string? away)
    {
        var choices = ProgramsFor(purpose).Select(p => new ProgramChoice(p.Id, p.Label, p.Id == kept)).ToList();
        var label = kept is { } id ? snapshot.Program(id)?.Label ?? id.Value
            : purpose is null ? NoProgram
            : EvidenceMission.Uploaded;
        return new CardProgram(kept, label, away is null && choices.Count > 0, choices.Count > 0 ? away : null, choices);
    }

    /// <summary>What the bot's tool is for, or that it has none, in the words its lack of one has everywhere.</summary>
    private string PurposeLabel(BotReading reading) =>
        reading.Purpose is { } work ? WorkLabel(work) : BotLackText.Of(BotLack.NoTool, reading);

    private string WorkLabel(PurposeId work) => (_catalog.Purpose(work)?.Label ?? work.Value).ToUpperInvariant();
}
