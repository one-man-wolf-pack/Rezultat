using Rezultat;

internal static class Case
{
    internal static Maybe<string> Create() => Maybe<string?>.Some("x"); // expect: CS8619
}
