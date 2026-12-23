using Dimenship.Core.Simulation;

namespace Dimenship.Core.Presentation;

/// <summary>What kind of thing a room's wait is about; see <see cref="WaitSubject"/>.</summary>
public enum WaitSubjectKind
{
    /// <summary>A storage, the main hold today: <c>STORAGE FULL</c>, <c>… · STORAGE IS FULL</c>.</summary>
    Storage,

    /// <summary>Another facility: the factory that will make the parts, a room of a loop, a reactor that is busy or short.</summary>
    Facility,

    /// <summary>The order list: <c>ORDERS HELD</c>, which only a release in it ends.</summary>
    Orders,

    /// <summary>A launch pad: <c>MINING ONLY</c>, which only a mining trip ends.</summary>
    LaunchPad,
}

/// <summary>
/// The thing a room's wait is about, the subject of its sentence's last clause, so the inspector can offer a button
/// that takes the player to it (issue #80, UX-05): <c>STORAGE FULL</c> names the main hold, <c>FACTORY ALPHA WILL MAKE
/// THEM</c> names Factory Alpha.
/// <para>
/// It travels with the words, in <see cref="WaitReading"/>, and is chosen by the same branch that chose them. A
/// second lookup in the shell of what a wait "meant" would be a second reading of one wait, and the two would drift
/// apart the first time a sentence was sharpened (the one-place rule of <see cref="WaitText"/>).
/// </para>
/// <para>
/// A wait only the player's program can end (<c>NO RULE LOADS THIS JOB</c>, <c>NAME A SOURCE TO LOAD</c>,
/// <c>NO RULE TAKES ORDERED WORK</c>) names nothing: the room's PROGRAM button already stands above its WAIT line. Nor
/// does a wait with nothing to go to (<c>NO POWER</c>, <c>WAITING FOR DELIVERY</c>, <c>BEING MADE</c>).
/// </para>
/// </summary>
public sealed record WaitSubject(WaitSubjectKind Kind, StorageId? Storage = null, ExecutorId? Facility = null)
{
    /// <summary>The order list.</summary>
    public static readonly WaitSubject Orders = new(WaitSubjectKind.Orders);

    /// <summary>A launch pad, whichever the shell's GO TO LAUNCH PAD would pick.</summary>
    public static readonly WaitSubject LaunchPad = new(WaitSubjectKind.LaunchPad);

    /// <summary>A storage.</summary>
    public static WaitSubject OfStorage(StorageId storage) => new(WaitSubjectKind.Storage, Storage: storage);

    /// <summary>A facility.</summary>
    public static WaitSubject OfFacility(ExecutorId facility) => new(WaitSubjectKind.Facility, Facility: facility);
}

/// <summary>A room's wait as a screen shows it: the sentence, and what it is about, or null when it is about nothing to go to.</summary>
public sealed record WaitReading(string Text, WaitSubject? Subject);
