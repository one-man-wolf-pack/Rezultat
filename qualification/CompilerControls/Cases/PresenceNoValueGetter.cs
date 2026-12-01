using Rezultat;

internal static class Case
{
    internal static int Observe(Presence<int> presence) => presence.Value; // expect: CS0428
}
