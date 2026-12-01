using Rezultat;

internal static class Case
{
    internal static Result<int, string> Create() => Result.Ok(5); // expect: CS0305
}
