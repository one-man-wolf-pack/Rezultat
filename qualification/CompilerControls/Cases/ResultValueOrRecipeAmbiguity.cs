using Rezultat;
using Rezultat.Fallbacks;
using Recipes;

internal static class Case
{
    internal static int Observe(Result<int, string> result) => result.ValueOr(0); // expect: CS0121
}

namespace Recipes
{
    internal static class ResultRecipes
    {
        internal static T ValueOr<T, TError>(this Result<T, TError> result, T fallback) =>
            result.TryGetValue(out var value, out _) ? value : fallback;
    }
}
