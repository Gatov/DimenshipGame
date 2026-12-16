using System;
using System.Linq;
using Dimenship.Core;
using Dimenship.Rehearsal;
using Dimenship.Shell;
using Dimenship.ShellModel.Demo;
using Dimenship.Ui;
using Godot;

namespace Dimenship;

public partial class StartScreen : Control
{
    private const string GameScenePath = "res://scenes/Shell.tscn";

    private Label _titleLabel = null!;
    private Label _versionLabel = null!;
    private PanelContainer _glass = null!;
    private VBoxContainer _column = null!;
    private Button _campaignButton = null!;
    private Button _settingsButton = null!;
    private Button _quitButton = null!;
    private SettingsOverlay? _settings;

    /// <summary>The glass rising, drawn until the menu's own glass has settled in its place.</summary>
    private GlassSlab _slab = null!;

    /// <summary>The menu's rows, top to bottom, which the flicker lights in turn once the glass settles.</summary>
    private Control[] _rows = Array.Empty<Control>();

    private GlassPace _pace = GlassPace.First;
    private long _elapsedMs;
    private bool _revealing;

    /// <summary>
    /// Whether this process has shown the menu before. The first rise is the full one, and a return
    /// from the shell gets the quicker one, as a briefing after the first does: the player has
    /// seen it rise once and is on the way somewhere.
    /// </summary>
    private static bool _shownBefore;

    /// <summary>
    /// A user argument (after <c>--</c> on the command line) that checks the demo's checkpoints and
    /// quits, so the owner can ask the build on the laptop whether they load before the meeting and
    /// not during it. It is a switch on this scene because this is the first one the process shows;
    /// nothing in the shell has to know it exists.
    /// Run it through <c>Dimenship.console.exe</c>: the GUI exe returns at once in PowerShell or cmd
    /// with no output and no exit code.
    /// </summary>
    private const string VerifyCheckpointsArgument = "--verify-checkpoints";

    /// <summary>
    /// A user argument that starts the process as a presentation: a Campaign opened from this
    /// screen then has the presenter's four keys and a layout of its own, which it neither reads nor
    /// saves (<c>docs/superpowers/specs/2026-12-14-start-screen-design.md</c>, Decision 2). The
    /// rehearsal switch implies it, because the autopilot plays as a presenter does, F8 included.
    /// </summary>
    private const string PresenterArgument = "--presenter";

    /// <summary>
    /// The notice at the foot of the start screen. Whoever sees the game sees this screen first, and
    /// should not take the nebula, the line art, the music or a voice for finished work: most of them
    /// are generated stand-ins, and the game itself is a proof of concept.
    /// </summary>
    public const string PrototypeNotice =
        "PROTOTYPE \u00b7 A proof of concept: most of the art, music and voice are AI-generated placeholders.";

    public override void _Ready()
    {
        if (OS.GetCmdlineUserArgs().Contains(VerifyCheckpointsArgument))
        {
            VerifyCheckpointsAndQuit();
            return;
        }

        // The first scene the process shows, so this is where the engine stops running on the
        // values in project.godot and starts running on the player's.
        Settings.ApplyTo(GetTree());

        // The start screen had no theme, so its buttons were Godot's own grey boxes under a title in
        // Godot's own font; it now takes the shell's, as the settings menu over it always did.
        Theme = ShellTheme.Build();

        const string column = "CenterContainer/Glass/VBoxContainer";
        _glass = GetNode<PanelContainer>("CenterContainer/Glass");
        _column = GetNode<VBoxContainer>(column);
        _titleLabel = GetNode<Label>($"{column}/TitleLabel");
        _versionLabel = GetNode<Label>($"{column}/VersionLabel");
        _settingsButton = GetNode<Button>($"{column}/SettingsButton");
        _quitButton = GetNode<Button>($"{column}/QuitButton");

        // Under everything: the sky the glass stands in.
        var backdrop = new SpaceBackdrop();
        AddChild(backdrop);
        MoveChild(backdrop, 0);

        BuildGlass();
        AddChild(BuildNotice());

        _titleLabel.Text = GameInfo.Title.ToUpperInvariant();
        _versionLabel.Text = GameInfo.DisplayVersion;

        // Campaign first and focused, so a new player pressing Enter lands in the story; the
        // scenarios follow. Built here and not in the scene: it is the director's one door, and
        // keeping it beside the code that reads it means the entry cannot be left in the scene with
        // nothing behind it.
        _campaignButton = Command("Campaign");
        _campaignButton.Name = "CampaignButton";
        InsertBeforeSettings(_campaignButton);
        _campaignButton.Pressed += OnCampaignPressed;

        AddScenarioButtons();

        _settingsButton.Pressed += OnSettingsPressed;
        _quitButton.Pressed += OnQuitPressed;

        // Platforms where the OS owns app lifetime have no business showing a Quit button.
        _quitButton.Visible = OS.GetName() is not ("Android" or "iOS" or "Web");

        _campaignButton.GrabFocus();

        StartReveal();

        var userArgs = OS.GetCmdlineUserArgs();
        var rehearsal = RehearsalArguments.Parse(userArgs);
        if (rehearsal is not null || userArgs.Contains(PresenterArgument))
        {
            DemoSession.BeginPresenting();
        }

        // Last, so the Campaign button the autopilot presses exists. The autopilot is added to the root
        // and not to this scene, because the scene change to the shell frees this screen and the
        // rehearsal has to outlive it; it is deferred because the root is still adding this scene's
        // children and refuses another. Without the switch nothing here runs.
        if (rehearsal is not null)
        {
            RehearsalSession.Begin();
            GetTree().Root.CallDeferred(Node.MethodName.AddChild, new Autopilot(rehearsal));
        }
    }

