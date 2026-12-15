using Rezultat;
using Rezultat.Fallbacks;

internal static class Case
{
    internal static int Observe(Result<int, string> result) => result.ValueOr(0);
}
