using System;
using System.Linq;
using Dimenship.Core;
using Dimenship.Rehearsal;
using Dimenship.ShellModel.Demo;
using Dimenship.Ui;
using Godot;

namespace Dimenship;

public partial class StartScreen : Control
{
    private const string GameScenePath = "res://scenes/Shell.tscn";

    private Label _titleLabel = null!;
    private Label _versionLabel = null!;
    private Button _campaignButton = null!;
    private Button _settingsButton = null!;
    private Button _quitButton = null!;
    private SettingsOverlay? _settings;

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

        _titleLabel = GetNode<Label>("CenterContainer/VBoxContainer/TitleLabel");
        _versionLabel = GetNode<Label>("CenterContainer/VBoxContainer/VersionLabel");
        _settingsButton = GetNode<Button>("CenterContainer/VBoxContainer/SettingsButton");
        _quitButton = GetNode<Button>("CenterContainer/VBoxContainer/QuitButton");

        _titleLabel.Text = GameInfo.Title;
        _versionLabel.Text = GameInfo.DisplayVersion;

        // Campaign first and focused, so a new player pressing Enter lands in the story; the
        // scenarios follow. Built here and not in the scene: it is the director's one door, and
        // keeping it beside the code that reads it means the entry cannot be left in the scene with
        // nothing behind it.
        _campaignButton = LikeSettings("Campaign");
        _campaignButton.Name = "CampaignButton";
        InsertBeforeSettings(_campaignButton);
        _campaignButton.Pressed += OnCampaignPressed;

        AddScenarioButtons();

        _settingsButton.Pressed += OnSettingsPressed;
        _quitButton.Pressed += OnQuitPressed;

        // Platforms where the OS owns app lifetime have no business showing a Quit button.
        _quitButton.Visible = OS.GetName() is not ("Android" or "iOS" or "Web");

        _campaignButton.GrabFocus();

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
    /// One button per scenario, in manifest order, after Campaign: today only Free play
    /// (<c>docs/superpowers/specs/2026-12-14-start-screen-design.md</c>, Decision 1). A separate
    /// scenario-selection screen was rejected: so few entries do not need a screen, and a step
    /// between the title and the game is one every player pays for.
    /// </summary>
    private void AddScenarioButtons()
    {
        foreach (var scenario in ShellContent.Scenarios)
        {
            var button = LikeSettings(scenario.Label);
            button.Pressed += () => OnScenarioPressed(scenario);
            InsertBeforeSettings(button);
        }
    }

    /// <summary>A button sized and themed as the scene's own, so the column reads as one stack of equals.</summary>
    private Button LikeSettings(string text) => new()
    {
        Text = text,
        CustomMinimumSize = _settingsButton.CustomMinimumSize,
        SizeFlagsHorizontal = _settingsButton.SizeFlagsHorizontal,
        SizeFlagsVertical = _settingsButton.SizeFlagsVertical,
        ThemeTypeVariation = _settingsButton.ThemeTypeVariation,
    };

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
    /// The story's guided start: the director's beats over the shipped vessel, as Free play opens
    /// it. The only difference is the note the shell reads on opening. It records the default
    /// vessel as the game to start, which has no intro of its own, so the scenario's campaign intro
    /// never opens over the director's intro plate.
    /// </summary>
    private void OnCampaignPressed()
    {
        ShellLaunch.NewGame(ShellContent.DefaultVessel);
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
    /// with it, which is what lets this screen — which has none of its own — show it unchanged.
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