    /// <summary>
    /// Prints one line per checkpoint and quits with 0 only when every one reads ok, which includes
    /// there being at least one: <see cref="PresenterKit.VerifyAll"/> answers a failed line for an
    /// empty directory, so a build that lost its checkpoints fails here.
    /// </summary>
    private void VerifyCheckpointsAndQuit()
    {
        var results = PresenterKit.VerifyAll();
        foreach (var (line, _) in results)
        {
            GD.Print(line);
        }

        var allOk = results.Count > 0 && results.All(result => result.Ok);
        GetTree().Quit(allOk ? 0 : 1);
    }

    /// <summary>
    /// One button per scenario, in manifest order, after Campaign and except the campaign scenario
    /// itself, which the Campaign door starts: today Free play and Unfinished vessel
    /// (<c>docs/superpowers/specs/2026-12-14-start-screen-design.md</c>, Decision 1). A separate
    /// scenario-selection screen was rejected: so few entries do not need a screen, and a step
    /// between the title and the game is one every player pays for.
    /// </summary>
    private void AddScenarioButtons()
    {
        // Campaign's own scenario is the Campaign door's, never a button of its own.
        foreach (var scenario in ShellContent.Scenarios.Where(s => s.Id != ShellContent.CampaignId))
        {
            var button = Command(scenario.Label);
            button.Pressed += () => OnScenarioPressed(scenario);
            InsertBeforeSettings(button);
        }
    }

    /// <summary>
    /// A command on the menu's glass, as a briefing's ACKNOWLEDGE is: lit glass in corner brackets,
    /// its caption in capitals. The scene's own Settings and Quit are themed by this too, so the
    /// column reads as one stack of equals. The autopilot finds a button by its caption in any case,
    /// so the capitals change nothing it reads.
    /// </summary>
    private static Button Command(string text)
    {
        var button = new Button();
        ApplyCommand(button, text);
        return button;
    }

    private static void ApplyCommand(Button button, string text)
    {
        button.Text = text.ToUpperInvariant();
        ShellTheme.ApplyProjected(button);
        button.CustomMinimumSize = new Vector2(ShellPalette.StartCommandWidth, ShellPalette.StartCommandHeight);
        button.AddThemeFontSizeOverride("font_size", ShellPalette.FontBriefing);
    }

    /// <summary>
    /// The menu on projector glass: the briefing's pane and emitter, drawn beneath the column on the
    /// glass's draw signal, the title in capitals at <see cref="ShellPalette.FontTitle"/>, a rule under
    /// it, the commands, and the version as a note at the foot.
    /// </summary>
    private void BuildGlass()
    {
        _glass.AddThemeStyleboxOverride("panel", ShellTheme.Projector());
        _glass.Draw += () => ProjectorGlass.Draw(_glass, new Rect2(Vector2.Zero, _glass.Size));

        _column.AddThemeConstantOverride("separation", ShellPalette.Space2Xl);

        _titleLabel.ThemeTypeVariation = ShellTheme.Headline;
        _titleLabel.AddThemeFontSizeOverride("font_size", ShellPalette.FontTitle);
        _titleLabel.AddThemeColorOverride("font_color", ShellPalette.GlassRim);

        var rule = new ColorRect
        {
            Color = ShellPalette.ProjectionGuide,
            CustomMinimumSize = new Vector2(0, 1),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _column.AddChild(rule);
        _column.MoveChild(rule, _titleLabel.GetIndex() + 1);

        _versionLabel.ThemeTypeVariation = ShellTheme.Caption;
        _versionLabel.AddThemeColorOverride("font_color", ShellPalette.TextDim);

        ApplyCommand(_settingsButton, _settingsButton.Text);
        ApplyCommand(_quitButton, _quitButton.Text);

        _slab = new GlassSlab();
        AddChild(_slab);
    }

    /// <summary>
    /// <see cref="PrototypeNotice"/>, centred along the foot of the sky. It stands outside the glass
    /// and is not one of its rows, so it never rises or flickers: it is on screen, still, from the
    /// first frame, and takes no clicks.
    /// </summary>
    private static Label BuildNotice()
    {
        var notice = ShellTheme.Text(PrototypeNotice, ShellTheme.Caption);
        notice.HorizontalAlignment = HorizontalAlignment.Center;
        notice.MouseFilter = MouseFilterEnum.Ignore;
        notice.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide, LayoutPresetMode.KeepHeight, ShellPalette.SpaceXl);
        notice.GrowVertical = GrowDirection.Begin;
        return notice;
    }

