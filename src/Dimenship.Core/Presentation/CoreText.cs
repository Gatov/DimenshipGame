using System.Globalization;

namespace Dimenship.Core.Presentation;

/// <summary>
/// An amount of micro-cores as text, from thousandths of one
/// (<c>docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md</c>, Decision 1). Each form rounds down: rounded to the nearest,
/// what is free would sometimes read as enough while the room beside it waits.
/// </summary>
public static class CoreText
{
    /// <summary>What is in use or free, always with one decimal, so that a figure which changes every few ticks keeps its width: <c>12.4</c>, <c>5.0</c>.</summary>
    public static string Reading(long milliCores) =>
        string.Create(CultureInfo.InvariantCulture, $"{milliCores / 1_000}.{milliCores % 1_000 / 100}");

    /// <summary>With two decimals, for one facility's own share: a program's step is 0.05, which one decimal would hide.</summary>
    public static string Fine(long milliCores) =>
        string.Create(CultureInfo.InvariantCulture, $"{milliCores / 1_000}.{milliCores % 1_000 / 10:00}");

    /// <summary>An authored amount, which drops a zero: <c>23</c>, <c>4.5</c>.</summary>
    public static string Figure(long milliCores)
    {
        var tenths = milliCores % 1_000 / 100;
        return tenths == 0 ? (milliCores / 1_000).ToString(CultureInfo.InvariantCulture) : Reading(milliCores);
    }
}
