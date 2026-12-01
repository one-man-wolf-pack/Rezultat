using Rezultat;

internal static class Case
{
    internal static Result<int, Base> Observe(Result<int, Derived> left, Result<int, Derived> right) => left.Zip(right, static (a, b) => a + b); // expect: CS0029
}

internal class Base;

internal sealed class Derived : Base;
