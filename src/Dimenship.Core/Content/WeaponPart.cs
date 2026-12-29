namespace Dimenship.Core.Content;

/// <summary>
/// What a weapon is (drone swarm spec, Decisions 3, 8 and 9), a bot's tool or what a drone is built with. What one shot of it does
/// is <see cref="Trips.Gunnery"/>'s.
/// <para>
/// <see cref="BestRange"/> is the distance its flier circles a target at, and up to which a whole shot lands, in millimetres; from
/// there a shot falls evenly to nothing at <see cref="FarRange"/>. It fires once every <see cref="FireTicks"/>, for
/// <see cref="Damage"/>. <see cref="TurnSpeed"/> is how fast it can follow a target, in millionths of a radian a tick.
/// </para>
/// </summary>
public sealed record WeaponPart(long BestRange, long FarRange, long Damage, long FireTicks, long TurnSpeed);
