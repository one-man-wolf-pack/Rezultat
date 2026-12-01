using Rezultat;

internal static class Case
{
    internal static Maybe<int> Create() => Maybe.None; // expect: CS0117
}
