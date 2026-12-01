using Rezultat;

internal static class Case
{
    internal static object Observe(string? text) => Presence.FromNullable(text); // expect: CS0305
}
