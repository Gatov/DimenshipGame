using System;
using System.Linq;
using Dimenship.Core;
using Dimenship.Ui;
using Godot;

namespace Dimenship;

public partial class StartScreen : Control
{
    private const string GameScenePath = "res://scenes/Shell.tscn";

    private Label _titleLabel = null!;
    private Label _versionLabel = null!;
    private Button _playButton = null!;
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
        _playButton = GetNode<Button>("CenterContainer/VBoxContainer/PlayButton");
        _settingsButton = GetNode<Button>("CenterContainer/VBoxContainer/SettingsButton");
        _quitButton = GetNode<Button>("CenterContainer/VBoxContainer/QuitButton");

        _titleLabel.Text = GameInfo.Title;
        _versionLabel.Text = GameInfo.DisplayVersion;

        _playButton.Pressed += OnPlayPressed;

        // Built here and not in the scene: it is the demo's one door, and keeping it beside the
        // code that reads it means the entry cannot be left in the scene with nothing behind it.
        // It copies Play's size flags and minimum size so the column reads as one stack of equals,
        // and sits after Play so keyboard focus still starts there.
        var demoButton = new Button
        {
            Name = "DemoButton",
            Text = "Demo",
            CustomMinimumSize = _playButton.CustomMinimumSize,
            SizeFlagsHorizontal = _playButton.SizeFlagsHorizontal,
            SizeFlagsVertical = _playButton.SizeFlagsVertical,
            ThemeTypeVariation = _playButton.ThemeTypeVariation,
        };
        _playButton.GetParent().AddChild(demoButton);
        _playButton.GetParent().MoveChild(demoButton, _playButton.GetIndex() + 1);
        demoButton.Pressed += OnDemoPressed;

        _settingsButton.Pressed += OnSettingsPressed;
        _quitButton.Pressed += OnQuitPressed;

        // Platforms where the OS owns app lifetime have no business showing a Quit button.
        _quitButton.Visible = OS.GetName() is not ("Android" or "iOS" or "Web");

        _playButton.GrabFocus();
    }

    /// <summary>
    /// Prints one line per checkpoint and quits with 0 only when every one reads ok, which includes
    /// there being at least one: <see cref="PresenterKit.VerifyAll"/> answers a line that does not
    /// end in ok for an empty directory, so a build that lost its checkpoints fails here.
    /// </summary>
    private void VerifyCheckpointsAndQuit()
    {
        var lines = PresenterKit.VerifyAll();
        foreach (var line in lines)
        {
            GD.Print(line);
        }

        var allOk = lines.Count > 0 && lines.All(line => line.EndsWith(" ok", StringComparison.Ordinal));
        GetTree().Quit(allOk ? 0 : 1);
    }

    private void OnPlayPressed()
    {
        OpenShell();
    }

    /// <summary>The same scene as Play. The only difference is the note the shell reads on opening.</summary>
    private void OnDemoPressed()
    {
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
            // PLAY would take it and open a demo.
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
            // Focus returns to the button the player left, not to Play: a menu that moves the
            // keyboard somewhere else on the way out loses whoever was navigating by keyboard.
            _settingsButton.GrabFocus();
        };
    }

    private void OnQuitPressed()
    {
        GetTree().Quit();
    }
}
