using Rezultat;

internal static class Case
{
    internal static Presence<int?> Observe() => Presence<int?>.Null; // expect: CS8714
}
