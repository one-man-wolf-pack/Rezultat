using Rezultat;

internal static class Case
{
    internal static Maybe<string> Create() => Maybe<string>.Some(null); // expect: CS8625
}
