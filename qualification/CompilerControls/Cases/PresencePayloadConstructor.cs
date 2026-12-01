using Rezultat;

internal static class Case
{
    internal static Presence<int> Observe() => new Presence<int>(1); // expect: CS1729
}
