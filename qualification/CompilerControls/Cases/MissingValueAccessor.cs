using Rezultat;

internal static class Case
{
    internal static int Observe(Result<int, string> result) => result.Value; // expect: CS1061
}
