using Rezultat;

internal static class Case
{
    internal static int Observe(Maybe<int> maybe) => maybe.Value; // expect: CS1061
}
