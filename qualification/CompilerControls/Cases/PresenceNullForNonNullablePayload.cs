using Rezultat;

internal static class Case
{
    internal static Presence<string> Observe() => Presence<string>.Value(null); // expect: CS8625
}
