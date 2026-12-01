using Rezultat;

internal static class Case
{
    internal static object Observe(Validation<int, string>[] items) =>
        items.ValidateAll(); // expect: CS1061
}
