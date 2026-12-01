using Rezultat;

internal static class Case
{
    internal static int Observe(Maybe<int> maybe)
    {
        var (isSome, value) = maybe; // expect: CS0411,CS8129,CS8130
        return isSome ? value : 0;
    }
}
