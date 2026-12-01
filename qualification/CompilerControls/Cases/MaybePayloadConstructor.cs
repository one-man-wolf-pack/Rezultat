using Rezultat;

internal static class Case
{
    internal static Maybe<int> Create() => new Maybe<int>(5); // expect: CS1729
}
