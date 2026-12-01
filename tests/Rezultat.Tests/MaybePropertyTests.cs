using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;

namespace Rezultat.Tests;

public static class MaybeValues {
    public static Arbitrary<Maybe<string?>> NullableStrings() =>
        Gen.OneOf(
                Gen.Constant(Maybe<string?>.None),
                NullableStringDomain.Generator.Select(Maybe<string?>.Some))
            .ToArbitrary();

    public static Arbitrary<Maybe<int>> SmallInts() =>
        Gen.OneOf(
                Gen.Constant(Maybe<int>.None),
                Gen.Choose(-3, 3).Select(Maybe<int>.Some))
            .ToArbitrary();
}

[Properties(Arbitrary = [typeof(MaybeValues)])]
public sealed class MaybePropertyTests {
    [Property]
    public bool Equality_is_reflexive(Maybe<string?> maybe) {
        var copy = maybe;

        return maybe.Equals(copy) && maybe == copy && !(maybe != copy) && maybe.GetHashCode() == copy.GetHashCode();
    }

    [Property]
    public bool Equality_forms_agree_and_are_symmetric(Maybe<string?> left, Maybe<string?> right) =>
        left.Equals(right) == (left == right)
        && left != right == !(left == right)
        && left.Equals((object)right) == left.Equals(right)
        && EqualityComparer<Maybe<string?>>.Default.Equals(left, right) == left.Equals(right)
        && left.Equals(right) == right.Equals(left);

    [Property]
    public bool Equal_values_have_equal_hashes(Maybe<int> left, Maybe<int> right) =>
        !left.Equals(right) || left.GetHashCode() == right.GetHashCode();

    [Property]
    public bool Values_are_equal_exactly_for_same_alternative_and_payload(Maybe<int> left, Maybe<int> right) {
        bool leftSome = left.TryGetValue(out int leftValue);
        bool rightSome = right.TryGetValue(out int rightValue);

        return left.Equals(right) == (leftSome == rightSome && (!leftSome || leftValue == rightValue));
    }

    [Property]
    public Property Some_round_trips_through_observation() => Prop.ForAll(NullableStringDomain.Arbitrary, SomeRoundTrips);

    [Property]
    public bool Observations_agree_on_alternative(Maybe<int> maybe, int fallback) {
        bool some = maybe.TryGetValue(out int value);

        return some == maybe.IsSome
            && maybe.ValueOr(fallback) == (some ? value : fallback)
            && maybe.ValueOrElse(() => fallback) == maybe.ValueOr(fallback)
            && maybe.Match(v => v, () => fallback) == maybe.ValueOr(fallback);
    }

    [Property]
    public Property FromNullable_matches_presence_of_reference() => Prop.ForAll(NullableStringDomain.Arbitrary, FromNullableMatchesReference);

    [Property]
    public bool FromNullable_matches_presence_of_value(int? value) =>
        Maybe.FromNullable(value) == (value.HasValue ? Maybe<int>.Some(value.Value) : Maybe<int>.None);

    public static TheoryData<Maybe<string?>, Maybe<string?>, bool> NullPayloadPairs => new() {
        { Maybe<string?>.Some(null), Maybe<string?>.Some(null), true },
        { Maybe<string?>.Some(null), Maybe<string?>.None, false },
        { Maybe<string?>.Some(null), Maybe<string?>.Some(""), false },
        { Maybe<string?>.Some(""), Maybe<string?>.Some(null), false },
    };

    [Theory]
    [MemberData(nameof(NullPayloadPairs))]
    public void Equality_laws_hold_for_null_payloads(Maybe<string?> left, Maybe<string?> right, bool equal) {
        Equality_is_reflexive(left).ShouldBeTrue();
        Equality_is_reflexive(right).ShouldBeTrue();
        Equality_forms_agree_and_are_symmetric(left, right).ShouldBeTrue();
        left.Equals(right).ShouldBe(equal);
        if (equal) {
            left.GetHashCode().ShouldBe(right.GetHashCode());
        }
    }

    [Fact]
    public void Null_payload_round_trips_and_FromNullable_maps_null_to_None() {
        SomeRoundTrips(null).ShouldBeTrue();
        FromNullableMatchesReference(null).ShouldBeTrue();
        Maybe.FromNullable((string?)null).ShouldBe(Maybe<string>.None);
    }

    private static bool SomeRoundTrips(string? value) {
        var maybe = Maybe<string?>.Some(value);

        return maybe.IsSome
            && maybe.TryGetValue(out string? observed) && observed == value
            && maybe.ValueOr("fallback") == value
            && maybe.Match(v => v == value, () => false);
    }

    private static bool FromNullableMatchesReference(string? value) =>
        Maybe.FromNullable(value) == (value is null ? Maybe<string>.None : Maybe<string>.Some(value));
}
