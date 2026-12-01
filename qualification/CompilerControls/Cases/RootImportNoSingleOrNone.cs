using Rezultat;

internal static class Case
{
    internal static object Observe(int[] items) => items.SingleOrNone(); // expect: CS1061
}
