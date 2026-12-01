using Rezultat;

internal static class Case
{
    internal static object Observe(int[] items) => items.ElementAtOrNone(0); // expect: CS1061
}
