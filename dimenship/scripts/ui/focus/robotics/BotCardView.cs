using System;
using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Robotics;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The bot picked, or the draft: who it is and where, its program and its record, its frame's drawing with the sockets round it,
/// what it reads, and what is planned for it (bot equipment spec, Decision 10). Every word is <see cref="BotCard"/>'s and every
/// press is raised to <see cref="RoboticsFocus"/>.
/// <para>
/// It scrolls, because the drawing has a smallest size it is readable at and a draft's card has two rows more than a bot's.
/// <b>The strip stands under what scrolls and not in it</b>: at the foot of the scrolled card, a small window hid the order's
/// button and why it was refused.
/// </para>
/// </summary>
public sealed partial class BotCardView : VBoxContainer
{
    private readonly ShellContext _context;

    private VBoxContainer _column = null!;
    private VBoxContainer _foot = null!;
    private EmptyPrompt _none = null!;
    private Label _name = null!;
    private LineEdit _rename = null!;
    private Button _renameButton = null!;
    private Label _where = null!;
    private MenuButton _autoFit = null!;
    private Button _discard = null!;
    private Label _nameRefusal = null!;
    private Label _kind = null!;
    private ChoiceButtons _frames = null!;
    private ChoiceButtons _copies = null!;
    private Label _program = null!;
    private MenuButton _change = null!;
    private Label _why = null!;
    private Label _programRefusal = null!;
    private HBoxContainer _recordRow = null!;
    private Label _record = null!;
    private ReadingsStrip _readings = null!;
    private CardStripView _strip = null!;

    private BotCard? _card;
    private IReadOnlyList<PurposeDefinition> _purposes = Array.Empty<PurposeDefinition>();

    public BotCardView(ShellContext context) => _context = context;

    public required Action<string> NameTyped { get; init; }

    public required Action<ProgramId> ProgramGiven { get; init; }

    public required Action<PurposeId> AutoFitted { get; init; }

    public required Action NewBot { get; init; }

    public required Action Discarded { get; init; }

    public required Action<ItemId> FramePicked { get; init; }

    public required Action<BotId> Copied { get; init; }

    public required Action<string> SocketChosen { get; init; }

    public required Action SocketLeft { get; init; }

    public required Action ListWanted { get; init; }

    public required Action Ordered { get; init; }

    public required Action BackPressed { get; init; }

    public required Action PlanCleared { get; init; }

    public required Action RepairPlanned { get; init; }

    public BotStage Stage { get; private set; } = null!;

    public override void _Ready()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        AddThemeConstantOverride("separation", ShellPalette.SpaceSm);

        var scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        AddChild(scroll);

        // One child, which a scroll container lays out alone.
        var gutter = Gutter();
        gutter.SizeFlagsVertical = SizeFlags.ExpandFill;

        // The frame round a name being typed is drawn outside its field, and the scroll area cuts what is above its content.
        gutter.AddThemeConstantOverride("margin_top", ShellPalette.SpaceSm);
        scroll.AddChild(gutter);

        _none = new EmptyPrompt(string.Empty, RoboticsScreen.NewBotName, () => NewBot());
        gutter.AddChild(_none);

        _column = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        _column.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        gutter.AddChild(_column);

        Head();
        Program();

        Stage = new BotStage { SocketChosen = SocketChosen, BackgroundClicked = SocketLeft, ListWanted = ListWanted };
        _column.AddChild(Stage);
        _readings = new ReadingsStrip();
        _column.AddChild(_readings);

