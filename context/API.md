# API

**Status:** LIVE — signatures verified against `Coro.NET/*.cs` on 2027-01-01.
**Rule:** code is the source of truth; if this file disagrees, fix this file.
Library is async-only (Coenumerator removed in `539bcad`). Public generics carry
`where TYield : notnull where TResume : notnull` unless noted.

## Coroutine (static factory)

`Coroutine.CreateAsync<TYield, TResume>(body, initialResumeValue = default, cancellationToken = default)`
→ `Task<(IResumable<TYield, TResume> Coroutine, Result<TYield> Yielded)>`.
Four overloads by body shape:

| # | body | final value | start path |
|---|------|-------------|------------|
| 1 | `Func<IYielder<TYield,TResume>, TResume?, Task>` | none | `StartAsync` |
| 2 | `Action<IYielder<TYield,TResume>, TResume?>` | none | `StartAsyncAction` (sync wrapper) |
| 3 | `Func<IYielder<TYield,TResume>, TResume?, Task<TYield>>` | yes | `StartAsync` |
| 4 | `Func<IYielder<TYield,TResume>, TResume?, TYield>` | yes | `StartAsyncFunc` (writes final to yields) |

Contract (all four):

- Two bounded channels, capacity 1: `yields` (body→driver), `resumes`
  (driver→body). The body executes synchronously during construction, Task-style.
- The factory awaits the first yield with `CancellationToken.None` (CA2016).
  Cancellation is owned by the caller token given to the ctor: it completes the
  channels, so cancellation surfaces as `Error` via `CompletionTask` —
  never as a throw from the factory.
- Body finishes without yielding → `ChannelClosedException` → await
  `CompletionTask` → `Error(real fault)`, or
  `Error(InvalidOperationException("Coroutine completed without yielding"))`.
- Overload 2 wraps sync faults into `Task.FromException` so they land on
  `CompletionTask` instead of escaping the constructor (`9f3df8d`).
- The three `Start*` helpers share a ~40-line tail — duplication tracked as
  `OPEN_ISSUES.md` issue 1.

## Coroutine\<TYield, TResume\>

`class Coroutine<TYield, TResume> : IYielder<TYield, TResume>, IResumable<TYield, TResume>, IAsyncDisposable`

- ctor `(Channel<TYield> yields, Channel<TResume?> resumes, Func<Coroutine<TYield,TResume>, TResume?, Task> body, TResume? initialResumeValue = default, CancellationToken cancellationToken = default)`
  — starts the body immediately (`CompletionTask = body(this, initialResumeValue)`).
- `TaskStatus Status => CompletionTask.Status`
- `Task CompletionTask { get; }` — completes when the body finishes; faults with
  the body's exception; cancels when the token fires.
- `Task<TResume?> YieldAsync(TYield value)` — body side: writes `yields`, then
  waits/reads `resumes`; both use the ctor token.
- `Task<Result<TYield>> ResumeAsync(TResume? value = default)` — driver side:
  writes `resumes`, reads `yields`, both `CancellationToken.None`;
  `ChannelClosedException` → `Error(InvalidOperationException("Coroutine completed"))`.
  Never throws.
- `ValueTask DisposeAsync()` — awaits `CompletionTask` if incomplete, completes
  both writers, defensive drain (`WaitToReadAsync` after `Complete()` returns
  false; the catch is purely defensive).

## Interfaces

- `IYielder<TYield, TResume>` (no constraints): `Task<TResume?> YieldAsync(TYield value)`.
- `IResumable<TYield, TResume>` (`where TYield : notnull`): `TaskStatus Status`,
  `Task CompletionTask`, `Task<Result<TYield>> ResumeAsync(TResume? value = default)`.
- `CreateAsync` returns `IResumable<...>` — the driver never sees the concrete
  class or the channels.

## CoroutineScope

`class CoroutineScope : IAsyncDisposable` — non-generic, explicit cancellation
(no ambient `AsyncLocal`; user-locked).

- `CancellationToken CancellationToken => cts.Token`
- `IReadOnlyList<Task> Children`
- `static CoroutineScope Create()` — fresh CTS.
- `static CoroutineScope Create(CancellationToken cancellationToken)` — CTS
  linked to the caller token.
- `Task<(IResumable<TYield, TResume> Coroutine, Result<TYield> Yielded)> Launch<TYield, TResume>(body, resumeValue = default, cancellationToken = default)`
  — caller-driven child (D3 Option A):
  - child CTS = `CreateLinkedTokenSource(scope.cts.Token, cancellationToken)`
  - `CreateAsync(body, resumeValue, childCts.Token)` runs the body to its first
    yield; Launch returns the handle + first yield (or error Result). The caller
    drives the handshake with `ResumeAsync`. Never throws for a faulted body.
  - always-run `ContinueWith` on `CompletionTask`: child fault → `scope.cts.Cancel()`
    (siblings stop); child CTS disposed either way.
- `Task<Result<TYield>> RunAsync<TYield, TResume>(body, resumeValue = default)`
  — `CreateAsync` with the scope token; returns the first yield.
- `Task<Result<List<Result<TYield>>>> RunAllAsync<TYield, TResume>(bodies, resumeValue = default)`
  — `ToList()` forces every start to run before the first await (bodies execute
  concurrently); awaits in body order; one `Result` per body.
- `Task CancelAllAsync()` — `cts.CancelAsync()` (cooperative).
- `Task CloseAsync()` — idempotent (`disposed` flag): cancel →
  `Task.WhenAll(children)` (join faults swallowed) → rethrow the first real
  child fault unwrapped (AggregateException inner) → clear registry.
- `ValueTask DisposeAsync()` — `CloseAsync()` then `cts.Dispose()`.
  CloseAsync owns the `disposed` guard.

## CoroutineScopeExtensions

- `Task<Result<TYield>> RunScopedAsync<TYield, TResume>(this CoroutineScope scope, body, resumeValue = default)`
  — `CreateAsync` with `scope.CancellationToken`; returns the first yield.
- `Task<Result<TYield>> RunWithTimeoutAsync<TYield, TResume>(this CoroutineScope scope, body, TimeSpan timeout, resumeValue = default)`
  — linked timeout CTS + `CancelAfter(timeout)`; cooperative: a parked body is
  cut short when it next yields, not mid-await; `OperationCanceledException` →
  `Error`; timeout CTS disposed in `finally`.

## Result (Coro.NET union)

```csharp
public readonly union Result<T>(Ok<T>, Error);
public record class Ok<T>(T Value);               // success — carries a yielded value
public record class Error(Exception Exception);   // failure — CA1716 suppressed (F# convention)
```

- No combinator surface (no `Switch`/`Match`/`Map`, no `.Success`). Consume with
  exhaustive `switch` — the compiler enforces case coverage (CS8509):
  `case Ok<T>(var value):` / `case Error(var e):`, or bare `case Error:`.
- Construct via `new Ok<T>(v)` / `new Error(ex)`; compiler-generated implicit
  conversions lift each case to `Result<T>` — including tuple elements and
  nesting (`Result<List<Result<T>>>`, the `RunAllAsync` shape). Pinned by
  `ResultTests` (5 facts).
- Error side pinned to `Exception` (mirrors Funcky's `Result<T, Exception>`);
  generalizing to `Result<T, TError>` is a later decision.
- Library convention: coroutine APIs return `Result`, never throw, for expected
  outcomes (completion, cancellation, timeout, body faults).