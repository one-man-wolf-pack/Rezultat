using Rezultat;

internal static class Case
{
    internal static object Observe() => new Validation<int, string>(1); // expect: CS1729
}
