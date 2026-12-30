namespace Dimenship.Core.Tests.Orders;

/// <summary>Counts of things by what they are. Test support.</summary>
internal static class Tally
{
    /// <summary>Counts one more of a thing, and answers how many there now are.</summary>
    public static int CountUp<TKey>(this Dictionary<TKey, int> counts, TKey counted) where TKey : notnull =>
        counts[counted] = counts.GetValueOrDefault(counted) + 1;
}
