using Rezultat;

internal static class Case
{
    internal static object Observe(Maybe<int>[] maybes) => maybes.Values(); // expect: CS1061
}
