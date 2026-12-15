using Rezultat;
using Rezultat.Fallbacks;

internal static class Case
{
    internal static string Observe(Result<string, int> result) => result.ValueOr(null); // expect: CS8603,CS8620
}
