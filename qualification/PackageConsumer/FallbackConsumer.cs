using Rezultat;
using Rezultat.Fallbacks;
using Rezultat.Qualification;

namespace PackageConsumer.Fallbacks;

internal static class FallbackConsumer {
    public static void Run(Checks checks) {
        checks.Text("value or keeps ok payload", "1", Parse("1").ValueOr(2).ToString(System.Globalization.CultureInfo.InvariantCulture));
        checks.Text("value or returns fallback on error", "2", Parse("x").ValueOr(2).ToString(System.Globalization.CultureInfo.InvariantCulture));
        checks.That("value or keeps ok null", Result<string?, int>.Ok(null).ValueOr("fallback") is null);
        checks.That("value or keeps ok default", Result<int, string>.Ok(default).ValueOr(7) == 0);
        checks.That("value or returns null fallback", Result<string?, int>.Error(1).ValueOr(null) is null);

        object payload = new();
        object fallback = new();
        checks.That("value or keeps ok identity", ReferenceEquals(Result<object, string>.Ok(payload).ValueOr(fallback), payload));
        var error = new Untouchable();
        checks.That("value or returns exact fallback", ReferenceEquals(Result<object, Untouchable>.Error(error).ValueOr(fallback), fallback));
        checks.That("value or does not call error members", error.Calls == 0);

        int evaluations = 0;
        checks.That("value or evaluates fallback once on ok", Parse("5").ValueOr(++evaluations) == 5 && evaluations == 1);
        checks.Throws<InvalidOperationException>("value or uninitialized", () => default(Result<int, string>).ValueOr(++evaluations));
        checks.That("value or evaluates fallback before uninitialized guard", evaluations == 2);
        checks.That("value or static owner", ResultFallbackExtensions.ValueOr(Parse("x"), 3) == 3);
    }

    private static Result<int, string> Parse(string text) =>
        int.TryParse(text, out int value) ? Result<int, string>.Ok(value) : Result<int, string>.Error(text);

    private sealed class Untouchable {
        public int Calls { get; private set; }

        public override bool Equals(object? obj) {
            Calls++;
            return ReferenceEquals(this, obj);
        }

        public override int GetHashCode() {
            Calls++;
            return 0;
        }

        public override string ToString() {
            Calls++;
            return "untouchable";
        }
    }
}
