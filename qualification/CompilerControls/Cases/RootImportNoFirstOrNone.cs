using Rezultat;

internal static class Case
{
    internal static object Observe(int[] items) => items.FirstOrNone(); // expect: CS1061
}
