using Rezultat;

internal static class Case
{
    internal static Unit Combine() => Unit.Value + Unit.Value; // expect: CS0019
}
