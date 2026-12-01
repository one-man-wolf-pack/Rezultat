using Rezultat;

internal static class Case
{
    internal static int Observe(Maybe<string?> maybe) => maybe.ValueOr("x").Length; // expect: CS8602
}
