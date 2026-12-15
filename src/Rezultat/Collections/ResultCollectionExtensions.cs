using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Rezultat.Collections;

public static class ResultCollectionExtensions {
    private const int SmallArrayMaxLength = 16;
    private const int SmallElementMaxSize = 64;

    /// <summary>
    /// Enumerates <paramref name="source"/> once, in order, invoking <paramref name="selector"/> once per visited
    /// element. Stops at the first failure and returns its error; the rest of the sequence is not enumerated and
    /// no partial array is returned. On success returns a new array of the values in source order.
    /// The enumerator is disposed as by <see langword="foreach"/>; exceptions of the source, the selector and
    /// Dispose propagate unchanged.
    /// An empty result can be an empty array shared with other calls; do not rely on its identity.
    /// </summary>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="source"/> or <paramref name="selector"/> is null, checked in that order before enumeration.
    /// </exception>
    /// <exception cref="InvalidOperationException">The selector returned an uninitialized Result for a visited element.</exception>
    public static Result<TResult[], TError> Traverse<TSource, TResult, TError>(
        this IEnumerable<TSource> source,
        Func<TSource, Result<TResult, TError>> selector) {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(selector);
        if (source is TSource[] array) {
            if (array.Length <= SmallArrayMaxLength && Unsafe.SizeOf<TResult>() <= SmallElementMaxSize) {
                return TraverseSmallArray(array, selector);
            }

            if (array.Length == 0) {
                return Result<TResult[], TError>.Ok([]);
            }

            var first = selector(array[0]);
            if (!first.IsInitialized) {
                ThrowHelper.ThrowUninitializedReturnedResult(nameof(selector));
            }

            if (!first.TryGetValue(out var firstValue, out var firstError)) {
                return Result<TResult[], TError>.Error(firstError);
            }

            return TraverseLargeArray(array, selector, firstValue);
        }

        return TraverseCore(source, selector, ready: false);
    }

    /// <summary>
    /// Enumerates <paramref name="source"/> once, in order, and stops at the first Error, returning it without
    /// enumerating the rest of the sequence or returning a partial array. Otherwise returns a new array of the
    /// values in source order. The enumerator is disposed as by <see langword="foreach"/>; exceptions of the source
    /// and Dispose propagate unchanged.
    /// An empty result can be an empty array shared with other calls; do not rely on its identity.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is null, checked before enumeration.</exception>
    /// <exception cref="InvalidOperationException">A visited element is an uninitialized Result.</exception>
    public static Result<T[], TError> Sequence<T, TError>(this IEnumerable<Result<T, TError>> source) {
        ArgumentNullException.ThrowIfNull(source);
        return TraverseCore(source, static item => item, ready: true);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Result<TResult[], TError> TraverseSmallArray<TSource, TResult, TError>(
        TSource[] source,
        Func<TSource, Result<TResult, TError>> selector) {
        if (source.Length == 0) {
            return Result<TResult[], TError>.Ok([]);
        }

        SmallBuffer<TResult> buffer = default;
        for (int i = 0; i < source.Length; i++) {
            var result = selector(source[i]);
            if (!result.IsInitialized) {
                ThrowHelper.ThrowUninitializedReturnedResult(nameof(selector));
            }

            if (!result.TryGetValue(out var value, out var error)) {
                return Result<TResult[], TError>.Error(error);
            }

            buffer[i] = value;
        }

        var values = new TResult[source.Length];
        ((ReadOnlySpan<TResult>)buffer)[..source.Length].CopyTo(values);
        return Result<TResult[], TError>.Ok(values);
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static Result<TResult[], TError> TraverseLargeArray<TSource, TResult, TError>(
        TSource[] source,
        Func<TSource, Result<TResult, TError>> selector,
        TResult firstValue) {
        var values = new List<TResult> { firstValue };
        for (int i = 1; i < source.Length; i++) {
            var result = selector(source[i]);
            if (!result.IsInitialized) {
                ThrowHelper.ThrowUninitializedReturnedResult(nameof(selector));
            }

            if (!result.TryGetValue(out var value, out var error)) {
                return Result<TResult[], TError>.Error(error);
            }

            values.Add(value);
        }

        return Result<TResult[], TError>.Ok([.. values]);
    }

    private static Result<TResult[], TError> TraverseCore<TSource, TResult, TError>(
        IEnumerable<TSource> source,
        Func<TSource, Result<TResult, TError>> selector,
        bool ready) {
        var values = new List<TResult>();
        foreach (var item in source) {
            var result = selector(item);
            if (!result.IsInitialized) {
                if (ready) {
                    ThrowHelper.ThrowUninitializedResultElement();
                }

                ThrowHelper.ThrowUninitializedReturnedResult(nameof(selector));
            }

            if (!result.TryGetValue(out var value, out var error)) {
                return Result<TResult[], TError>.Error(error);
            }

            values.Add(value);
        }

        return Result<TResult[], TError>.Ok([.. values]);
    }

    [InlineArray(SmallArrayMaxLength)]
    private struct SmallBuffer<T> {
        private T _element0;
    }
}
