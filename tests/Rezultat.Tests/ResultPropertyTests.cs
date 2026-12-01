using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;

namespace Rezultat.Tests;

public static class InitializedResults {
    public static Arbitrary<Result<int, string?>> IntOrNullableString() =>
        Gen.OneOf(
                ArbMap.Default.GeneratorFor<int>().Select(Result<int, string?>.Ok),
                NullableStringDomain.Generator.Select(Result<int, string?>.Error))
            .ToArbitrary();

    public static Arbitrary<Result<int, int>> SameTypeInts() =>
        Gen.OneOf(
                Gen.Choose(-3, 3).Select(Result<int, int>.Ok),
                Gen.Choose(-3, 3).Select(Result<int, int>.Error))
            .ToArbitrary();
}

[Properties(Arbitrary = [typeof(InitializedResults)])]
public sealed class ResultPropertyTests {
    [Property]
    public bool Equality_is_reflexive(Result<int, string?> result) {
        var copy = result;

        return result.Equals(copy) && result == copy && !(result != copy) && result.GetHashCode() == copy.GetHashCode();
    }

    [Property]
    public bool Equality_operators_and_object_equals_agree(Result<int, string?> left, Result<int, string?> right) =>
        left.Equals(right) == (left == right)
        && left != right == !(left == right)
        && left.Equals((object)right) == left.Equals(right)
        && left.Equals(right) == right.Equals(left);

    [Property]
    public bool Equal_results_have_equal_hashes(Result<int, int> left, Result<int, int> right) =>
        !left.Equals(right) || left.GetHashCode() == right.GetHashCode();

    [Property]
    public bool Same_type_results_are_equal_exactly_for_same_branch_and_payload(Result<int, int> left, Result<int, int> right) {
        bool leftSuccess = left.TryGetValue(out int leftValue, out int leftError);
        bool rightSuccess = right.TryGetValue(out int rightValue, out int rightError);
        bool expected = leftSuccess == rightSuccess && (leftSuccess ? leftValue == rightValue : leftError == rightError);

        return left.Equals(right) == expected;
    }

    [Property]
    public Property Ok_round_trips_through_observation() => Prop.ForAll(NullableStringDomain.Arbitrary, OkRoundTrips);

    [Property]
    public Property Error_round_trips_through_observation() => Prop.ForAll(NullableStringDomain.Arbitrary, ErrorRoundTrips);

    [Property]
    public bool Initialized_result_differs_from_uninitialized(Result<int, string?> result) =>
        result != default && !default(Result<int, string?>).Equals(result);

    public static TheoryData<Result<int, string?>, Result<int, string?>, bool> NullPayloadPairs => new() {
        { Result<int, string?>.Error(null), Result<int, string?>.Error(null), true },
        { Result<int, string?>.Error(null), Result<int, string?>.Error(""), false },
        { Result<int, string?>.Error(""), Result<int, string?>.Error(null), false },
        { Result<int, string?>.Error(null), Result<int, string?>.Ok(0), false },
    };

    [Theory]
    [MemberData(nameof(NullPayloadPairs))]
    public void Equality_laws_hold_for_null_payloads(Result<int, string?> left, Result<int, string?> right, bool equal) {
        Equality_is_reflexive(left).ShouldBeTrue();
        Equality_is_reflexive(right).ShouldBeTrue();
        Equality_operators_and_object_equals_agree(left, right).ShouldBeTrue();
        Initialized_result_differs_from_uninitialized(left).ShouldBeTrue();
        left.Equals(right).ShouldBe(equal);
        if (equal) {
            left.GetHashCode().ShouldBe(right.GetHashCode());
        }
    }

    [Fact]
    public void Null_payloads_round_trip_through_observation() {
        OkRoundTrips(null).ShouldBeTrue();
        ErrorRoundTrips(null).ShouldBeTrue();
    }

    private static bool OkRoundTrips(string? value) {
        var result = Result<string?, int>.Ok(value);

        return result.IsInitialized
            && result.IsSuccess
            && result.TryGetValue(out string? observed, out int error)
            && observed == value
            && error == 0
            && result.Match(v => v == value, _ => false);
    }

    private static bool ErrorRoundTrips(string? error) {
        var result = Result<int, string?>.Error(error);

        return result.IsInitialized
            && !result.IsSuccess
            && !result.TryGetValue(out int value, out string? observed)
            && observed == error
            && value == 0
            && result.Match(_ => false, e => e == error);
    }
}
