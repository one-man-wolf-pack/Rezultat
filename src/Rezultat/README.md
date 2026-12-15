# Rezultat

Rezultat gives .NET code explicit outcome types. A method returns a value that says whether it succeeded, found
something or passed its checks, and the caller handles each case with ordinary C#: `if`, early `return`, `switch`,
or a short chain of operations where it reads better. The types are value types in one `net10.0` package without
dependencies beyond the .NET framework; all operations are synchronous.

Contents: [Choose a type](#choose-a-type), [Install](#install), [Quickstart](#quickstart),
[States, defaults and null](#states-defaults-and-null), [Carriers and composition](#carriers-and-composition),
[Collection operations](#collection-operations), [Query syntax](#query-syntax),
[Operation reference](#operation-reference), [Recipes](#recipes), [HTTP responses](#http-responses),
[Presence in JSON fields](#presence-in-json-fields), [Async code](#async-code),
[Spans and borrowed data](#spans-and-borrowed-data), [Errors, adapters and extensions](#errors-adapters-and-extensions),
[Behavior to know](#behavior-to-know),
[Moving from local outcome types](#moving-from-local-outcome-types), [Limits](#limits),
[Versions and support](#versions-and-support), [Release notes](#release-notes).

## Choose a type

| The operation tells the caller | Use |
| --- | --- |
| A value; there is no expected absence or failure | a plain `T` |
| One kind of absence, and `null` is enough to say it | `T?` |
| Whether a value is there, also when the found value itself may be `null` | `Maybe<T>` |
| Whether an input field was not sent, sent as `null` or sent with a value | `Presence<T>` |
| Success, or an expected failure whose reason the caller uses | `Result<T, TError>` |
| The result of independent checks, with every problem they found | `Validation<T, TIssue>` |

`Result` fits any expected failure the caller acts on, not only broken business rules: a private parser or an
unavailable dependency can return one too, while unexpected defects and cancellation stay exceptions. `TError` is
your type: a string, an enum or a record with the facts the caller needs. `Unit` is the payload of an outcome
without a value, such as `Result<Unit, TError>`; outside generic code `void` and `Task` stay the natural choice.
What a `Presence` state means for an update (clear, keep or reject) is decided by each field's contract, not by the
type. Several domain states with different data that are not simply success or failure deserve a type of your own.

## Install

Add the package to a project:

```sh
dotnet add package Rezultat
```

`using Rezultat;` is enough to start. Test assertions for xUnit (`Rezultat.Testing.Xunit`) and a warning for a
discarded outcome (`Rezultat.Analyzers`) are separate optional packages; this package does not bring them.

This project publishes exactly three packages: `Rezultat`, `Rezultat.Testing.Xunit` and `Rezultat.Analyzers`.
`Rezultat.Collections`, `Rezultat.Linq` and `Rezultat.Fallbacks` are namespaces inside this package, not packages:
they need only a `using`. A package ID that merely starts with `Rezultat` is not part of this project for that reason.

## Quickstart

```csharp
using Rezultat;

Result<int, string> ParseQuantity(string text) =>
    int.TryParse(text, out var value) && value > 0
        ? Result<int, string>.Ok(value)
        : Result<int, string>.Error($"'{text}' is not a positive quantity");

foreach (var input in new[] { "3", "zero" })
{
    if (!ParseQuantity(input).TryGetValue(out var quantity, out var error))
    {
        Console.WriteLine($"rejected: {error}");
        continue;
    }

    Console.WriteLine($"ordering {quantity}");
}

Validation<string, string> CheckName(string name) =>
    name.Length > 0 ? Validation<string, string>.Valid(name) : Validation<string, string>.Invalid("name is empty");

Validation<int, string> CheckAge(int age) =>
    age >= 0 ? Validation<int, string>.Valid(age) : Validation<int, string>.Invalid("age is negative");

var person = CheckName("").Zip(CheckAge(-1), static (name, age) => $"{name}, {age}");
Console.WriteLine(person.Match(static text => $"valid: {text}", static issues => string.Join("; ", issues)));
```

`TryGetValue` checks the outcome once and gives either the value or the error. `Zip` runs both checks and keeps
every issue, here `name is empty; age is negative`.

## States, defaults and null

| Type | `default` | `null` | Observing the state and payload |
| --- | --- | --- | --- |
| `Result<T, TError>` | Uninitialized: neither Ok nor Error | `Ok(null)` and `Error(null)` are kept as created branches when `T` or `TError` allows `null`; there is no null guard | `IsInitialized` is safe and is `false` only for `default`. On an uninitialized value `IsSuccess`, `TryGetValue`, `Match` and the composition operations throw `InvalidOperationException` |
| `Maybe<T>` | `None` | `Some(null)` is present and differs from `None`; `Maybe.FromNullable(null)` gives `None` | `default` is an ordinary `None`: `IsSome` and `TryGetValue` return `false`, `Match` calls the None handler. `true` from `IsSome` or `TryGetValue` does not mean the payload is non-null |
| `Presence<T>` (`T : notnull`) | `Missing` | `Null` is an explicit state; `Value(null)` throws `ArgumentNullException` | Exactly one of `IsMissing`, `IsNull`, `IsValue` is `true`. `TryGetValue` returns `true` and a non-null value only for `Value`; use the flags to tell `Missing` from `Null` |
| `Validation<T, TIssue>` | Uninitialized: neither Valid nor Invalid | `Valid(null)` and a `null` issue are kept; `InvalidMany` rejects a default or empty array | As for `Result`: `IsInitialized` is safe; `IsValid`, `TryGetValue`, `Match` and the composition operations throw `InvalidOperationException` on an uninitialized value |
| `Unit` | Valid: `default(Unit)`, `new Unit()` and `Unit.Value` are equal | No payload | Nothing to observe; there is no uninitialized state |

Equality, hashing and `ToString` of an uninitialized `Result` or `Validation` do not throw: two uninitialized
values of the same type are equal, and `ToString` shows `Result.Uninitialized` or `Validation.Uninitialized`.

**`Result`, `Maybe`, `Presence` and `Validation` are not safe-to-log containers.** For Ok, Error, Some, Value,
Valid and Invalid their `ToString` shows the active payload or every issue and calls the payload's own `ToString`,
with its side effects and exceptions; None, Missing, Null and an uninitialized carrier show only the state. String
interpolation, a log message argument, an assertion message or a debugger display can run it even without an
explicit `Console.WriteLine`. For diagnostics, select the facts that may be shown instead of passing the carrier:

```csharp
using Rezultat;

Result<Receipt, PaymentError> payment = Result<Receipt, PaymentError>.Error(new PaymentError("card-declined", "4111 1111 1111 1111"));

string state = !payment.IsInitialized ? "Uninitialized" : payment.IsSuccess ? "Ok" : "Error";
string? code = payment.IsInitialized && !payment.TryGetValue(out _, out var error) ? error.Code : null;
Maybe<string> coupon = Maybe<string>.Some("SECRET-COUPON");
string couponState = coupon.IsSome ? "Some" : "None";
Console.WriteLine($"payment {state} {code}, coupon {couponState}");

internal sealed record Receipt(string Id);

internal sealed record PaymentError(string Code, string CardNumber);
```

Which fields may be shown is a decision of your domain. Do not hand the carrier or its payload to structured
logging, an object dump or a serializer next to the selected fields. Overriding the payload's `ToString` covers only
formatting: a logger or serializer can read the properties itself. The package does no automatic redaction.

## Carriers and composition

`using Rezultat;` brings the carriers, `Maybe.FromNullable`, the bridges between Maybe, Result and Validation and
the fallible `Presence` projection.

```csharp
using Rezultat;

Result<int, string> Parse(string text) =>
    int.TryParse(text, out var value) ? Result<int, string>.Ok(value) : Result<int, string>.Error($"not a number: {text}");

var total = Parse("40").Zip(Parse("2"), static (left, right) => left + right);
Console.WriteLine(total.Match(static value => $"total {value}", static error => error));

string? configured = null;
Result<string, string> host = Maybe.FromNullable(configured).ToResult("host is not configured");
Console.WriteLine(host);

Maybe<int> port = Parse("8080").ToMaybe();
Result<Maybe<int>, string> checkedPort = Maybe<string>.Some("443").Traverse(Parse);
Console.WriteLine($"{port} {checkedPort}");

Validation<string, string> CheckName(string name) =>
    name.Length > 0 ? Validation<string, string>.Valid(name) : Validation<string, string>.Invalid("name is empty");

Validation<int, string> CheckAge(int age) =>
    age >= 0 ? Validation<int, string>.Valid(age) : Validation<int, string>.Invalid("age is negative");

var person = CheckName("").Zip(CheckAge(-1), static (name, age) => (name, age));
Console.WriteLine(person);
```

Validation issues are an `ImmutableArray<TIssue>`; `Zip` keeps the issues of every invalid input in order.

### Observation, dependent checks and bridges

```csharp
using System.Collections.Immutable;
using Rezultat;

Result<int, string> Parse(string text) =>
    int.TryParse(text, out var value) ? Result<int, string>.Ok(value) : Result<int, string>.Error($"not a number: {text}");

var parsed = Parse("x")
    .Inspect(static value => Console.WriteLine($"parsed {value}"))
    .InspectError(static error => Console.WriteLine($"rejected: {error}"));

Validation<ushort, string> port = Parse("70000").ToValidation()
    .Ensure(static value => value <= 65535, static value => $"port {value} is out of range")
    .Map(static value => (ushort)value);
Result<ushort, ImmutableArray<string>> checkedPort = port.ToResult();
Console.WriteLine($"{parsed} {port} {checkedPort.IsSuccess}");

Presence<string> field = Presence<string>.Value("8080");
Result<Presence<int>, string> update = field.FilterToNull(static text => text.Length > 0).Traverse(Parse);
Presence<int> positive = Presence<string>.Value("-1").AndThen(static text =>
    int.TryParse(text, out var value) ? Presence<int>.Value(value) : Presence<int>.Missing).FilterToMissing(static value => value > 0);
Console.WriteLine($"{update} {positive} {Presence<string>.Null.Traverse(Parse)}");
```

## Collection operations

Operations over `IEnumerable<T>`, `IDictionary<TKey, TValue>` and `IReadOnlyDictionary<TKey, TValue>` are in a
separate namespace of the same package and need `using Rezultat.Collections;`.

```csharp
using Rezultat;
using Rezultat.Collections;

Result<int, string> Parse(string text) =>
    int.TryParse(text, out var value) ? Result<int, string>.Ok(value) : Result<int, string>.Error($"not a number: {text}");

Maybe<int> TryParse(string text) => int.TryParse(text, out var value) ? Maybe<int>.Some(value) : Maybe<int>.None;

Result<int[], string> numbers = new[] { "1", "2", "3" }.Traverse(Parse);
Console.WriteLine(numbers.Map(static values => values.Sum()));

Validation<int[], string> all = new[] { "1", "x", "y" }.Traverse(text =>
    Parse(text).Match(Validation<int, string>.Valid, Validation<int, string>.Invalid));
Console.WriteLine(all);

var ages = new Dictionary<string, int> { ["Ada"] = 36 };
Console.WriteLine($"{ages.GetOrNone("Ada")} {ages.GetOrNone("Eve")}");
Console.WriteLine(new[] { "Ada", "Bob" }.FirstOrNone(static name => name.StartsWith('B')));
Console.WriteLine(string.Join(",", new[] { "1", "x", "3" }.Choose(TryParse)));
```

The [operation reference](#operation-reference) lists the static class and namespace of each extension.

### Ready outcomes and multiplicity

`Sequence` combines outcomes that already exist exactly like `Traverse` with an identity selector. `ValidateAll`
collects only the issues and returns `Validation<Unit, TIssue>` without building an array of the valid values.
`AtMostOne` turns a second element into an expected error instead of an exception.

```csharp
using Rezultat;
using Rezultat.Collections;

Validation<int, string> Check(string text) =>
    int.TryParse(text, out var value) ? Validation<int, string>.Valid(value) : Validation<int, string>.Invalid($"not a number: {text}");

Result<int, string>[] ready = [Result<int, string>.Ok(1), Result<int, string>.Ok(2)];
Console.WriteLine(ready.Sequence().Map(static values => values.Sum()));
Console.WriteLine(new[] { Maybe<int>.Some(1), Maybe<int>.None }.Sequence());

Console.WriteLine(new[] { "1", "x", "y" }.ValidateAll(Check));
Console.WriteLine(new[] { Check("1"), Check("2") }.ValidateAll());

var admins = new[] { "Ada", "Bob", "Eve" };
Console.WriteLine(admins.Where(static name => name.StartsWith('A')).AtMostOne(static () => "several admins"));
Console.WriteLine(admins.AtMostOne(static () => "several admins"));
```

## Query syntax

`from`, `let`, `select` for Result and Maybe, and `where` for Maybe, are available after `using Rezultat.Linq;`.
Each later `from` runs only after the previous step succeeded; the first Error or None is the result.

```csharp
using Rezultat;
using Rezultat.Linq;

Result<int, string> Parse(string text) =>
    int.TryParse(text, out var value) ? Result<int, string>.Ok(value) : Result<int, string>.Error($"not a number: {text}");

Maybe<int> Find(int id) => id > 0 ? Maybe<int>.Some(id * 10) : Maybe<int>.None;

var sum =
    from width in Parse("3")
    from height in Parse("4")
    let area = width * height
    select $"area {area}";
Console.WriteLine(sum);
Console.WriteLine(from width in Parse("3") from height in Parse("x") select width * height);

Console.WriteLine(from found in Find(2) where found > 10 select found + 1);
Console.WriteLine(from found in Find(1) where found > 10 select found + 1);
```

## Operation reference

The carriers' own members need only `using Rezultat;`:

| Operation | Carriers | What it does |
| --- | --- | --- |
| `Ok`, `Error` | Result | Create a success or a failure |
| `Some`, `None`, `Maybe.FromNullable` | Maybe | Create; `Some(null)` is present, `FromNullable` turns `null` into None |
| `Missing`, `Null`, `Value` | Presence | Create a state; `Value(null)` throws |
| `Valid`, `Invalid`, `InvalidMany` | Validation | Create; `Invalid` keeps one issue, `InvalidMany` a non-empty `ImmutableArray` |
| `IsInitialized` | Result, Validation | `false` only for `default`; the only branch check that is safe on an uninitialized carrier |
| `IsSuccess`, `IsSome`, `IsMissing`, `IsNull`, `IsValue`, `IsValid` | their carrier | The current branch, without the payload |
| `TryGetValue` | all | Extract the payload in one check: `true` for Ok, Some, Value or Valid. Result and Validation also give the error or the issues on `false`. Presence returns the same `false` for Missing and Null; tell them apart with `IsMissing` and `IsNull` or with `Match` |
| `Match` | all | Call the handler of the current branch and return its result |
| `Map` | all | Transform the value of Ok, Some, Value or Valid; the other branches are kept |
| `MapError` | Result | Transform the error and stay an Error; an overload passes a state argument |
| `MapIssues` | Validation | Transform every issue, keeping their number and order |
| `AndThen` | all | Run a next step that returns the same carrier, only after Ok, Some, Value or Valid |
| `Ensure` | Result, Validation | A dependent check: a false predicate turns the value into one error or issue |
| `Filter` | Maybe | A false predicate turns Some into None |
| `FilterToMissing`, `FilterToNull` | Presence | A false predicate turns Value into Missing or Null |
| `Zip` | Result, Maybe, Validation | Combine ready outcomes: Result keeps the first Error, Maybe is None when one is None, Validation takes up to four operands and keeps every issue |
| `OrElse` | Result, Maybe, Validation | Replace an Error, None or Invalid with the outcome of a fallback; Result and Validation may change the error or issue type |
| `ValueOr`, `ValueOrElse` | Maybe | The payload of Some, otherwise a fallback value, or the result of a fallback factory that runs only for None |
| `Inspect`, `InspectError` | Result | Run an action on one branch and return the carrier as it was |
| `ToResult` | Maybe, Validation | Maybe: None becomes an Error with the given error value. Validation: Invalid becomes an Error with the issue array |
| `ToResultElse` | Maybe | Like `ToResult`, but the error factory runs only for None |
| `ToMaybe`, `ToValidation` | Result | An Error becomes None, or Invalid with the error as its one issue |
| `Traverse` | Maybe, Presence | Run a Result-returning step on the payload and return a `Result` of the carrier |

Every carrier also has equality (`==`, `Equals`) and `ToString`. `Result` has no `ValueOrElse`, and its `ValueOr`
needs `using Rezultat.Fallbacks;` (see [A ready value instead of an error](#a-ready-value-instead-of-an-error)); use
`Match` or `TryGetValue` to compute a value. `Presence` has no `Zip`. The extensions live in these static classes;
the namespace is the import:

| Static class | Operations |
| --- | --- |
| `Rezultat.ResultExtensions` | `ToMaybe`, `ToValidation` |
| `Rezultat.ValidationExtensions` | `ToResult` |
| `Rezultat.MaybeExtensions` | `Traverse` over a `Maybe<T>` |
| `Rezultat.PresenceExtensions` | `Traverse` over a `Presence<T>` with a Result selector |
| `Rezultat.Collections.ResultCollectionExtensions` | `Traverse` with a Result selector, `Sequence` |
| `Rezultat.Collections.MaybeCollectionExtensions` | `FirstOrNone`, `LastOrNone`, `SingleOrNone`, `AtMostOne`, `ElementAtOrNone`, `GetOrNone`, `Traverse` with a Maybe selector, `Sequence`, `Choose` |
| `Rezultat.Collections.ValidationCollectionExtensions` | `Traverse` with a Validation selector, `Sequence`, `ValidateAll` |
| `Rezultat.Linq.ResultQueryExtensions` | `Select`, `SelectMany` with a projection |
| `Rezultat.Linq.MaybeQueryExtensions` | `Select`, `SelectMany` with a projection, `Where` |
| `Rezultat.Fallbacks.ResultFallbackExtensions` | `ValueOr` over a `Result` |

`OrElse`, `ValueOr`, `ValueOrElse`, `ToResultElse` and `MapIssues` at work:

```csharp
using Rezultat;

Result<int, string> Parse(string text) =>
    int.TryParse(text, out var value) ? Result<int, string>.Ok(value) : Result<int, string>.Error($"not a number: {text}");

Maybe<string> nickname = Maybe<string>.None;
Console.WriteLine($"{nickname.ValueOr("guest")} {nickname.ValueOrElse(static () => "generated guest")}");
Console.WriteLine(nickname.OrElse(static () => Maybe<string>.Some("from profile")));
Console.WriteLine(nickname.ToResultElse(static () => "nickname is required"));

Result<int, string> limit = Parse("unlimited").OrElse(static error =>
    error.StartsWith("not a number", StringComparison.Ordinal) ? Result<int, string>.Ok(100) : Result<int, string>.Error(error));
Console.WriteLine(limit);

Validation<int, AgeIssue> age = Validation<int, string>.Invalid("age is negative").MapIssues(static text => new AgeIssue(text));
Console.WriteLine(age);

internal sealed record AgeIssue(string Text);
```

### A ready value instead of an error

`result.ValueOr(fallback)` needs `using Rezultat.Fallbacks;`. The operation was added after `1.0.0`: the `1.0.0`
package does not have it, and a release that has it names it in its release notes. Ok returns its payload as it is,
including `null` or `default`; Error returns `fallback` and drops the error. Use it only when the reason no longer
matters. `fallback` is an ordinary argument, computed before the call also on Ok; an uninitialized `Result` throws
`InvalidOperationException` as other extraction does. To compute a fallback only for an Error or from its reason,
use `Match` or `TryGetValue`; for a fallback that is itself an outcome, use `OrElse`:

```csharp
using Rezultat;
using Rezultat.Fallbacks;

Result<int, string> Parse(string text) =>
    int.TryParse(text, out var value) ? Result<int, string>.Ok(value) : Result<int, string>.Error($"not a number: {text}");

Console.WriteLine(Parse("42").ValueOr(0));
Console.WriteLine(Parse("many").ValueOr(0));
Console.WriteLine(Parse("many").Match(static value => value, static error => error.Length));
```

Without `using Rezultat.Fallbacks;` a call `result.ValueOr(...)` keeps binding as before, for example to an extension
method of your own with that name. With both imported and the same signature the call is ambiguous (CS0121); call
`ResultFallbackExtensions.ValueOr(result, fallback)` or your own class by name.

## Recipes

### A shorter name and an early return

The factories cannot infer their type arguments, so an early return names the closed type. A file-level alias
shortens it; it names one closed type, so a method with another `T` or `TError` needs its own:

```csharp
using Rezultat;
using Payment = Rezultat.Result<Receipt, CheckoutError>;

Payment Pay(Result<Order, CheckoutError> loaded)
{
    if (!loaded.TryGetValue(out var order, out var error))
    {
        return Payment.Error(error);
    }

    return order.Total > 0 ? Payment.Ok(new Receipt(order.Id)) : Payment.Error(new CheckoutError("the order is empty"));
}

Console.WriteLine(Pay(Result<Order, CheckoutError>.Ok(new Order(7, 12.5m))));
Console.WriteLine(Pay(Result<Order, CheckoutError>.Error(new CheckoutError("order 8 not found"))));

internal sealed record Order(int Id, decimal Total);

internal sealed record Receipt(int OrderId);

internal sealed record CheckoutError(string Reason);
```

### Five or more independent checks

`Validation.Zip` takes up to four operands. Combine more by zipping groups into tuples and then the groups: every
issue is kept in the order of the inputs, and the constructor runs only when all of them are Valid.

```csharp
using Rezultat;

Validation<string, string> Required(string value, string field) =>
    value.Length > 0 ? Validation<string, string>.Valid(value) : Validation<string, string>.Invalid($"{field} is empty");

var contact = Required("Ada", "name").Zip(Required("", "email"), Required("", "phone"), static (name, email, phone) => (name, email, phone));
var address = Required("", "street").Zip(Required("Paris", "city"), static (street, city) => (street, city));
var customer = contact.Zip(address, static (c, a) => new Customer(c.name, c.email, c.phone, a.street, a.city));

if (!customer.TryGetValue(out _, out var issues))
{
    Console.WriteLine(string.Join("; ", issues));
}

internal sealed record Customer(string Name, string Email, string Phone, string Street, string City);
```

This prints `email is empty; phone is empty; street is empty`.

### Translating an error between layers

When a lower step has another error type, translate its error where the meaning changes. `MapError` stays on the
failure branch; with `await`, apply it to the awaited outcome before the early return:

```csharp
using Rezultat;

Result<int, ParseError> ParsePort(string text) =>
    int.TryParse(text, out var port) && port is > 0 and <= 65535
        ? Result<int, ParseError>.Ok(port)
        : Result<int, ParseError>.Error(new ParseError(text));

Result<Endpoint, ConfigError> LoadEndpoint(string host, string port) =>
    ParsePort(port)
        .MapError(static error => new ConfigError($"port '{error.Input}' is not valid"))
        .Map(value => new Endpoint(host, value));

Console.WriteLine(LoadEndpoint("example.org", "443"));
Console.WriteLine(LoadEndpoint("example.org", "http"));

internal sealed record ParseError(string Input);

internal sealed record ConfigError(string Message);

internal sealed record Endpoint(string Host, int Port);
```

## HTTP responses

Turning an outcome into an HTTP response is the job of your endpoint. Choose a response for each error case the
operation can produce: an Error does not mean 404 by itself. With ASP.NET Core:

```csharp http
using Microsoft.AspNetCore.Http;
using Rezultat;

public sealed record Order(int Id, string Status);

public abstract record OrderError
{
    public sealed record NotFound(int OrderId) : OrderError;

    public sealed record AlreadyShipped(int OrderId) : OrderError;
}

public static class OrderResponses
{
    public static IResult Cancel(Result<Order, OrderError> outcome) => outcome.Match<IResult>(
        static order => TypedResults.Ok(order),
        static error => error switch
        {
            OrderError.NotFound => TypedResults.NotFound(),
            OrderError.AlreadyShipped shipped => TypedResults.Conflict($"order {shipped.OrderId} has already shipped"),
            _ => throw new ArgumentOutOfRangeException(nameof(error), error.GetType().Name, "Map every new OrderError case."),
        });

    public static IResult Create(Validation<Order, string> outcome) => outcome.Match<IResult>(
        static order => TypedResults.Created($"/orders/{order.Id}", order),
        static issues => TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["order"] = [.. issues] }));
}
```

A missing order is 404, an order that has already shipped is 409 with a message, a created order is 201, and invalid
input is 400 with every issue in its order. Endpoint handlers return these `IResult` values. The package does not
depend on ASP.NET Core and contains no HTTP mapping of its own.

## Presence in JSON fields

`Presence<T>` keeps the difference between a field that was not sent, sent as `null` and sent with a value. The
serializer does not know that difference by itself: the DTO omits Missing properties and a small converter of your
own maps `null` and values. With System.Text.Json:

```csharp json
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Rezultat;

public sealed class ProfilePatch
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    [JsonConverter(typeof(PresenceFieldConverter<string>))]
    public Presence<string> Nickname { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    [JsonConverter(typeof(PresenceFieldConverter<int>))]
    public Presence<int> Age { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    [JsonConverter(typeof(PresenceFieldConverter<bool>))]
    public Presence<bool> Newsletter { get; init; }
}

public sealed class PresenceFieldConverter<T> : JsonConverter<Presence<T>>
    where T : notnull
{
    public override Presence<T> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return Presence<T>.Null;
        }

        T? value;
        try
        {
            value = JsonSerializer.Deserialize(ref reader, (JsonTypeInfo<T>)options.GetTypeInfo(typeof(T)));
        }
        catch (JsonException exception)
        {
            throw new JsonException("Invalid field payload; see the inner exception for the payload path.", exception);
        }

        return value is null
            ? throw new JsonException("A non-null JSON value was read as a null payload.")
            : Presence<T>.Value(value);
    }

    public override void Write(Utf8JsonWriter writer, Presence<T> value, JsonSerializerOptions options)
    {
        if (value.TryGetValue(out var payload))
        {
            try
            {
                JsonSerializer.Serialize(writer, payload, (JsonTypeInfo<T>)options.GetTypeInfo(typeof(T)));
            }
            catch (JsonException exception)
            {
                throw new JsonException("Invalid field payload; see the inner exception for the payload path.", exception);
            }
        }
        else if (value.IsNull)
        {
            writer.WriteNullValue();
        }
        else
        {
            throw new JsonException("Missing must be omitted by the containing property.");
        }
    }
}
```

| JSON property | State |
| --- | --- |
| Absent | `Missing` |
| `null` | `Null` |
| Any other value, including `0`, `false` and `""` | `Value` |

`WhenWritingDefault` omits a Missing property because `default(Presence<T>)` is Missing; `WhenWritingNull` does not
replace it. A converter cannot remove a property that is already being written, so it rejects Missing, for example
at the document root or in an array. `null` is handled before the payload is read, and a payload that reads as
`null` from another token is rejected. Whether a field may be Null or Missing, and what an update does in each
state, is the contract of that field. This converter is a recipe for your code, not part of the package; with
source-generated metadata, register the DTO and every payload type in your context and check the exact DTO there.

## Async code

Await the operation first, then handle its outcome with the same `TryGetValue`, `Match` and early `return` as in
synchronous code. A failed step returns its Error and the next step does not start:

```csharp async
using Rezultat;

public sealed record Order(int Id, decimal Total);

public sealed record Receipt(int OrderId, string Reference);

public abstract record CheckoutError
{
    public sealed record NotFound(int OrderId) : CheckoutError;

    public sealed record Declined(string Reason) : CheckoutError;
}

public interface IOrders
{
    Task<Result<Order, CheckoutError>> LoadAsync(int orderId, CancellationToken cancellationToken);
}

public interface IPayments
{
    Task<Result<Receipt, CheckoutError>> ChargeAsync(Order order, CancellationToken cancellationToken);
}

public sealed class Checkout(IOrders orders, IPayments payments)
{
    public async Task<Result<Receipt, CheckoutError>> PayAsync(int orderId, CancellationToken cancellationToken)
    {
        var loaded = await orders.LoadAsync(orderId, cancellationToken);
        if (!loaded.TryGetValue(out var order, out var error))
        {
            return Result<Receipt, CheckoutError>.Error(error);
        }

        return await payments.ChargeAsync(order, cancellationToken);
    }
}
```

- Pass the `CancellationToken` to each step that can be cancelled; the step that uses it decides when to stop.
- An expected failure the caller acts on is an Error. A fault and a cancellation stay in the `Task`: `await` rethrows
  them, and `PayAsync` completes as faulted or canceled, not with an Error. Do not catch every exception or
  `OperationCanceledException` to turn it into an Error or None.
- When the steps have different error types, convert the error explicitly before returning it.
- The same applies to `Task` or `ValueTask` of `Maybe`, `Presence` and `Validation`. A completed task does not mean
  Ok, Some, Value or Valid; the carrier says that.

## Spans and borrowed data

The ordinary carriers cannot hold a ref-like payload: `Result<ReadOnlySpan<char>, ParseError>`, a `Maybe` of a
`Span<T>` or of a ref struct enumerator does not compile. This is a limit of these types, which store their payload
in ordinary fields and travel through tasks and collections; modern C# itself allows ref structs in generic APIs
that opt in. To hand out a borrowed slice, keep the ordinary `Try` pattern with an `out` span:

```csharp span
public static class Words
{
    public static bool TryFirstWord(ReadOnlySpan<char> text, out ReadOnlySpan<char> word)
    {
        text = text.TrimStart();
        int end = text.IndexOf(' ');
        word = end < 0 ? text : text[..end];
        return !word.IsEmpty;
    }
}
```

The compiler checks that the slice does not outlive its source, which can also be a `stackalloc` buffer. A span
input can still produce an ordinary outcome that does not hold the span, such as a `Result` with a value, an index
or an error. When the slice must outlive the call, choose by who owns the data:

- `ReadOnlyMemory<char>` is a view of a buffer that lives long enough, such as a string or an array; it copies
  nothing and the owner may still change an array behind it. A `stackalloc` buffer has no `Memory` view.
- A `Range` or offset and length copies nothing and keeps nothing alive: the caller keeps the right buffer.
- A pooled buffer keeps its lease: a carrier holding its memory does not extend or return it, and copies of the
  carrier share it. The owner decides when the buffer goes back.
- Copy the data (`ToArray`, `ToString`) only when it has to outlive every buffer; that is a choice, not a default.

## Errors, adapters and extensions

These are recommendations, not rules of the package: `Result` accepts any `TError`, and the package defines no
error base type, error categories or exception policy.

### Choosing `TError`

Choose the simplest error that covers what the caller decides and the facts the operation promises:

| The caller needs | A fitting `TError` | Example |
| --- | --- | --- |
| To tell a few reasons apart, without data | An enum or a simple value | `Missing`, `Denied` |
| The same facts for every failure | One type | `OutOfRange(int Index, int Length)` |
| Different facts for different reasons | A small family of records | `UnsupportedVersion(Version)`, `ChecksumMismatch(string Expected, string Actual)` |
| Only an explanation for a person | A `string` | The reason shown to the user |

- When code branches on the reason, give the reason a type, a code or facts; parsing a human message ties the
  logic to its wording and translation.
- Between layers, pass the same `TError` when its meaning does not change. Keep the lower error as a cause only
  when the caller needs it: a public cause makes your API depend on that type. At a change of abstraction,
  translate it into your own facts with `MapError`.
- An enum value `0` can be a real reason, and an Error created with `default(TError)` is still an Error. A family
  of records is not checked for exhaustive handling; decide what an unknown case does.
- Error equality is the type's own: an `Exception` compares by reference unless its type overrides equality, also
  inside a record.
- A large value-type error makes every `Result` larger, also on success, and a large value-type `T` does the same
  on failure. Measure before choosing a reference type for that reason.

### Adapting a throwing API

Translate only the exceptions that mean an expected failure of the operation you adapt:

```csharp
using Rezultat;

async Task<Result<string, LoadError>> LoadRequiredAsync(string path, CancellationToken cancellationToken)
{
    string text;
    try
    {
        text = await File.ReadAllTextAsync(path, cancellationToken);
    }
    catch (FileNotFoundException exception)
    {
        return Result<string, LoadError>.Error(new LoadError.Missing(path, exception));
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
    {
        return Result<string, LoadError>.Error(new LoadError.Unreadable(path, exception));
    }

    return Result<string, LoadError>.Ok(text.Trim());
}

static string Describe(Result<string, LoadError> loaded) =>
    loaded.Match(static text => $"loaded '{text}'", static error => error.GetType().Name);

string existing = Path.GetTempFileName();
try
{
    await File.WriteAllTextAsync(existing, " settings ");
    Console.WriteLine(Describe(await LoadRequiredAsync(existing, CancellationToken.None)));
    Console.WriteLine(Describe(await LoadRequiredAsync(existing + ".missing", CancellationToken.None)));

    try
    {
        _ = await LoadRequiredAsync(existing, new CancellationToken(canceled: true));
        Console.WriteLine("not cancelled");
    }
    catch (OperationCanceledException)
    {
        Console.WriteLine("cancellation stays an exception");
    }
}
finally
{
    File.Delete(existing);
}

internal abstract record LoadError
{
    internal sealed record Missing(string Path, FileNotFoundException Cause) : LoadError;

    internal sealed record Unreadable(string Path, Exception Cause) : LoadError;
}
```

- Keep the `try` around the call you adapt only. Parse and check the data outside it: a defect there with the
  same exception type must not become a load error, and an expected parsing failure gets its own `Result`.
- Catch the exceptions the API documents for the failure you expect, more specific ones first. Catching
  `Exception` or `SystemException` also catches defects and cancellation.
- Cancellation stays an `OperationCanceledException`: the catches above do not match it, so it propagates. Do not
  turn it into an Error.
- Map the exception in the `catch` body, not in a `when` filter: an exception thrown inside a filter counts as
  `false` and is lost. Rethrow a caught exception you decide not to translate with `throw;`.
- A task, a lazy sequence or `Lazy<T>` fails when it runs. The adapter translates such failures only if it awaits
  or consumes them inside its `try`. Check the adapter's own arguments before the `try`.

### Your own extensions

- Write project operations as ordinary extension methods or static helpers over the public members, such as
  `TryGetValue`, `Match` and the factories, in a namespace of your own. Take and return the carriers of this
  package instead of copies of them.
- A helper that drops a reason or translates an error type defines that policy itself; extension syntax alone
  does not keep the states, guards or call order of the operations it wraps.
- An applicable instance member is chosen before an extension of the same name. Two equally applicable imported
  extensions give CS0121; call the static class by name to choose one.
- A later version of a package can add an instance member with the name of your extension. When you recompile,
  the dot call then binds to that member without an error. Where that matters, call your helper as a static method.
- A type argument that appears only in the return type is not inferred from the variable it is assigned to.

### Callback costs

The operations take ordinary `Func` and `Action` delegates. A lambda that captures locals allocates a closure;
a `static` lambda cannot capture, but it does not make the payload or your own work free. `MapError` has an
overload with a state argument, which is evaluated even on success. For several values, resources or `await`,
`TryGetValue` with ordinary control flow is often clearer and avoids captures. Neither form is always cheaper;
measure the path that matters to you.

## Behavior to know

- `Ensure` is a dependent check: it runs only on a valid value and adds one issue. Chained `Ensure` calls stop at
  the first Invalid; independent checks accumulate through `Zip` or the collection `Traverse`.
- `Inspect`, `InspectError` and the Presence filters return the carrier as it was before the callback, even if the
  callback reassigns the variable it was called on; a mutable payload object is still shared, not copied.
  `Inspect` takes an `Action`: an `async` lambda becomes `async void`, so await asynchronous observation explicitly.
- Callbacks are checked for `null` even on the branch that does not invoke them.
- `Maybe.ToResult(error)` takes the error value itself and never calls it. A lambda or method group passed there
  becomes the error: with `var` or in a chain the result is a `Result` whose error is a delegate. Use
  `ToResultElse(factory)` to create the error only for None.
- `ToValidation` keeps the error as one issue, even when it is a collection. `ToResult` keeps the issue array itself
  and compares it with `ImmutableArray` equality, so `ToResult` followed by `ToValidation` is not a round trip.
- `Presence.Traverse` and `Presence.Map` reject a `null` result instead of turning it into Null or Missing.

- Result and Maybe `Traverse` stop at the first failure; Validation `Traverse` visits every element and
  accumulates the issues. All three enumerate the source once. A non-empty result is a new array; an empty one
  can be shared across calls, as in `1.0.0`. Avoid relying on the identity of an empty result. `Choose` is lazy.
- A `Traverse` selector whose carrier type cannot be inferred, such as `null`, `default` or a throwing
  lambda with explicit type arguments, is ambiguous between the Result and Validation overloads. Use a typed
  selector or call the static class directly.
- `Sequence` behaves exactly like `Traverse` with an identity selector. `ValidateAll` visits every element and
  stops early only on an exception or an uninitialized Validation; one Invalid keeps its issue array.
- `AtMostOne` detects the second element without reading it or the rest of the source and calls the error factory
  only then. Filter first with `Where`; `SingleOrNone` still throws on a second element.
- Query `select` and `where` are `Map` and `Filter`; `SelectMany` checks its delegates even on Error or None and
  rejects an uninitialized Result. There is no Result `where`: use `Ensure` with an explicit error. Validation and
  Presence have no query syntax. Queries run immediately and are not enumerable.
- The compiler may not report nullable warnings inside query expressions as it does for lambdas; handle nullable
  values explicitly. If another imported query provider makes a call ambiguous, call the static class directly.
- For a type implementing both dictionary interfaces, which includes `Dictionary`, `ConcurrentDictionary`,
  `SortedDictionary` and the immutable and frozen dictionaries, `GetOrNone` uses the `IReadOnlyDictionary`
  overload. With `LangVersion` 12 or earlier such a call is ambiguous (CS0121), also through the static class;
  cast the receiver to one interface, such as `((IReadOnlyDictionary<string, int>)ages).GetOrNone("Ada")`.
- All operations are synchronous; there are no overloads for `Task` or `ValueTask` callbacks. See
  [Async code](#async-code).
- The carriers are immutable values of several fields, not atomic slots. Reading and writing one shared field or
  array element from several threads without synchronization can observe a mix of two values, such as a success
  without its value. Synchronize that access, or publish a fully created value through a reference, for example a
  class holding it, with ordinary synchronization of that reference. Reading stable copies concurrently does not
  make the payload itself thread-safe.
- The carriers have no serialized form. Without a converter of your own, a serializer such as System.Text.Json
  can write only their state flags and read back a `default` carrier, losing the payload; this is not a round
  trip. Map the outcome to a DTO or write an explicit converter, such as the
  [Presence recipe](#presence-in-json-fields).
- This package contains no test assertion helpers and no analyzer; for tests see "Assertions in tests" below.

## Moving from local outcome types

### Extract both outcomes with one `TryGetValue`

`Result.TryGetValue` checks the branch once and gives both typed outputs. It replaces `.Value` and `.Error`
getters and pairs of single-output probes, without `Match` or a chain of combinators:

```csharp
using Rezultat;

Result<int, string> Parse(string text) =>
    int.TryParse(text, out var value) ? Result<int, string>.Ok(value) : Result<int, string>.Error($"not a number: {text}");

static string MapError(string error) => $"rejected, {error}";
static string Use(int value) => $"next {value + 1}";

string Handle(Result<int, string> result)
{
    if (!result.TryGetValue(out var value, out var error))
    {
        return MapError(error);
    }

    return Use(value);
}

Console.WriteLine(Handle(Parse("41")));
Console.WriteLine(Handle(Parse("x")));
```

Use in each branch only its own output: the other one holds only a `default` value, and nullable analysis treats a
reference-type one as possibly `null`.
`Validation.TryGetValue` works the same way with the valid value or the `ImmutableArray` of issues.

### Uninitialized carriers and domain guards

A `default` `Result` or `Validation` is not an expected failure but a carrier that was never created.
`TryGetValue`, `IsSuccess`, `IsValid`, `Match` and the composition operations throw `InvalidOperationException`
on it. Among the branch checks only `IsInitialized` is safe; use it for code that inspects that state on purpose.
Equality, hashing and `ToString` do not throw either, as described above. Do not turn a forgotten
creation into Error or Invalid with a `catch` or an adapter that returns `false` on `default`; make every fallback
and early return create an explicit outcome.

`Ok(null)` and `Valid(null)` are allowed when the payload type allows `null`. That does not remove the non-null
rules of your domain: keep its guards where they were, in the same order and with the same exceptions, and do not
move them into the carrier or drop them to unify types. When updating the package, compare nullable annotations,
guards and operations with the release notes, not with the methods of the previous local type.

```csharp
using Rezultat;

Result<string?, string> found = Result<string?, string>.Ok(null);
Console.WriteLine(found.IsSuccess);

try
{
    _ = found.Map(static name => new CustomerName(name));
}
catch (ArgumentNullException)
{
    Console.WriteLine("the domain guard still rejects null");
}

internal sealed class CustomerName
{
    public CustomerName(string? value) => Value = value ?? throw new ArgumentNullException(nameof(value));

    public string Value { get; }
}
```

### Independent checks first, the object last

Run the independent checks first and construct the target object only in the selector of the successful
composition. The selector, and the constructor in it, runs only when every check is Valid:

```csharp
using Rezultat;

var constructed = 0;

Validation<string, string> CheckName(string name) =>
    name.Length > 0 ? Validation<string, string>.Valid(name) : Validation<string, string>.Invalid("name is empty");

Validation<int, string> CheckAge(int age) =>
    age >= 0 ? Validation<int, string>.Valid(age) : Validation<int, string>.Invalid("age is negative");

var person = CheckName("").Zip(CheckAge(-1), (name, age) =>
{
    constructed++;
    return new Person(name, age);
});

if (!person.TryGetValue(out _, out var issues))
{
    Console.WriteLine($"{string.Join("; ", issues)}; constructed {constructed}");
}

internal sealed record Person(string Name, int Age);
```

C# evaluates ordinary arguments before the call: an object created in advance or a constructor call written as
an argument has already run, and `Zip` cannot defer it. The issues keep the order of the inputs. Use `AndThen` for
a check that needs a valid value and `ValidateAll` when only the issues matter; a large validator can stay an
ordinary loop with a BCL builder. When an error carries domain facts beyond a list of issues, such as a truncation
flag, keep it as a specific `TError` in a `Result` instead of converting every failure to `Validation`, and do not
construct a partially valid object.

### Assertions in tests

With xUnit, the optional `Rezultat.Testing.Xunit` package gives `ShouldBeOk`, `ShouldBeError`, `ShouldBeValid`
and `ShouldBeInvalid`, and from its version 1.0.0 `ShouldBeSome` and `ShouldBeNone` for `Maybe`. Each has an
`includePayload: false` overload whose failure message names only the expected and actual branches; versions
before 0.8.2 have no such overload. The flag limits only that message: later assertions and runner output can
still show the data.

With Shouldly, a test project can keep a small local recipe of the same extractions instead. It needs only this
package and Shouldly, not `Rezultat.Testing.Xunit`:

```csharp shouldly
using System.Collections.Immutable;
using Rezultat;
using Shouldly;

internal static class RezultatShouldlyExtensions
{
    public static T ShouldBeOk<T, TError>(this Result<T, TError> result) =>
        result.TryGetValue(out var value, out _) ? value : throw new ShouldAssertException("Expected Result.Ok; actual Result.Error.");

    public static TError ShouldBeError<T, TError>(this Result<T, TError> result) =>
        result.TryGetValue(out _, out var error) ? throw new ShouldAssertException("Expected Result.Error; actual Result.Ok.") : error;

    public static T ShouldBeValid<T, TIssue>(this Validation<T, TIssue> validation) =>
        validation.TryGetValue(out var value, out _) ? value : throw new ShouldAssertException("Expected Validation.Valid; actual Validation.Invalid.");

    public static ImmutableArray<TIssue> ShouldBeInvalid<T, TIssue>(this Validation<T, TIssue> validation) =>
        validation.TryGetValue(out _, out var issues) ? throw new ShouldAssertException("Expected Validation.Invalid; actual Validation.Valid.") : issues;

    public static T ShouldBeSome<T>(this Maybe<T> value) =>
        value.TryGetValue(out var payload) ? payload : throw new ShouldAssertException("Expected Maybe.Some; actual Maybe.None.");

    public static void ShouldBeNone<T>(this Maybe<T> value)
    {
        if (value.IsSome)
        {
            throw new ShouldAssertException("Expected Maybe.None; actual Maybe.Some.");
        }
    }
}
```

Its checks, written here with xUnit attributes; use the test attribute of your framework:

```csharp shouldly
using System.Collections.Immutable;
using Rezultat;
using Shouldly;
using Xunit;

public sealed class RezultatShouldlyRecipeTests
{
    [Fact]
    public void ExtractsTheActiveBranch()
    {
        Result<int, string>.Ok(42).ShouldBeOk().ShouldBe(42);
        Result<int, string>.Error("refused").ShouldBeError().ShouldBe("refused");
        Validation<string?, string>.Valid(null).ShouldBeValid().ShouldBeNull();

        var issues = ImmutableArray.Create("bad name", "bad name");
        Validation<int, string>.InvalidMany(issues).ShouldBeInvalid().ShouldBe(issues);

        Maybe<int>.Some(42).ShouldBeSome().ShouldBe(42);
        Maybe<int>.None.ShouldBeNone();
    }

    [Fact]
    public void KeepsSomeNullApartFromNone()
    {
        Maybe<string?>.Some(null).ShouldBeSome().ShouldBeNull();
        default(Maybe<string>).ShouldBeNone();
        Should.Throw<ShouldAssertException>(() => Maybe<string?>.Some(null).ShouldBeNone());
    }

    [Fact]
    public void WrongBranchNamesOnlyTheBranches()
    {
        var failure = Should.Throw<ShouldAssertException>(() => Result<int, string>.Error("secret").ShouldBeOk());
        failure.Message.ShouldNotContain("secret");

        var some = Should.Throw<ShouldAssertException>(() => Maybe<string>.Some("secret").ShouldBeNone());
        some.Message.ShouldNotContain("secret");
    }

    [Fact]
    public void UninitializedKeepsTheCarrierGuard() =>
        Should.Throw<InvalidOperationException>(() => default(Validation<int, string>).ShouldBeValid());
}
```

- A wrong branch throws `ShouldAssertException` directly with constant branch names; the payload and the issues
  are not formatted. Do not replace the `throw` with a fail callback that could return.
- Success returns the exact payload, still nullable when its type is, or the stored issue array.
- `Some(null)` is Some: `ShouldBeSome` returns `null` and `ShouldBeNone` fails. `default` of `Maybe` is an ordinary
  None.
- An uninitialized `Result` or `Validation` keeps the native `InvalidOperationException` of `TryGetValue`. This
  differs from the xUnit package, which reports `Uninitialized` as an assertion failure; check `IsInitialized`
  explicitly when a test studies `default`.
- If you add a `customMessage` parameter, its content is your responsibility: interpolating the payload into it
  shows the data again. Later Shouldly assertions such as `ShouldBe` format their own values.

## Limits

- The package targets only `net10.0`. Its required qualification runs on Linux x64 with glibc (Ubuntu 24.04) and
  the .NET 10 SDK, including a trimmed and a Native AOT publication of a consumer there. The same checks can also
  run on Linux ARM64 with glibc as optional evidence; other platforms and architectures are not qualified.
- There is no general zero-allocation or zero-overhead promise. Delegates, captured variables, issue arrays and
  large value payloads have their usual cost; measure the paths that matter to you.
- Two libraries packed separately and referencing this package exchange its `Result` and `Validation` values
  directly in one application. Release qualification checks this with both libraries built against this version.
  A separate local development check, not part of release qualification, pairs a library built against the
  private 0.8.0 with a candidate of this line; it is not evidence for the released package and not a
  compatibility promise for `0.y.z`. Other version pairs are not covered.
- A copy of the package loaded into another `AssemblyLoadContext` defines different types; sharing a carrier needs
  the same loaded assembly.

## Versions and support

From `1.0.0` the package follows [Semantic Versioning](https://semver.org/spec/v2.0.0.html), in one version line
with `Rezultat.Testing.Xunit` and `Rezultat.Analyzers`: compatible fixes are patch releases, compatible additions
minor releases, and an incompatible change of the public contract a new major version. The contract is the public
source and binary API with its nullable annotations and the explicit promises of the README and XML documentation
shipped with a release: states, defaults and `null`, guards, evaluation, failures, dependencies and the limits
above. Examples and recipes show how to apply the contract; a further guarantee is always stated in explicit text.
It does not cover internal layout, hash codes across processes, performance or unqualified platforms. An
optimization keeps the promised accesses to the source, call order and failures. A departure from a shipped
promise is not silently treated as a fix: it takes an explicit compatibility decision and is named in the release
notes. The assembly version stays `1.0.0.0` for every `1.x` release as the chosen stable identity of
the line; package and file versions name the release. .NET would also load a newer assembly version, and the
fixed number does not detect an older DLL deployed in place of a newer one: that fails only when a missing
member is used. The earlier private `0.y.z` versions carry no compatibility promise; their assembly version
is the full number, such as `0.8.3.0`.

Source: https://github.com/one-man-wolf-pack/Rezultat. Questions, bug reports and feature requests:
https://github.com/one-man-wolf-pack/Rezultat/issues.

## Release notes

- 1.0.0: the first stable release; the [versioning promise](#versions-and-support) starts here. Compared with
  0.8.3, operations, signatures, nullable annotations, guards and exceptions, namespaces and overload binding are
  unchanged; the assembly version becomes `1.0.0.0`. The README adds the [async example](#async-code), the
  [limit on span payloads](#spans-and-borrowed-data) with a borrowed `Try` example, extends the formatting warning
  to `Maybe` and `Presence`, and adds `ShouldBeSome` and `ShouldBeNone` to the Shouldly recipe. The package names
  its project and repository. No action is needed besides updating the version.
- 0.8.3: documentation only. The README starts with choosing a type, installation and a quickstart, and adds the
  HTTP response and Presence JSON examples and the limits. Compared with 0.8.2, operations, signatures, nullable
  annotations, guards and exceptions, namespaces and overload binding are unchanged; no action is needed besides
  updating the version.
- 0.8.2: documentation only. Adds the formatting warning next to the states table, the guide for moving from
  local outcome types and the Shouldly recipe. Compared with 0.8.1, operations, signatures, nullable annotations,
  guards and exceptions, namespaces and overload binding are unchanged; no action is needed besides updating the
  version.
- 0.8.1: documentation only. Adds the states table and these notes. Compared with 0.8.0, operations,
  signatures, nullable annotations, guards and exceptions, namespaces and overload binding are unchanged; no
  action is needed besides updating the version.
- 0.8.0: the first issued `Rezultat` package. Its API, as described in this README, is the baseline; it is not a
  change relative to similar types in code outside this package.
