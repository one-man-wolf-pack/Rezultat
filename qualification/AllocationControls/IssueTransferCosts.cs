using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Rezultat;
using Rezultat.Collections;

namespace Rezultat.Qualification.AllocationControls;

// Terminal issue-buffer transfer of the Validation collection operations. Two Invalid slices fill the
// accumulation builder exactly, so the frozen issues need no second buffer: each form stays within 1.5x
// of Zip over the same prepared operands, which creates exactly one result buffer. The other workloads
// grow the builder by BCL policy; they are reported without a budget.
internal static class IssueTransferCosts {
    private const int LargeSlice = 512;
    private const int SmallInvalids = 1024;

    private static readonly Validation<int, string> _largeLeft = Validation<int, string>.InvalidMany([.. Enumerable.Range(0, LargeSlice).Select(static i => $"l{i}")]);
    private static readonly Validation<int, string> _largeRight = Validation<int, string>.InvalidMany([.. Enumerable.Range(0, LargeSlice).Select(static i => $"r{i}")]);
    private static readonly Validation<int, string> _largeThird = Validation<int, string>.InvalidMany([.. Enumerable.Range(0, LargeSlice).Select(static i => $"t{i}")]);
    private static readonly Validation<int, string>[] _twoLarge = [_largeLeft, _largeRight];
    private static readonly Validation<int, string>[] _threeLarge = [_largeLeft, _largeRight, _largeThird];
    private static readonly Validation<int, string>[] _manySmall = [.. Enumerable.Range(0, SmallInvalids).Select(static i => Validation<int, string>.Invalid($"s{i}"))];

    private static readonly ImmutableArray<string> _twoLargeIssues = Concat(_twoLarge);
    private static readonly ImmutableArray<string> _threeLargeIssues = Concat(_threeLarge);
    private static readonly ImmutableArray<string> _manySmallIssues = Concat(_manySmall);

    private static Validation<int, string> _intSink;
    private static Validation<int[], string> _arraySink;
    private static Validation<Unit, string> _unitSink;
    private static string[]? _bufferSink;

    public static int Run() {
        (string Name, Action<int> Kernel, Func<bool> Expected)[] workloads =
        [
            ("Zip of two 512-issue Invalid", ZipTwoLarge, static () => Holds(_intSink, _twoLargeIssues)),
            ("Sequence of two 512-issue Invalid", SequenceTwoLarge, static () => Holds(_arraySink, _twoLargeIssues)),
            ("Traverse of two 512-issue Invalid", TraverseTwoLarge, static () => Holds(_arraySink, _twoLargeIssues)),
            ("ValidateAll of two 512-issue Invalid", ValidateAllTwoLarge, static () => Holds(_unitSink, _twoLargeIssues)),
            ("ValidateAll(f) of two 512-issue Invalid", ValidateAllSelectorTwoLarge, static () => Holds(_unitSink, _twoLargeIssues)),
            ("ValidateAll of three 512-issue Invalid", ValidateAllThreeLarge, static () => Holds(_unitSink, _threeLargeIssues)),
            ("ValidateAll of 1024 one-issue Invalid", ValidateAllManySmall, static () => Holds(_unitSink, _manySmallIssues)),
            ("Sequence of 1024 one-issue Invalid", SequenceManySmall, static () => Holds(_arraySink, _manySmallIssues)),
        ];

        int failures = 0;
        foreach (var (name, kernel, expected) in workloads) {
            _intSink = default;
            _arraySink = default;
            _unitSink = default;
            kernel(1);
            bool passed = expected();
            Console.WriteLine($"{(passed ? "PASS" : "FAIL")} {name} produces the expected issues");
            failures += passed ? 0 : 1;
        }

        if (failures != 0) {
            Console.WriteLine("FAIL issue-transfer workloads differ from their expected results; comparisons skipped");
            return failures;
        }

        double zip = CostMeasurement.Measure(ZipTwoLarge).Bytes;
        foreach (var (name, kernel) in new (string, Action<int>)[] {
                     ("Sequence", SequenceTwoLarge), ("Traverse", TraverseTwoLarge),
                     ("ValidateAll", ValidateAllTwoLarge), ("ValidateAll(f)", ValidateAllSelectorTwoLarge) }) {
            double bytes = CostMeasurement.Measure(kernel).Bytes;
            bool passed = bytes < zip * 1.5;
            Console.WriteLine($"{(passed ? "PASS" : "FAIL")} {name} of two 512-issue Invalid transfers its exact issue buffer (within 1.5x of Zip): {bytes} vs Zip {zip} B/op");
            failures += passed ? 0 : 1;
        }

        double threeBuffer = CostMeasurement.Measure(static n => AllocateBuffers(n, _threeLargeIssues.Length)).Bytes;
        double smallBuffer = CostMeasurement.Measure(static n => AllocateBuffers(n, _manySmallIssues.Length)).Bytes;
        Console.WriteLine($"INFO ValidateAll of three 512-issue Invalid: {CostMeasurement.Measure(ValidateAllThreeLarge).Bytes} B/op; one issue array {threeBuffer} B (no budget)");
        Console.WriteLine($"INFO ValidateAll of 1024 one-issue Invalid: {CostMeasurement.Measure(ValidateAllManySmall).Bytes} B/op; one issue array {smallBuffer} B (no budget)");
        Console.WriteLine($"INFO Sequence of 1024 one-issue Invalid: {CostMeasurement.Measure(SequenceManySmall).Bytes} B/op; one issue array {smallBuffer} B (no budget)");
        Console.WriteLine($"issue-transfer sink: {(_bufferSink?.Length ?? 0) + (_intSink.IsInitialized ? 1 : 0)}");
        return failures;
    }

    private static ImmutableArray<string> Concat(Validation<int, string>[] outcomes) =>
        [.. outcomes.SelectMany(static outcome => outcome.TryGetValue(out _, out var issues) ? [] : (IEnumerable<string>)issues)];

    private static bool Holds<T>(Validation<T, string> outcome, ImmutableArray<string> expected) =>
        !outcome.TryGetValue(out _, out var issues) && issues.SequenceEqual(expected);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void AllocateBuffers(int n, int length) {
        for (int i = 0; i < n; i++) {
            _bufferSink = new string[length];
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ZipTwoLarge(int n) {
        for (int i = 0; i < n; i++) {
            _intSink = _largeLeft.Zip(_largeRight, static (a, b) => a + b);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void SequenceTwoLarge(int n) {
        for (int i = 0; i < n; i++) {
            _arraySink = _twoLarge.Sequence();
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void TraverseTwoLarge(int n) {
        for (int i = 0; i < n; i++) {
            _arraySink = _twoLarge.Traverse(static outcome => outcome);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ValidateAllTwoLarge(int n) {
        for (int i = 0; i < n; i++) {
            _unitSink = _twoLarge.ValidateAll();
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ValidateAllSelectorTwoLarge(int n) {
        for (int i = 0; i < n; i++) {
            _unitSink = _twoLarge.ValidateAll(static outcome => outcome);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ValidateAllThreeLarge(int n) {
        for (int i = 0; i < n; i++) {
            _unitSink = _threeLarge.ValidateAll();
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ValidateAllManySmall(int n) {
        for (int i = 0; i < n; i++) {
            _unitSink = _manySmall.ValidateAll();
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void SequenceManySmall(int n) {
        for (int i = 0; i < n; i++) {
            _arraySink = _manySmall.Sequence();
        }
    }
}
