namespace Dimenship.Core.Programs;

/// <summary>
/// One stage of a target's picker (target picker spec, Decision 1): a filter or a sort key, held in the list under a
/// <c>target = kind</c> action. A step of its own, so the stages sit in the program's one tree and are addressed,
/// printed, checked, saved and dragged as every other step is; a second tree for them would be a second place a
/// stage could stand that the check never sees. It belongs only in a target's list, which <see cref="ProgramCheck"/>
/// holds it to.
/// </summary>
public abstract record TargetStage : RuleStep;

/// <summary>
/// <c>where property cmp amount</c>: keeps the things whose number compares true. The amount is in the property's
/// kernel unit, milli-units for <c>kg</c> and <c>m</c> and a plain count otherwise.
/// </summary>
public sealed record WhereNumber(string Property, Comparison Compare, long Amount) : TargetStage;

/// <summary><c>where property = value</c> or <c>!=</c>: keeps the things whose tag is, or is not, that value.</summary>
public sealed record WhereTag(string Property, Comparison Compare, string Value) : TargetStage;

/// <summary>
/// <c>sort by property low first</c> or <c>high first</c>. The first sort is the primary key and each later one breaks
/// the ties of those above it, read top to bottom as every list in a program is.
/// </summary>
public sealed record SortBy(string Property, SortOrder Order) : TargetStage;

/// <summary>Which end of a sort comes first. Appended to, never reordered: a program's JSON names it.</summary>
public enum SortOrder
{
    Low,
    High,
}
