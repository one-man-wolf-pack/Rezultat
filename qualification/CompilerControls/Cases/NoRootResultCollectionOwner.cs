using Rezultat;
using Rezultat.Collections;

internal static class Case
{
    internal static object Observe(int[] items) => ResultExtensions.Traverse(items, static item => Result<int, string>.Ok(item)); // expect: CS1501
}
