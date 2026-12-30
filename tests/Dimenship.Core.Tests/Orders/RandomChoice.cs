namespace Dimenship.Core.Tests.Orders;

/// <summary>One of a list at random, by a single draw. Test support.</summary>
internal static class RandomChoice
{
    public static T OneOf<T>(this Random numbers, IReadOnlyList<T> of) => of[numbers.Next(of.Count)];
}
