using Rezultat;

internal static class Case
{
    internal static bool Observe(Result<int, string> result) => result == 5; // expect: CS0019
}
