using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Rezultat.Collections;
using Rezultat.Fallbacks;
using Rezultat.Linq;

namespace Rezultat.Tests;

// Member signatures are owned by src/Rezultat/PublicAPI.*.txt, which the build enforces. These tests keep only the
// exported-type set and the metadata that inventory does not record: static/readonly shape, interfaces,
// constructors, generic constraints, nullable flags and attributes, and overload priority.
public sealed class PublicSurfaceTests {
    private const BindingFlags DeclaredPublic =
        BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    [Fact]
    public void Assembly_exports_only_rfc_types() {
        var exported = typeof(Unit).Assembly.GetExportedTypes().Select(type => type.FullName).Order(StringComparer.Ordinal);

        exported.ShouldBe([
                "Rezultat.Collections.MaybeCollectionExtensions", "Rezultat.Collections.ResultCollectionExtensions",
                "Rezultat.Collections.ValidationCollectionExtensions", "Rezultat.Fallbacks.ResultFallbackExtensions",
                "Rezultat.Linq.MaybeQueryExtensions", "Rezultat.Linq.ResultQueryExtensions",
                "Rezultat.Maybe", "Rezultat.MaybeExtensions", "Rezultat.Maybe`1",
                "Rezultat.PresenceExtensions", "Rezultat.Presence`1", "Rezultat.ResultExtensions", "Rezultat.Result`2", "Rezultat.Unit",
                "Rezultat.ValidationExtensions", "Rezultat.Validation`2",
            ]);
    }

    [Fact]
    public void Result_is_a_read_only_equatable_struct_with_unconstrained_methods() {
        foreach (var argument in typeof(Result<,>).GetMethods(DeclaredPublic).SelectMany(method => method.GetGenericArguments())) {
            argument.GenericParameterAttributes.ShouldBe(GenericParameterAttributes.None);
        }
        typeof(Result<int, string>).GetInterfaces().ShouldBe([typeof(IEquatable<Result<int, string>>)]);
        typeof(Result<,>).IsValueType.ShouldBeTrue();
        typeof(Result<,>).GetCustomAttribute<System.Runtime.CompilerServices.IsReadOnlyAttribute>().ShouldNotBeNull();
    }

    [Fact]
    public void ResultExtensions_is_static_with_unconstrained_extensions_and_nullable_ToValidation() {
        var type = typeof(ResultExtensions);

        (type.IsAbstract && type.IsSealed).ShouldBeTrue();
        AssertUnconstrainedExtensions(type);
        AssertNullableConstraints(type.GetMethod(nameof(ResultExtensions.ToValidation))!, MaybeNullable, MaybeNullable);
    }

    [Fact]
    public void ResultFallbackExtensions_is_static_with_one_unconstrained_maybe_nullable_ValueOr() {
        var type = typeof(ResultFallbackExtensions);

        type.Namespace.ShouldBe("Rezultat.Fallbacks");
        (type.IsAbstract && type.IsSealed).ShouldBeTrue();
        AssertUnconstrainedExtensions(type);
        var method = type.GetMethods(DeclaredPublic).ShouldHaveSingleItem();
        method.Name.ShouldBe(nameof(ResultFallbackExtensions.ValueOr));
        AssertNullableConstraints(method, MaybeNullable, MaybeNullable);
    }

    [Fact]
    public void ValidationExtensions_is_root_static_with_unconstrained_nullable_ToResult() {
        var type = typeof(ValidationExtensions);

        type.Namespace.ShouldBe("Rezultat");
        (type.IsAbstract && type.IsSealed).ShouldBeTrue();
        AssertUnconstrainedExtensions(type);
        AssertNullableConstraints(type.GetMethod(nameof(ValidationExtensions.ToResult))!, MaybeNullable, MaybeNullable);
    }

    [Fact]
    public void PresenceExtensions_is_root_static_with_notnull_Traverse_payloads() {
        var type = typeof(PresenceExtensions);
        var traverse = type.GetMethod(nameof(PresenceExtensions.Traverse))!;

        type.Namespace.ShouldBe("Rezultat");
        (type.IsAbstract && type.IsSealed).ShouldBeTrue();
        AssertUnconstrainedExtensions(type);
        AssertNullableConstraints(traverse, NotNull, NotNull, MaybeNullable);
    }

