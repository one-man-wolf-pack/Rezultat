using Rezultat;

internal static class Case
{
    internal static Result<int, string> Create() => 5; // expect: CS0029
}
