# API

**Status:** LIVE — signatures verified against `Coro.NET/*.cs` on 2026-12-31.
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
  channels, so cancellation surfaces as `Result.Error` via `CompletionTask` —
  never as a throw from the factory.
- Body finishes without yielding → `ChannelClosedException` → await
  `CompletionTask` → `Result.Error(real fault)`, or
  `Result.Error(InvalidOperationException("Coroutine completed without yielding"))`.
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
  `ChannelClosedException` → `Result.Error(InvalidOperationException("Coroutine completed"))`.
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
- `Task Launch<TYield, TResume>(body, resumeValue = default, cancellationToken = default)`
  — fire-and-forget child:
  - child CTS = `CreateLinkedTokenSource(scope.cts.Token, cancellationToken)`
  - `Task.Run`: `CreateAsync(body, resumeValue, childCts.Token)` → pump loop
    `while (Status is WaitingForActivation or WaitingToRun or Running) ResumeAsync()`
    with **default** resume values (`OPEN_ISSUES.md` issue 2 — needs user
    adjudication, options A/B/C) → `await CompletionTask`.
  - always-run `ContinueWith`: child fault → `scope.cts.Cancel()` (siblings
    stop); child CTS disposed either way.
  - returns the child task; completes when the body finishes.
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
  `Result.Error`; timeout CTS disposed in `finally`.

## Result (Funcky.Monads)

`Result<TYield>` — success via `Ok<T>`, errors via `Result<T>.Error(Exception)`;
there is no `.Success` property — tests assert with `result.Switch(...)`.
Library convention: coroutine APIs return `Result`, never throw, for expected
outcomes (completion, cancellation, timeout, body faults).