        var under = Gutter();
        AddChild(under);
        _foot = new VBoxContainer();
        _foot.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        under.AddChild(_foot);
        _foot.AddChild(ShellTheme.Divider());
        _strip = new CardStripView(_context) { Pressed = Order, BackPressed = BackPressed, Cleared = PlanCleared, Repaired = RepairPlanned };
        _foot.AddChild(_strip);
    }

    /// <param name="none">What stands in the card's place without one.</param>
    /// <param name="offersNew">Whether NEW BOT stands under those words, large: there is no bot at all.</param>
    /// <param name="refused">The last press the kernel refused, shown beside the control it was of.</param>
    /// <param name="outlined">The order just placed.</param>
    public void Refresh(
        BotCard? card, string none, bool offersNew, IReadOnlyList<PurposeDefinition> autoFits, CommandRefused? refused, WorldSnapshot snapshot,
        OrderId? outlined)
    {
        if (card?.Bot != _card?.Bot || card is null)
        {
            // A name being typed is for the bot that was on the card.
            EndRename();
        }

        _card = card;
        _purposes = autoFits;
        _column.Visible = card is not null;
        _foot.Visible = card is not null;
        _none.Visible = card is null;
        _none.Refresh(none, offersNew);
        if (card is null)
        {
            return;
        }

        _name.Text = card.Name;
        _renameButton.Visible = !card.IsDraft;
        _where.Text = card.Where;
        _autoFit.Visible = autoFits.Count > 0;
        _discard.Visible = card.IsDraft;
        Refuse(_nameRefusal, refused is { Command: RenameBot } ? refused : null);
        _kind.Text = $"{card.FrameLabel} · {card.Purpose}";

        _frames.Visible = card.Frames.Count > 0;
        _frames.Refresh(card.Frames.Select(f => (f.Label, f.Picked)).ToList());
        _copies.Visible = card.Copies.Count > 0;
        _copies.Refresh(card.Copies.Select(c => (c.Name, false)).ToList());

        _program.Text = card.Program.Label;
        _change.Visible = card.Program.CanChange;
        _why.Text = card.Program.Why ?? string.Empty;
        _why.Visible = card.Program.Why is not null;
        Refuse(_programRefusal, refused is { Command: SetBotProgram } ? refused : null);
        _record.Text = card.Record ?? string.Empty;
        _recordRow.Visible = card.Record is not null;

        Stage.Show(card.Frame, card.Boxes);
        _readings.Refresh(card.Figures, card.Lack);
        _strip.Refresh(card.Strip, snapshot, outlined);
    }

    private void Head()
    {
        var row = Line();
        _column.AddChild(row);

        _name = new Label
        {
            TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming,
            VerticalAlignment = VerticalAlignment.Center,
            ThemeTypeVariation = ShellTheme.Heading,
        };
        row.AddChild(_name);
        _rename = new LineEdit { Visible = false, MaxLength = BotDesignation.MaxLength, ExpandToTextLength = true };

        // Room for the longest name from the start, or the field grows under the player as they type.
        _rename.AddThemeConstantOverride("minimum_character_width", BotDesignation.MaxLength);
        _rename.TextSubmitted += text =>
        {
            EndRename();
            NameTyped(text);
        };
        _rename.FocusExited += EndRename;
        _rename.GuiInput += @event =>
        {
            if (@event is InputEventKey { Pressed: true, Keycode: Key.Escape })
            {
                _rename.AcceptEvent();
                EndRename();
            }
        };
        row.AddChild(_rename);

        _renameButton = Small("RENAME", BeginRename);
        row.AddChild(_renameButton);
        row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });

        _where = ShellTheme.Text(string.Empty, ShellTheme.Caption);
        _where.VerticalAlignment = VerticalAlignment.Center;
        row.AddChild(_where);
        _autoFit = Menu(CardWords.AutoFit, () => _purposes, (popup, purpose, id) => popup.AddItem(purpose.Label, id), purpose => AutoFitted(purpose.Id));
        row.AddChild(_autoFit);
        _discard = Small("DISCARD", () => Discarded());
        row.AddChild(_discard);

        _nameRefusal = ShellTheme.RefusalLine();
        _column.AddChild(_nameRefusal);
        _kind = ShellTheme.Text(string.Empty, ShellTheme.Caption);
        _column.AddChild(_kind);

        _frames = new ChoiceButtons(CardWords.Frame, marks: true) { Chosen = i => FramePicked(_card!.Frames[i].Frame) };
        _column.AddChild(_frames);
        _copies = new ChoiceButtons(CardWords.CopyOf, marks: false) { Chosen = i => Copied(_card!.Copies[i].Bot) };
        _column.AddChild(_copies);
    }

    private void Program()
    {
        var row = Line();
        _column.AddChild(row);
        row.AddChild(ShellTheme.Text("PROGRAM", ShellTheme.Caption));
        _program = ShellTheme.Text(string.Empty, ShellTheme.Prose);
        row.AddChild(_program);
        _change = Menu("CHANGE", () => _card?.Program.Choices ?? Array.Empty<ProgramChoice>(), (popup, choice, id) =>
        {
            popup.AddRadioCheckItem(choice.Name, id);
            popup.SetItemChecked(id, choice.Kept);
        }, choice => ProgramGiven(choice.Id));
        row.AddChild(_change);
        _why = ShellTheme.Text(string.Empty, ShellTheme.Note);
        row.AddChild(_why);

        _programRefusal = ShellTheme.RefusalLine();
        _column.AddChild(_programRefusal);

        _recordRow = Line();
        _column.AddChild(_recordRow);
        _recordRow.AddChild(ShellTheme.Text("RECORD", ShellTheme.Caption));
        _record = ShellTheme.Text(string.Empty, ShellTheme.Micro);
        _recordRow.AddChild(_record);
    }

    private void BeginRename()
    {
        _rename.Text = _name.Text;
        _name.Visible = false;
        _rename.Visible = true;
        _rename.GrabFocus();
        _rename.SelectAll();
    }

    /// <summary>The name is no longer being typed: it was given, let go of with Esc or by a press elsewhere, or its bot left the card.</summary>
    private void EndRename()
    {
        _rename.Visible = false;
        _name.Visible = true;
    }

    /// <summary>The button takes no focus, so a name being typed is let go of here, as a press on any other button lets go of it.</summary>
    private void Order()
    {
        EndRename();
        Ordered();
    }

    private static void Refuse(Label line, CommandRefused? refused)
    {
        line.Text = refused is null ? string.Empty : Labels.Refusal(refused);
        line.Visible = refused is not null;
    }

    private static HBoxContainer Line()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        return row;
    }

    private static MarginContainer Gutter()
    {
        var gutter = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        gutter.AddThemeConstantOverride("margin_left", ShellPalette.SpaceMd);
        gutter.AddThemeConstantOverride("margin_right", ShellPalette.SpaceMd);
        return gutter;
    }

    private static Button Small(string text, Action pressed)
    {
        var button = new Button { Text = text };
        ShellTheme.ApplyGlass(button);
        Ladder.OnPress(button, pressed);
        return button;
    }

    /// <summary>
    /// A button that asks which, in a list filled as it opens, so a snapshot never remakes one under the pointer. The answer is
    /// looked up in the choices the list was filled from: the card can change while it is open, and the same place in the
    /// new choices can be another one.
    /// </summary>
    private MenuButton Menu<T>(string text, Func<IReadOnlyList<T>> choices, Action<PopupMenu, T, int> add, Action<T> chosen)
    {
        var menu = new MenuButton { Text = text, Icon = IconSlot.Load("control", "chevron_down"), Flat = false };
        ShellTheme.ApplyGlass(menu);
        var offered = choices();
        menu.AboutToPopup += () =>
        {
            EndRename();
            offered = choices();
            menu.GetPopup().Clear();
            for (var i = 0; i < offered.Count; i++)
            {
                add(menu.GetPopup(), offered[i], i);
            }
        };
        menu.GetPopup().IdPressed += id => chosen(offered[(int)id]);
        return menu;
    }
}
