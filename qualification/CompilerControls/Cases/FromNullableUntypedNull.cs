using Rezultat;

internal static class Case
{
    internal static object Create() => Maybe.FromNullable(null); // expect: CS0411
}
