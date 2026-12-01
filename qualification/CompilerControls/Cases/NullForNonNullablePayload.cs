using Rezultat;

internal static class Case
{
    internal static Result<string, int> Create() => Result<string, int>.Ok(null); // expect: CS8625
}