    /// <summary>
    /// The glass rises as a briefing's does (<see cref="GlassMotion"/>, with no art to trace), then
    /// its rows flicker on top to bottom: the full pace the first time this process shows the menu,
    /// the quicker one after, and none at all under reduce motion. The rows are read once the
    /// buttons exist, so a scenario added to the manifest lights in its place.
    /// </summary>
    private void StartReveal()
    {
        _rows = _column.GetChildren().OfType<Control>().ToArray();
        _pace = _shownBefore ? GlassPace.Later : GlassPace.First;
        _shownBefore = true;
        _elapsedMs = Settings.Current.Graphics.ReduceMotion ? GlassMotion.Total(_pace, hasArt: false) : 0;
        _revealing = true;
        Drive();
    }

    public override void _Process(double delta)
    {
        if (!_revealing)
        {
            return;
        }

        _elapsedMs += FrameClock.StepMs(delta);
        Drive();
    }

    /// <summary>
    /// Finishes the reveal on any press, ahead of the GUI, as a briefing's does: Enter or a click on
    /// the rising glass never also starts a game the player had not yet seen offered. An echo is not
    /// a press, so a held key finishes it once and does not then reach Campaign through its repeats.
    /// </summary>
    public override void _Input(InputEvent @event)
    {
        if (_revealing && @event is InputEventKey { Pressed: true, Echo: false } or InputEventMouseButton { Pressed: true })
        {
            GetViewport().SetInputAsHandled();
            _elapsedMs = GlassMotion.Total(_pace, hasArt: false);
            Drive();
        }
    }

    /// <summary>
    /// Draws the reveal at <see cref="_elapsedMs"/>. The slab stands in for the glass while it rises,
    /// aimed every frame at where the glass is laid out now, since the column is sized the frame
    /// after it is built. The commands let clicks through until they are lit, but Campaign keeps the
    /// focus throughout, so the key that presses it is the one already under the player's finger.
    /// </summary>
    private void Drive()
    {
        var glass = GlassMotion.At(_pace, hasArt: false, _elapsedMs);

        var target = _glass.GetGlobalRect();
        target.Position -= _slab.GlobalPosition;
        _slab.Place(target, 0, glass.RisePermille);
        _glass.SelfModulate = glass.Stage == GlassStage.Rising ? Colors.Transparent : Colors.White;

        for (var row = 0; row < _rows.Length; row++)
        {
            var on = GlassMotion.FlickerOn(glass.FlickerPermille, row, _rows.Length);
            _rows[row].Modulate = on ? Colors.White : Colors.Transparent;
            if (_rows[row] is Button button)
            {
                button.MouseFilter = glass.Stage == GlassStage.Settled ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
            }
        }

        _revealing = glass.Stage != GlassStage.Settled;
    }

    private void InsertBeforeSettings(Button button)
    {
        var column = _settingsButton.GetParent();
        column.AddChild(button);
        column.MoveChild(button, _settingsButton.GetIndex());
    }

    private void OnScenarioPressed(Dimenship.Core.Content.Scenario scenario)
    {
        ShellLaunch.NewGame(scenario);
        OpenShell();
    }

    /// <summary>
    /// The story's guided start: the director's beats over the campaign scenario, which is Free
    /// play's vessel with the story's locks on, so the day-behind site opens when the lawyer's plate is
    /// acknowledged. The scenario has no intro of its own, so no campaign intro opens over the
    /// director's intro plate.
    /// </summary>
    private void OnCampaignPressed()
    {
        ShellLaunch.NewGame(ShellContent.Campaign);
        DemoSession.Request();
        OpenShell();
    }

    private void OpenShell()
    {
        var error = GetTree().ChangeSceneToFile(GameScenePath);
        if (error != Error.Ok)
        {
            GD.PushError($"Failed to load {GameScenePath}: {error}");

            // A refused change leaves this screen up with a request nobody will read, and the next
            // scenario press would take it and open a Campaign.
            DemoSession.TakeRequest();
        }
    }

    /// <summary>
    /// Opens the same menu the shell's Vessel menu opens. The overlay carries the shell's theme
    /// with it, so it shows unchanged over this screen and over the shell.
    /// </summary>
    private void OnSettingsPressed()
    {
        if (_settings is not null)
        {
            return;
        }

        _settings = SettingsOverlay.Open(this);
        _settings.Closed += () =>
        {
            _settings = null;
            // Focus returns to the button the player left, not to Campaign: a menu that moves the
            // keyboard somewhere else on the way out loses whoever was navigating by keyboard.
            _settingsButton.GrabFocus();
        };
    }

    private void OnQuitPressed()
    {
        GetTree().Quit();
    }
}