    [Fact]
    public void ResultCollectionExtensions_is_static_with_unconstrained_extensions_and_non_null_Sequence_array() {
        var type = typeof(ResultCollectionExtensions);

        (type.IsAbstract && type.IsSealed).ShouldBeTrue();
        AssertUnconstrainedExtensions(type);
        AssertNonNullArrayPayload(type.GetMethod(nameof(ResultCollectionExtensions.Sequence))!);
    }

    [Fact]
    public void ResultQueryExtensions_is_static_with_unconstrained_maybe_nullable_extensions() {
        var type = typeof(ResultQueryExtensions);

        (type.IsAbstract && type.IsSealed).ShouldBeTrue();
        AssertUnconstrainedExtensions(type);
        foreach (var method in type.GetMethods(DeclaredPublic)) {
            NullableFlag(method.GetGenericArguments()[0], method).ShouldBe(MaybeNullable);
        }
    }

    [Fact]
    public void MaybeQueryExtensions_is_static_with_unconstrained_maybe_nullable_extensions() {
        var type = typeof(MaybeQueryExtensions);

        (type.IsAbstract && type.IsSealed).ShouldBeTrue();
        AssertUnconstrainedExtensions(type);
        foreach (var method in type.GetMethods(DeclaredPublic)) {
            NullableFlag(method.GetGenericArguments()[0], method).ShouldBe(MaybeNullable);
        }
    }

    [Fact]
    public void MaybeExtensions_is_static_with_unconstrained_extensions() {
        var type = typeof(MaybeExtensions);

        (type.IsAbstract && type.IsSealed).ShouldBeTrue();
        AssertUnconstrainedExtensions(type);
    }

    [Fact]
    public void MaybeCollectionExtensions_is_static_with_unconstrained_extensions() {
        var type = typeof(MaybeCollectionExtensions);

        (type.IsAbstract && type.IsSealed).ShouldBeTrue();
        AssertUnconstrainedExtensions(type);
    }

    [Fact]
    public void Only_read_only_GetOrNone_carries_overload_priority() {
        var priorities = typeof(MaybeCollectionExtensions).GetMethods(DeclaredPublic)
            .Select(method => (method.ToString()!, method.GetCustomAttribute<System.Runtime.CompilerServices.OverloadResolutionPriorityAttribute>()?.Priority))
            .Where(entry => entry.Priority is not null)
            .ToArray();

        var (method, priority) = priorities.ShouldHaveSingleItem();
        method.ShouldContain("IReadOnlyDictionary", Case.Sensitive);
        priority.ShouldBe(1);
    }

    [Fact]
    public void Maybe_Traverse_success_array_is_declared_non_null() {
        var traverse = typeof(MaybeCollectionExtensions).GetMethod(nameof(MaybeCollectionExtensions.Traverse))!;
        var returned = new NullabilityInfoContext().Create(traverse.ReturnParameter);

        returned.GenericTypeArguments[0].ReadState.ShouldBe(NullabilityState.NotNull);
        new NullabilityInfoContext().Create(typeof(MaybeCollectionExtensions).GetMethod(nameof(MaybeCollectionExtensions.Sequence))!.ReturnParameter)
                .GenericTypeArguments[0].ReadState.ShouldBe(NullabilityState.NotNull);
    }

    [Fact]
    public void Traverse_success_array_is_declared_non_null() {
        var returned = new NullabilityInfoContext().Create(typeof(ResultCollectionExtensions).GetMethod(nameof(ResultCollectionExtensions.Traverse))!.ReturnParameter);

        returned.GenericTypeArguments[0].ReadState.ShouldBe(NullabilityState.NotNull);
    }

    [Fact]
    public void Unit_is_a_read_only_equatable_struct() {
        typeof(Unit).GetInterfaces().ShouldBe([typeof(IEquatable<Unit>)]);
        typeof(Unit).GetCustomAttribute<System.Runtime.CompilerServices.IsReadOnlyAttribute>().ShouldNotBeNull();
    }

    [Fact]
    public void TryGetValue_outputs_carry_branch_conditional_maybe_null() {
        var parameters = typeof(Result<,>).GetMethod(nameof(Result<int, int>.TryGetValue))!.GetParameters();

        parameters[0].GetCustomAttribute<MaybeNullWhenAttribute>()!.ReturnValue.ShouldBeFalse();
        parameters[1].GetCustomAttribute<MaybeNullWhenAttribute>()!.ReturnValue.ShouldBeTrue();
    }

