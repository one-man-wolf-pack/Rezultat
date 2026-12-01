using Rezultat;

internal static class Case
{
    internal static object Observe(Result<int, string> result) => result.Ensure(static _ => false, static value => value); // expect: CS0029,CS1662
}
