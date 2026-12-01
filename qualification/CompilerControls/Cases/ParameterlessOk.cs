using Rezultat;

internal static class Case
{
    internal static Result<Unit, string> Create() => Result<Unit, string>.Ok(); // expect: CS7036
}
