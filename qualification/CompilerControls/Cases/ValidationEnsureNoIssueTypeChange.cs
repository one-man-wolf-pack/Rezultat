using Rezultat;

internal static class Case
{
    internal static object Observe(Validation<int, string> validation) => validation.Ensure(static _ => false, static value => value); // expect: CS0029,CS1662
}
