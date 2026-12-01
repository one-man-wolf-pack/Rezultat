using Rezultat;

internal static class Case
{
    internal static int Observe(Validation<int, string> validation) => validation.Value; // expect: CS1061
}
