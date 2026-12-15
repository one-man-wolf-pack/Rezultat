using Rezultat;

internal static class Case
{
    internal static int Observe(Result<int, string> result) => result.ValueOr(0); // expect: CS1061
}
