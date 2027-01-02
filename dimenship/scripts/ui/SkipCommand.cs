using System;
using Dimenship.Core.Simulation;
using Dimenship.ShellModel;
using Dimenship.ShellModel.Demo;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The status bar's SKIP in this shell (<c>docs/superpowers/specs/2027-01-02-skip-to-the-next-event-design.md</c>): what
/// it stands on, its question, and the jump. A plain class <see cref="ShellRoot"/> builds and wires, as it does the demo's
/// host and the layout's controller, so the shell holds the command and none of its workings.
/// <para>
/// It decides nothing itself. Whether the button is lit and what a press does are <see cref="SkipState"/>'s and
/// <see cref="SkipPress"/>'s, which are tested; where the clock stops is <see cref="FastForward"/>'s, through the driver.
/// What is left here is gathering the four facts they ask for and putting the panel on screen.
/// </para>
/// </summary>
public sealed class SkipCommand
{
    private readonly Control _shell;
    private readonly SimulationDriver _driver;
    private readonly ShellActions _actions;
    private readonly Func<DemoHost?> _demo;
    private readonly Func<Control?> _button;

    /// <summary>The snapshot <see cref="_waits"/> was counted from. The bar asks every frame, and the count changes only with it.</summary>
    private WorldSnapshot? _counted;
    private WaitCount _waits;

    private SkipAsk? _ask;

    /// <param name="shell">What the question is a child of: the shell's root, so it stands over every zone.</param>
    /// <param name="demo">The demo's host, null outside a Campaign, read per use: it is built after this is.</param>
    /// <param name="button">The bar's button, which the question stands over; null until the bar is built.</param>
    public SkipCommand(Control shell, SimulationDriver driver, ShellActions actions, Func<DemoHost?> demo, Func<Control?> button)
    {
        _shell = shell;
        _driver = driver;
        _actions = actions;
        _demo = demo;
        _button = button;
    }

    /// <summary>
    /// What SKIP stands on this frame. The story's reply, the fault and the held keys are asked each time, because none of
    /// them comes with a snapshot: a briefing rises and a settings menu opens over a paused vessel too.
    /// </summary>
    public SkipState State
    {
        get
        {
            var snapshot = _driver.Snapshot;
            if (!ReferenceEquals(snapshot, _counted))
            {
                _counted = snapshot;
                _waits = FastForward.Count(snapshot);
            }

            return new SkipState(
                _waits,
                StoryPending: _demo()?.StoryPending ?? false,
                Faulted: _driver.FaultMessage is not null,
                Held: _actions.Suspended);
        }
    }

    /// <summary>A press of SKIP, by the button or by its key.</summary>
    public void Request()
    {
        switch (SkipPress.Of(State, asking: _ask is not null, Settings.Current.Gameplay.AskBeforeSkip))
        {
            case SkipAnswer.Ask:
                Ask();
                break;
            case SkipAnswer.Jump:
                Jump();
                break;
        }
    }

    private void Ask()
    {
        var ask = new SkipAsk(() => State, _button) { Name = "SkipAsk" };
        ask.Closed += () => _ask = null;
        ask.Confirmed += dontAsk =>
        {
            // Written on SKIP alone: ticked and then BACK, the player has said nothing yet.
            if (dontAsk)
            {
                var current = Settings.Current;
                Settings.Change(current with { Gameplay = current.Gameplay with { AskBeforeSkip = false } }, _shell.GetTree());
            }

            Jump();
        };

        _ask = ask;
        _shell.AddChild(ask);
    }

    /// <summary>
    /// The jump, worked out from this moment and not from when the question went up: the vessel ran on behind it. Asked
    /// once more whether there is anything to run to, for the press that lands in the frame the last wait ended.
    /// </summary>
    private void Jump()
    {
        if (!State.Lit)
        {
            return;
        }

        var demo = _demo();
        _driver.Skip(snapshot => demo?.WouldTick(snapshot) ?? false, demo?.StoryPending ?? false);
    }
}
