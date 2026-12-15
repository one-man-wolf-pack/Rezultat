using Rezultat;

namespace LegacyFallbackRecipes;

// A consumer helper written before the library had ValueOr, with the same signature as the library operation.
internal static class ResultRecipes {
    public static int Calls { get; set; }

    public static T ValueOr<T, TError>(this Result<T, TError> result, T fallback) {
        Calls++;
        return result.TryGetValue(out var value, out _) ? value : fallback;
    }
}
