using Rezultat;

internal static class Case
{
    internal static bool Observe(Maybe<int> maybe) => maybe.IsNone; // expect: CS1061
}
