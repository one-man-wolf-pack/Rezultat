using Rezultat;

internal static class Case
{
    internal static Presence<string?> Observe() => Presence<string?>.Null; // expect: CS8714
}
