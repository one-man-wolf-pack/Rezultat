using Rezultat;

internal static class Case
{
    internal static int Observe(Result<int, string> result)
    {
        (int value, string error) = result; // expect: CS0411,CS8129
        return value + error.Length;
    }
}
