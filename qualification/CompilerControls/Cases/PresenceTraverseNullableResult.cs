using Rezultat;

internal static class Case
{
    internal static object Observe(Presence<int> presence) => presence.Traverse(static _ => Result<string?, int>.Ok(null)); // expect: CS8621,CS8714
}
