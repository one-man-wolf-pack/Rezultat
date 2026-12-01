using Rezultat;

internal static class Case
{
    internal static bool Observe(Result<int, string> result) => result.IsFailure; // expect: CS1061
}
