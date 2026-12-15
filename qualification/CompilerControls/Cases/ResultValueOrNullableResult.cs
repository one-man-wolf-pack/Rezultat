using Rezultat;
using Rezultat.Fallbacks;

internal static class Case
{
    internal static int Observe(Result<string?, int> result) => result.ValueOr("x").Length; // expect: CS8602
}
