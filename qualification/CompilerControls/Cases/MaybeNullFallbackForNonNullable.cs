using Rezultat;

internal static class Case
{
    internal static string Observe(Maybe<string> maybe) => maybe.ValueOr(null); // expect: CS8625
}