    [Fact]
    public void Maybe_is_a_read_only_equatable_struct_without_constructors_or_constraints() {
        typeof(Maybe<>).GetGenericArguments()[0].GenericParameterAttributes.ShouldBe(GenericParameterAttributes.None);
        foreach (var argument in typeof(Maybe<>).GetMethods(DeclaredPublic).SelectMany(method => method.GetGenericArguments())) {
            argument.GenericParameterAttributes.ShouldBe(GenericParameterAttributes.None);
        }
        typeof(Maybe<int>).GetInterfaces().ShouldBe([typeof(IEquatable<Maybe<int>>)]);
        typeof(Maybe<>).IsValueType.ShouldBeTrue();
        typeof(Maybe<>).IsByRefLike.ShouldBeFalse();
        typeof(Maybe<>).GetCustomAttribute<System.Runtime.CompilerServices.IsReadOnlyAttribute>().ShouldNotBeNull();
        typeof(Maybe<>).GetConstructors().ShouldBeEmpty();
    }

    [Fact]
    public void Maybe_companion_is_static_with_class_and_struct_constrained_FromNullable() {
        var type = typeof(Maybe);
        var overloads = type.GetMethods(DeclaredPublic).OrderBy(method => method.GetParameters()[0].ParameterType.IsGenericType).ToArray();

        (type.IsAbstract && type.IsSealed).ShouldBeTrue();
        overloads[0].GetGenericArguments()[0].GenericParameterAttributes.ShouldBe(GenericParameterAttributes.ReferenceTypeConstraint);
        overloads[1].GetGenericArguments()[0].GenericParameterAttributes.ShouldBe(GenericParameterAttributes.NotNullableValueTypeConstraint | GenericParameterAttributes.DefaultConstructorConstraint);
    }

    [Fact]
    public void FromNullable_accepts_nullable_reference_and_returns_non_null_payload() {
        var method = typeof(Maybe).GetMethods(DeclaredPublic).Single(method => !method.GetParameters()[0].ParameterType.IsGenericType);
        var context = new NullabilityInfoContext();

        context.Create(method.GetParameters()[0]).ReadState.ShouldBe(NullabilityState.Nullable);
        context.Create(method.ReturnParameter).GenericTypeArguments[0].ReadState.ShouldBe(NullabilityState.NotNull);
    }

    [Fact]
    public void Maybe_TryGetValue_output_is_maybe_null_only_when_false() {
        var output = typeof(Maybe<>).GetMethod(nameof(Maybe<int>.TryGetValue))!.GetParameters()[0];

        output.GetCustomAttribute<MaybeNullWhenAttribute>()!.ReturnValue.ShouldBeFalse();
        output.GetCustomAttribute<NotNullWhenAttribute>().ShouldBeNull();
    }

    [Fact]
    public void Presence_is_a_read_only_equatable_struct_without_constructors_or_constraints() {
        typeof(Presence<>).GetGenericArguments()[0].GenericParameterAttributes.ShouldBe(GenericParameterAttributes.None);
        typeof(Presence<int>).GetInterfaces().ShouldBe([typeof(IEquatable<Presence<int>>)]);
        typeof(Presence<>).IsValueType.ShouldBeTrue();
        typeof(Presence<>).IsByRefLike.ShouldBeFalse();
        typeof(Presence<>).GetCustomAttribute<System.Runtime.CompilerServices.IsReadOnlyAttribute>().ShouldNotBeNull();
        typeof(Presence<>).GetConstructors().ShouldBeEmpty();
    }

    [Fact]
    public void Presence_projection_results_are_notnull_and_Validation_Map_result_is_unconstrained() {
        AssertNullableConstraints(typeof(Presence<>).GetMethod(nameof(Presence<int>.AndThen))!, NotNull);
        AssertNullableConstraints(typeof(Presence<>).GetMethod(nameof(Presence<int>.Map))!, NotNull);
        AssertNullableConstraints(typeof(Validation<,>).GetMethod(nameof(Validation<int, int>.Map))!, MaybeNullable);
    }

