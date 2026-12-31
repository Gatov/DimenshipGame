using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;

namespace Dimenship.ShellModel.Demo;

/// <summary>
/// What a fighter with an enemy in front of it does as its armour goes, by its program alone: the reading behind the demo's lesson of the lost fight
/// (<c>2026-12-30-pgc-demo-fights-design.md</c>, Decision 5).
/// <para>
/// <b>It runs the program and does not read its text.</b> The same retreat can be written under another comparison, in an <c>else</c> or in another rule, and
/// a lesson that looked for the shipped line would pass a program that still runs, or refuse one that does not. The kernel's own
/// <see cref="RuleRunner"/> walks it, over a bot that only has armour and a target.
/// </para>
/// </summary>
public static class HurtFighter
{
    /// <summary>
    /// The least armour asked about, in percent. Not 0: the shipped Stand Off goes home under 15 and wins its fights, so a lesson that asked for a bot that
    /// never leaves would teach that a good program is wrong.
    /// </summary>
    public const int LeastArmour = 15;

    private static readonly TacticId Retreat = new("retreat");
    private static readonly TargetKindId Enemy = new("enemy");

    /// <summary>Whether a bot on this program fights on at any armour from <see cref="LeastArmour"/> up, while it can fire and has an enemy.</summary>
    public static bool StaysInTheFight(FacilityProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        return Enumerable.Range(LeastArmour, 100 - LeastArmour + 1).All(armour =>
        {
            var bot = new Bot(armour);
            RuleRunner.Run(program, bot);
            return !bot.Leaves;
        });
    }

    /// <summary>
    /// One cycle of a bot with an enemy for its target, this much armour, no cargo and a gun that fires. Like the kernel's it lets the target go as it is
    /// sent home, so a rule below may take one again; that there is one to take is assumed, since the question is of a fight not yet over.
    /// </summary>
    private sealed class Bot(int armour) : IProgramCycle
    {
        /// <summary>Well inside every weapon's range, in milli-metres, so that a rule about a far enemy does not answer for one about armour.</summary>
        private const long Near = 50_000;

        private bool _hasTarget = true;
        private bool _goesHome;
        private TacticId? _flies;

        public bool Leaves => _goesHome || _flies == Retreat;

        public int ArmourPercent => armour;

        public long? TargetDistance => _hasTarget ? Near : null;

        public int CargoPercentFull => 0;

        public int StoragePercentFull => 0;

        public bool Holds(Fact fact) => fact == Fact.HasNoTarget && !_hasTarget;

        public long Need(ItemId item) => 0;

        public long Stock(ItemId item) => 0;

        public bool Any(TargetKindId kind, IReadOnlyList<TargetStage> where) => false;

        public bool? StockCovers(ItemId item, int runs) => null;

        public void Do(RuleStep action)
        {
            switch (action)
            {
                case SetTactics tactics:
                    _flies = tactics.Tactic;
                    break;
                case ReturnToCraft:
                    (_goesHome, _hasTarget) = (true, false);
                    break;
                case DropTarget:
                    _hasTarget = false;
                    break;
                case SetTarget target when target.Kind == Enemy:
                    (_goesHome, _hasTarget) = (false, true);
                    break;
            }
        }
    }
}
