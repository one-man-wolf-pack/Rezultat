using Rezultat;

internal static class Case
{
    internal static object Observe(Validation<int, string> validation) { var (value, issues) = validation; return value; } // expect: CS0411,CS8129,CS8130
}
