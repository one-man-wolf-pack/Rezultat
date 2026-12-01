using Rezultat;

internal static class Case
{
    internal static Maybe<string?> Create(string? value) => Maybe.FromNullable(value); // expect: CS8619
}
