using Rezultat;

internal static class Case
{
    internal static Maybe<int> Create() => Maybe.Some(1); // expect: CS0117
}
