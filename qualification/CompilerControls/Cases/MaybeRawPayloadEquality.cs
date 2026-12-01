using Rezultat;

internal static class Case
{
    internal static bool Observe(Maybe<int> maybe) => maybe == 5; // expect: CS0019
}
