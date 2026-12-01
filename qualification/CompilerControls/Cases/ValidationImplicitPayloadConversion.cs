using Rezultat;

internal static class Case
{
    internal static Validation<int, string> Observe() => 1; // expect: CS0029
}
