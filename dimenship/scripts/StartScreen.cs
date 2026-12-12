using Dimenship.Core;
using Dimenship.Ui;
using Godot;

namespace Dimenship;

public partial class StartScreen : Control
{
    private const string GameScenePath = "res://scenes/Shell.tscn";

    private Label _titleLabel = null!;
    private Label _versionLabel = null!;
    /// <summary>The same size the scene gives Settings and Quit, so the column stays one width.</summary>
    private static readonly Vector2 ButtonSize = new(280, 64);

    private Button? _firstScenario;
    private Button _settingsButton = null!;
    private Button _quitButton = null!;
    private SettingsOverlay? _settings;

    public override void _Ready()
    {
        // The first scene the process shows, so this is where the engine stops running on the
        // values in project.godot and starts running on the player's.
        Settings.ApplyTo(GetTree());

        _titleLabel = GetNode<Label>("CenterContainer/VBoxContainer/TitleLabel");
        _versionLabel = GetNode<Label>("CenterContainer/VBoxContainer/VersionLabel");
        _settingsButton = GetNode<Button>("CenterContainer/VBoxContainer/SettingsButton");
        _quitButton = GetNode<Button>("CenterContainer/VBoxContainer/QuitButton");

        _titleLabel.Text = GameInfo.Title;
        _versionLabel.Text = GameInfo.DisplayVersion;

        AddScenarioButtons();
        _settingsButton.Pressed += OnSettingsPressed;
        _quitButton.Pressed += OnQuitPressed;

        // Platforms where the OS owns app lifetime have no business showing a Quit button.
        _quitButton.Visible = OS.GetName() is not ("Android" or "iOS" or "Web");

        (_firstScenario ?? _settingsButton).GrabFocus();
    }

    /// <summary>
    /// One button per scenario, in manifest order, where Play was: the Introduction first, then
    /// Free play (<c>2026-12-12-projection-panel-and-campaign-intro-design.md</c>, Decision 17).
    /// The first takes focus, so a new player pressing Enter lands in the Introduction. A separate
    /// scenario-selection screen was rejected: two entries do not need a screen, and a step between
    /// the title and the game is one every player pays for. Captioned in the start screen's own
    /// title case rather than the console's capitals, to sit beside Settings and Quit.
    /// </summary>
    private void AddScenarioButtons()
    {
        var column = _settingsButton.GetParent();
        var index = _settingsButton.GetIndex();

        foreach (var scenario in ShellContent.Scenarios)
        {
            var button = new Button { Text = scenario.Label, CustomMinimumSize = ButtonSize };
            button.Pressed += () => OnScenarioPressed(scenario);
            column.AddChild(button);
            column.MoveChild(button, index++);
            _firstScenario ??= button;
        }
    }

    private void OnScenarioPressed(Dimenship.Core.Content.Scenario scenario)
    {
        ShellLaunch.NewGame(scenario);
        var error = GetTree().ChangeSceneToFile(GameScenePath);
        if (error != Error.Ok)
        {
            GD.PushError($"Failed to load {GameScenePath}: {error}");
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
