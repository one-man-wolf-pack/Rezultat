using Rezultat.Fallbacks;

namespace Rezultat.Tests;

public sealed class ResultValueOrTests {
    [Fact]
    public void ValueOr_on_success_returns_payload_instead_of_a_different_fallback() {
        Result<int, string>.Ok(1).ValueOr(2).ShouldBe(1);
    }

    [Fact]
    public void ValueOr_on_success_keeps_null_and_default_payloads() {
        Result<string?, int>.Ok(null).ValueOr("fallback").ShouldBeNull();
        Result<int, string>.Ok(default).ValueOr(7).ShouldBe(0);
        Result<Guid, string>.Ok(default).ValueOr(Guid.NewGuid()).ShouldBe(Guid.Empty);
    }

    [Fact]
    public void ValueOr_on_success_keeps_reference_identity() {
        var payload = new ReferenceProbe(1);

        Result<ReferenceProbe, string>.Ok(payload).ValueOr(new ReferenceProbe(2)).ShouldBeSameAs(payload);
        payload.EqualsCalls.ShouldBe(0);
    }

    [Fact]
    public void ValueOr_on_failure_returns_the_exact_fallback_without_touching_the_error() {
        var error = new ReferenceProbe(1) { ThrowOnEquals = true, ThrowOnHash = true, ThrowOnToString = true };
        var fallback = new ReferenceProbe(2);

        Result<ReferenceProbe, ReferenceProbe>.Error(error).ValueOr(fallback).ShouldBeSameAs(fallback);
        (error.EqualsCalls, error.HashCalls, error.ToStringCalls).ShouldBe((0, 0, 0));
    }

    [Fact]
    public void ValueOr_on_failure_returns_a_permitted_null_fallback() {
        Result<string?, string>.Error("e").ValueOr(null).ShouldBeNull();
        Result<int?, string?>.Error(null).ValueOr(null).ShouldBeNull();
    }

    [Fact]
    public void ValueOr_on_uninitialized_receiver_throws_after_the_fallback_is_evaluated() {
        int evaluations = 0;

        Should.Throw<InvalidOperationException>(() => default(Result<int, string>).ValueOr(++evaluations));
        evaluations.ShouldBe(1);
    }

    [Fact]
    public void ValueOr_evaluates_the_fallback_argument_once_also_on_success() {
        int evaluations = 0;

        Result<int, string>.Ok(5).ValueOr(++evaluations).ShouldBe(5);
        evaluations.ShouldBe(1);
    }

    [Fact]
    public void ValueOr_returns_nested_carriers_and_tasks_as_ordinary_payloads() {
        var task = Task.FromResult(1);

        Result<Result<int, string>, string>.Ok(default).ValueOr(Result<int, string>.Ok(1)).IsInitialized.ShouldBeFalse();
        Result<Task<int>, string>.Ok(task).ValueOr(Task.FromResult(2)).ShouldBeSameAs(task);
    }

    [Fact]
    public void ValueOr_is_callable_through_its_static_owner() {
        ResultFallbackExtensions.ValueOr(Result<int, string>.Error("e"), 3).ShouldBe(3);
    }
}
