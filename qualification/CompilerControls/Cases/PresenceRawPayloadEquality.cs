using Rezultat;

internal static class Case
{
    internal static bool Observe(Presence<string> presence) => presence == "x"; // expect: CS0019
}
