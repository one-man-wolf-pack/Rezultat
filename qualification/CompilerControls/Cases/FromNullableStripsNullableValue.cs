using Rezultat;

internal static class Case
{
    internal static Maybe<int?> Create(int? value) => Maybe.FromNullable(value); // expect: CS0029
}
