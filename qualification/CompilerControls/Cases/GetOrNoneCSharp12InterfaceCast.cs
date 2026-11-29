using Rezultat;
using Rezultat.Collections;

internal static class Case
{
    internal static Maybe<int> Observe(Dictionary<string, int> source) => ((IReadOnlyDictionary<string, int>)source).GetOrNone("key");
}
