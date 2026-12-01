using FsCheck;
using FsCheck.Fluent;

namespace Rezultat.Tests;

// The default string? generator never yields null, and string? and string share one CLR type, so a registered
// string arbitrary would also widen non-null string parameters. Nullable domains therefore use this explicit
// generator: null is a member by construction, the remaining values keep the default generation and shrinking.
public static class NullableStringDomain {
    public static Gen<string?> Generator { get; } =
        Gen.OneOf(Gen.Constant<string?>(null), ArbMap.Default.GeneratorFor<string?>());

    public static Arbitrary<string?> Arbitrary { get; } =
        Arb.From(Generator, static value => value is null ? [] : ArbMap.Default.ArbFor<string?>().Shrinker(value).Prepend(null));
}
