using Rezultat;

internal static class Case
{
    internal static object Observe(int[] items) => items.LastOrNone(); // expect: CS1061
}
