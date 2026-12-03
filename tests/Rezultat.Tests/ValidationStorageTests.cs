using System.Collections.Immutable;
using System.Runtime.InteropServices;
using Rezultat.Collections;

namespace Rezultat.Tests;

public sealed class ValidationStorageTests {
    [Fact]
    public void InvalidMany_and_extraction_reuse_the_immutable_input() {
        ImmutableArray<string> input = ["a", "b"];
        var validation = Validation<int, string>.InvalidMany(input);

        validation.TryGetValue(out _, out var first).ShouldBeFalse();
        validation.TryGetValue(out _, out var second).ShouldBeFalse();
        var matched = validation.Match(static _ => default, static issues => issues);

        Backing(first).ShouldBeSameAs(Backing(input));
        Backing(second).ShouldBeSameAs(Backing(input));
        Backing(matched).ShouldBeSameAs(Backing(input));
    }

    [Fact]
    public void Single_invalid_operand_of_Zip_reuses_its_buffer_for_every_arity() {
        ImmutableArray<string> input = ["a", "b"];
        var invalid = Validation<int, string>.InvalidMany(input);
        var valid = Validation<int, string>.Valid(1);

        Backing(Issues(invalid.Zip(valid, static (a, b) => a + b))).ShouldBeSameAs(Backing(input));
        Backing(Issues(valid.Zip(invalid, static (a, b) => a + b))).ShouldBeSameAs(Backing(input));
        Backing(Issues(valid.Zip(valid, invalid, static (a, b, c) => a + b + c))).ShouldBeSameAs(Backing(input));
        Backing(Issues(valid.Zip(invalid, valid, valid, static (a, b, c, d) => a + b + c + d))).ShouldBeSameAs(Backing(input));
    }

    [Fact]
    public void Several_invalid_operands_produce_one_new_exact_buffer() {
        ImmutableArray<string> a = ["a"];
        ImmutableArray<string> b = ["b1", "b2"];
        ImmutableArray<string> d = ["d"];
        var valid = Validation<int, string>.Valid(1);

        var combined = Issues(Validation<int, string>.InvalidMany(a).Zip(
            Validation<int, string>.InvalidMany(b), valid, Validation<int, string>.InvalidMany(d), static (_, _, _, _) => 0));

        combined.ShouldBe(["a", "b1", "b2", "d"]);
        Backing(combined).Length.ShouldBe(4);
        new[] { Backing(a), Backing(b), Backing(d) }.ShouldNotContain(Backing(combined));
    }

    [Fact]
    public void AndThen_and_OrElse_pass_buffers_without_copying() {
        ImmutableArray<string> input = ["a"];
        ImmutableArray<string> replacement = ["r"];
        var invalid = Validation<int, string>.InvalidMany(input);
        var received = default(ImmutableArray<string>);

        var chained = invalid.AndThen(static value => Validation<string, string>.Valid($"{value}"));
        var replaced = invalid.OrElse(issues => { received = issues; return Validation<int, string>.InvalidMany(replacement); });

        Backing(Issues(chained)).ShouldBeSameAs(Backing(input));
        Backing(received).ShouldBeSameAs(Backing(input));
        Backing(Issues(replaced)).ShouldBeSameAs(Backing(replacement));
    }

    [Fact]
    public void Traverse_with_one_invalid_reuses_its_slice() {
        ImmutableArray<string> input = ["a", "b"];

        var result = new[] { 1, 2, 3 }.Traverse(value =>
            value == 2 ? Validation<int, string>.InvalidMany(input) : Validation<int, string>.Valid(value));

        Backing(Issues(result)).ShouldBeSameAs(Backing(input));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    public void Several_invalids_give_one_new_buffer_of_exactly_their_issues_in_every_collection_form(int invalids) {
        // Two slices fill the builder's initial capacity exactly; later slices grow it past the issue count.
        ImmutableArray<string?>[] inputs = [.. Enumerable.Range(0, invalids).Select(static index => ImmutableArray.Create<string?>("dup", null, $"{index}"))];
        string?[] expected = [.. inputs.SelectMany(static input => input)];
        var outcomes = inputs.Select(static input => Validation<int, string?>.InvalidMany(input)).ToArray();

        ImmutableArray<string?>[] results =
        [
            Issues(inputs.Traverse(static input => Validation<int, string?>.InvalidMany(input))),
            Issues(outcomes.Sequence()),
            Issues(outcomes.ValidateAll()),
            Issues(inputs.ValidateAll(static input => Validation<int, string?>.InvalidMany(input))),
        ];

        foreach (var issues in results) {
            issues.ShouldBe(expected);
            Backing(issues).Length.ShouldBe(expected.Length);
            inputs.ShouldAllBe(input => !ReferenceEquals(Backing(input), Backing(issues)));
        }

        results.Select(static issues => Backing(issues)).Distinct(ReferenceEqualityComparer.Instance).Count().ShouldBe(results.Length);
    }

    [Fact]
    public void MapIssues_fills_one_new_buffer_of_the_input_length() {
        ImmutableArray<int> input = [1, 2, 3];

        var mapped = Issues(Validation<int, int>.InvalidMany(input).MapIssues(static issue => issue * 10));

        mapped.ShouldBe([10, 20, 30]);
        Backing(mapped).Length.ShouldBe(3);
    }

    private static ImmutableArray<TIssue> Issues<T, TIssue>(Validation<T, TIssue> validation) {
        validation.TryGetValue(out _, out var issues).ShouldBeFalse();
        return issues;
    }

    private static TIssue[] Backing<TIssue>(ImmutableArray<TIssue> issues) => ImmutableCollectionsMarshal.AsArray(issues)!;
}
