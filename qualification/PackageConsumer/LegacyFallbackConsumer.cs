using LegacyFallbackRecipes;
using Rezultat;
using Rezultat.Qualification;

namespace PackageConsumer.LegacyFallback;

// The previous imports of a consumer with its own ValueOr: without `using Rezultat.Fallbacks;` the recipe stays bound.
internal static class LegacyFallbackConsumer {
    public static void Run(Checks checks) {
        ResultRecipes.Calls = 0;
        checks.That("same-name value or recipe keeps binding under previous imports", Result<int, string>.Error("e").ValueOr(4) == 4);
        checks.That("same-name value or recipe was called", ResultRecipes.Calls == 1);
    }
}