    [Fact]
    public void Presence_TryGetValue_output_is_not_null_only_when_true() {
        var output = typeof(Presence<>).GetMethod(nameof(Presence<int>.TryGetValue))!.GetParameters()[0];

        output.GetCustomAttribute<MaybeNullWhenAttribute>()!.ReturnValue.ShouldBeFalse();
        output.GetCustomAttribute<NotNullWhenAttribute>()!.ReturnValue.ShouldBeTrue();
    }

    [Fact]
    public void Validation_is_a_read_only_equatable_struct_without_constructors_or_constraints() {
        foreach (var argument in typeof(Validation<,>).GetGenericArguments()) {
            argument.GenericParameterAttributes.ShouldBe(GenericParameterAttributes.None);
        }
        foreach (var argument in typeof(Validation<,>).GetMethods(DeclaredPublic).SelectMany(method => method.GetGenericArguments())) {
            argument.GenericParameterAttributes.ShouldBe(GenericParameterAttributes.None);
        }
        typeof(Validation<int, string>).GetInterfaces().ShouldBe([typeof(IEquatable<Validation<int, string>>)]);
        typeof(Validation<,>).IsValueType.ShouldBeTrue();
        typeof(Validation<,>).IsByRefLike.ShouldBeFalse();
        typeof(Validation<,>).GetCustomAttribute<System.Runtime.CompilerServices.IsReadOnlyAttribute>().ShouldNotBeNull();
        typeof(Validation<,>).GetConstructors().ShouldBeEmpty();
    }

    [Fact]
    public void Validation_TryGetValue_only_value_output_is_maybe_null_when_false() {
        var parameters = typeof(Validation<,>).GetMethod(nameof(Validation<int, int>.TryGetValue))!.GetParameters();

        parameters[0].GetCustomAttribute<MaybeNullWhenAttribute>()!.ReturnValue.ShouldBeFalse();
        parameters[1].GetCustomAttributes().ShouldNotContain(attribute => attribute.GetType().Namespace == typeof(MaybeNullWhenAttribute).Namespace);
    }

    [Fact]
    public void ValidationCollectionExtensions_is_static_with_unconstrained_extensions_and_non_null_arrays() {
        var type = typeof(ValidationCollectionExtensions);
        var traverse = type.GetMethod(nameof(ValidationCollectionExtensions.Traverse))!;

        (type.IsAbstract && type.IsSealed).ShouldBeTrue();
        AssertUnconstrainedExtensions(type);
        new NullabilityInfoContext().Create(traverse.ReturnParameter).GenericTypeArguments[0].ReadState.ShouldBe(NullabilityState.NotNull);
        AssertNonNullArrayPayload(type.GetMethod(nameof(ValidationCollectionExtensions.Sequence))!);
    }

    private static void AssertNonNullArrayPayload(MethodInfo method) =>
        new NullabilityInfoContext().Create(method.ReturnParameter).GenericTypeArguments[0].ReadState.ShouldBe(NullabilityState.NotNull);

    private const byte NotNull = 1;
    private const byte MaybeNullable = 2;

    private static void AssertNullableConstraints(MethodInfo method, params byte[] expected) =>
        method.GetGenericArguments().Select(argument => NullableFlag(argument, method)).ToArray().ShouldBe(expected);

    private static byte NullableFlag(Type parameter, MethodInfo method) {
        byte? flag = NullableValue(parameter.CustomAttributes, "System.Runtime.CompilerServices.NullableAttribute");
        for (MemberInfo? owner = method; flag is null && owner is not null; owner = owner.DeclaringType) {
            flag = NullableValue(owner.CustomAttributes, "System.Runtime.CompilerServices.NullableContextAttribute");
        }

        return flag ?? 0;
    }

    private static byte? NullableValue(IEnumerable<CustomAttributeData> attributes, string name) =>
        attributes.Where(attribute => attribute.AttributeType.FullName == name)
            .Select(static attribute => attribute.ConstructorArguments[0].Value as byte?)
            .FirstOrDefault();

    private static void AssertUnconstrainedExtensions(Type type) {
        foreach (var method in type.GetMethods(DeclaredPublic)) {
            method.IsDefined(typeof(System.Runtime.CompilerServices.ExtensionAttribute)).ShouldBeTrue();
            foreach (var argument in method.GetGenericArguments()) {
                argument.GenericParameterAttributes.ShouldBe(GenericParameterAttributes.None);
            }
        }
    }

}
