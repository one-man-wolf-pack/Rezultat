using Rezultat;

internal static class Case
{
    internal static object Observe(int[] items) => items.TryFirst(); // expect: CS1061
}
