using Rezultat;

internal static class Case
{
    internal static Result<int, string> Create() => Result<int, string>.Ok(5); // expect: CS0029

    internal static Result<int, string> Neighbor() => 5;
}
