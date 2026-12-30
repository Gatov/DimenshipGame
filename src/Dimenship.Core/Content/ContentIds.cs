namespace Dimenship.Core.Content;

/// <summary>
/// Identifier for a class of production facility — what a facility is before one is built and
/// named. Distinct from <see cref="Simulation.ExecutorId"/>, which names the built instance:
/// "Factory Alpha" is an executor, "standard factory" is an archetype, and a scenario that
/// confused the two would let a build sheet redefine a machine's run.
/// </summary>
public readonly record struct FacilityArchetypeId(string Value)
{
    public override string ToString() => Value;
}

/// <summary>Identifier for a class of transport line.</summary>
public readonly record struct TransportArchetypeId(string Value)
{
    public override string ToString() => Value;
}

/// <summary>Identifier for a class of storage. Capacity is a property of the kind of hold.</summary>
public readonly record struct StorageArchetypeId(string Value)
{
    public override string ToString() => Value;
}

/// <summary>Identifier for a class of reactor. Filled by the fuel-burning power core work.</summary>
public readonly record struct ReactorArchetypeId(string Value)
{
    public override string ToString() => Value;
}

/// <summary>Identifier for a mission target stratum.</summary>
public readonly record struct StratumId(string Value)
{
    public override string ToString() => Value;
}

/// <summary>
/// Identifier for a power sink. A sink has no per-instance state — it draws what it draws — so a
/// scenario names one rather than describing one.
/// </summary>
public readonly record struct PowerSinkId(string Value)
{
    public override string ToString() => Value;
}

/// <summary>
/// Identifier for a kind of vessel computer. A vessel's state holds this id and nothing else of it, so a bigger computer is
/// another entry in <c>catalog/computers.json</c> and an upgrade changes one id.
/// </summary>
public readonly record struct ComputerId(string Value)
{
    public override string ToString() => Value;
}

/// <summary>
/// Identifier for a class of fitting — the equipment tier: a weapon, a drill, a sensor, an armour
/// plate, a power core. The thing that occupies a socket and grants its capability to the machine
/// holding it.
/// <para>
/// Deliberately not <c>ModuleId</c>, which is what this was called. <c>module</c> is the shipped
/// bulk commodity <i>Robot Module</i>, an ordinary factory-chain ingredient; the equipment rule
/// that fitted gear is never a line in Resource Storage is the exact opposite of what that
/// commodity does, and a reader who conflates the two makes it unstorable and breaks the chain
/// with no obvious cause. See
/// <c>docs/superpowers/specs/2026-08-21-bot-composition-design.md</c>.
/// </para>
/// <para>
/// An id space of its own and not an <see cref="Simulation.ItemId"/>, because a fitting is no item: nothing makes one to
/// stock and no storage holds one (bot equipment spec, Decision 1), and an id that could be passed for an item's would let one
/// be ordered or hauled.
/// </para>
/// </summary>
public readonly record struct FittingId(string Value)
{
    public override string ToString() => Value;
}

/// <summary>
/// Identifier for the work a tool does, <c>mining</c> or <c>evidence</c> (bot equipment spec, Decision 1). What a bot is for
/// is this and never its frame's item id, which says only what it is built on.
/// </summary>
public readonly record struct PurposeId(string Value)
{
    public override string ToString() => Value;
}

/// <summary>Identifier for what camouflage can pass for, <c>ceiling_light</c> (camouflage spec, Decision 3). Never a fitting's id: one fitting wears them all.</summary>
public readonly record struct PatternId(string Value)
{
    public override string ToString() => Value;
}

/// <summary>
/// Identifier for a kind of thing a bot can target: a rock, an enemy, the scrap an enemy leaves (target
/// picker spec, Decision 2). An id of its own and not a string, so a kind and the item a bot carries home from it can
/// never be passed for each other.
/// </summary>
public readonly record struct TargetKindId(string Value)
{
    public override string ToString() => Value;
}

/// <summary>Identifier for a way to fly a fight, <c>break_distance</c> (fighter programs spec, Decision 19).</summary>
public readonly record struct TacticId(string Value)
{
    public override string ToString() => Value;
}
