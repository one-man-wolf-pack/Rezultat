using System;

namespace Rezultat.Fallbacks;

public static class ResultFallbackExtensions {
    /// <summary>
    /// Returns the payload of Ok exactly as stored, including <see langword="null"/> or <c>default</c>; on Error
    /// returns <paramref name="fallback"/> and discards the error without calling its members or converting it.
    /// The fallback is an ordinary argument: C# evaluates it before the call on either branch, also when the receiver
    /// then throws. To compute a fallback only on Error or from its reason, use <c>Match</c> or ordinary branching;
    /// for a fallback that is itself a Result, use <c>OrElse</c>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The receiver is uninitialized.</exception>
    public static T ValueOr<T, TError>(this Result<T, TError> result, T fallback) =>
        result.TryGetValue(out var value, out _) ? value : fallback;
}
