using Rezultat;
using Rezultat.Collections;

internal static class Case
{
    internal static Maybe<int> Observe(Dictionary<string, int> source) => MaybeCollectionExtensions.GetOrNone(source, "key"); // expect: CS0121
}
