using Rezultat;
using Rezultat.Collections;

internal static class Case
{
    internal static object Observe(int[] items) => items.ElementAtOrNone(^1); // expect: CS1503
}
