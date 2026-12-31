# Architecture

**Status:** LIVE (rewritten for the async-only library, 2026-12-31). Verified against `Coroutine.cs`, `Coroutine{TYield,TResume}.cs`, `CoroutineScope.cs`, `CoroutineScopeExtensions.cs`. The sync Coenumerator was removed in `539bcad`; its history lives in `context/archive/PRE_REMOVAL.md`. Signatures: `API.md`. Locked choices: `DECISIONS.md`. Open questions: `OPEN_ISSUES.md`. Forward direction: `VISION.md`.

## Shape of the library

Everything is async. Three moving parts:

- **`Coroutine<TYield, TResume>`** — a Task-like coroutine that starts executing at construction (the body runs until its first yield/park). Body and driver exchange values over two bounded channels (capacity 1): `yields` (`TYield`, body → driver) and `resumes` (`TResume?`, driver → body). Implements `IYielder`, `IResumable`, `IAsyncDisposable`.
- **`Coroutine.CreateAsync`** — four factory overloads covering async and sync body shapes (table in `API.md`); each builds the channels, starts the coroutine, and returns `(IResumable, Result<TYield>)`: the first yielded value or an error. Factories never throw for expected outcomes.
- **`CoroutineScope`** — non-generic structured-concurrency owner: a `List<Task>` of launched children, one `CancellationTokenSource`, a `disposed` flag. Fire-and-forget `Launch` (auto-pumped), `RunAsync`/`RunAllAsync` awaited by the caller, `CancelAllAsync`/`CloseAsync`/`DisposeAsync` lifecycle.
- **Extensions** — `RunScopedAsync` and `RunWithTimeoutAsync` wrap a single coroutine in a throwaway scope (`CoroutineScopeExtensions.cs`).

## Channel flow — ping-pong handshake (D1, sacred)

```
   yields  (TYield, cap 1)       : body ──▶ driver
   resumes (TResume?, cap 1)     : driver ──▶ body

   YieldAsync(v)   : 1. write yields(v)   2. wait resumes   3. read resumes → return r
   ResumeAsync(r)  : 1. write resumes(r)  2. read yields → Result<TYield>
```

- Both channels are `Channel.CreateBounded<T>(1)`: capacity 1 enforces strict lockstep — one in-flight value per direction, natural backpressure, no buffering.
- `YieldAsync` uses the coroutine's cancellation token — a parked body wakes on cancellation.
- `ResumeAsync` uses `CancellationToken.None` on both operations (CA2016): it returns a `Result` and never throws — a closed channel becomes `Result.Error(InvalidOperationException("Coroutine completed"))`.

## Coroutine state machine

`Status` is the underlying `CompletionTask.Status`. There is no lazy start: the constructor assigns `CompletionTask = body(this, initialResumeValue)`, so the body begins immediately (Task-style).

```
   [constructed] ──ctor──▶ [Running] ⇄ [Parked] ──body returns──▶ [Completed] ──▶ [Terminated]

   Running ⇄ Parked   : YieldAsync(v) writes yields, then parks on resumes;
                        ResumeAsync(r) writes resumes, then reads the next yield.
   → Completed        : body returned; the finally block TryCompletes both writers.
   → Terminated       : channels closed; further ResumeAsync → Result.Error.
   Off-nominal        : body throws or token fires → CompletionTask faults/cancels;
                        the factory converts it to Result.Error (never a throw).
```

- **Sync-fault containment:** sync-body overloads are wrapped by `StartAsyncAction` — `catch (Exception ex) → Task.FromException(ex)` — so a fault thrown *during* the constructor call lands on `CompletionTask` instead of escaping `CreateAsync` (`9f3df8d`).
- **Cancellation:** the token fires → the parked `YieldAsync` channel operation throws → the body unwinds → `CompletionTask` faults/cancels. The factory's first-yield read catches `ChannelClosedException`, awaits `CompletionTask`, and converts the outcome to `Result.Error` — which is why that read passes `CancellationToken.None` (the comment in `Coroutine.cs` spells out the contract).
- **No yield:** a body that completes without ever yielding gets `Result.Error(InvalidOperationException("Coroutine completed without yielding"))` from the factory.

## CoroutineScope lifecycle

```
   Create() / Create(ct)      ct → linked CTS swapped in via object initializer
         │
         ├─ Launch(body, rv, ct)    childCts = link(scope.cts, ct)
         │    Task.Run (its own token intentionally None — cancellation is
         │    owned by childCts and surfaced through Result/CompletionTask):
         │      CreateAsync(body, rv, childCts.Token)
         │      pump: while Status ∈ {WaitingForActivation, WaitingToRun, Running}:
         │              _ = await coroutine.ResumeAsync()     (default resumes — D3)
         │      await coroutine.CompletionTask
         │    registers ContinueWith (always-run):
         │      faulted → scope.cts.Cancel(); always dispose childCts
         │    children.Add(childTask); returns childTask
         │
         ├─ RunAsync(body, rv)      CreateAsync(body, rv, scope.cts) → first-yield Result
         │                          (caller awaits; not a tracked child)
         ├─ RunAllAsync(bodies)     ToList() forces every CreateAsync to start
         │                          (concurrent), then awaits in body order;
         │                          results are not tracked children
         │
         ├─ CancelAllAsync()        scope.cts.CancelAsync()
         ├─ CloseAsync()            disposed guard → CancelAsync → WhenAll(children)
         │                          (AggregateException swallowed) → children.Clear()
         │                          → rethrow first faulted child, unwrapped
         │                          (InnerException ?? Exception)
         └─ DisposeAsync()          CloseAsync() owns the guard → cts.Dispose()
```

- **Tracked vs untracked:** only `Launch` children enter `children` and get joined by `CloseAsync` (D2: cancel + join — parked children wake via cancellation instead of hanging). `RunAsync`/`RunAllAsync` are fully awaited by the caller; the scope token can still cancel them mid-flight, but they are not re-joined at close.
- **A child fault cancels the scope:** the always-run `ContinueWith` cancels `scope.cts` when a child faults so siblings stop (fail-fast), and always disposes the linked `childCts` (the child task only completes once the body has finished, so the token is no longer observed).
- **Pump-loop caveat:** `Launch` resumes with `default` values until the status leaves the running states — that is the D3 auto-pump default policy, but whether it is the right design is **open issue 2** in `OPEN_ISSUES.md` (carried forward verbatim, awaiting user adjudication).

## Error handling — Funcky `Result<T>`

- **Success** is the `Ok` case: yielded values enter `Result<TYield>` through Funcky's implicit conversion (`Ok<T>`). There is no `.Success` property.
- **Failure** is `Result<T>.Error(Exception)` — the only failure constructor used anywhere in the library.
- Consumers match with `result.Switch(...)`; tests assert with `Switch`, never property checks (see `API.md`).
- Errors stay inside the type system at every boundary: factories return `(IResumable, Result<TYield>)`; `ResumeAsync` never throws; `CloseAsync` rethrows the first child fault *unwrapped* (not as `AggregateException`); `RunWithTimeoutAsync` converts `OperationCanceledException` into `Result.Error` with the timeout message.

## Memory model & threading notes

- A coroutine is two capacity-1 channels plus one `Task` — allocation-light; no stored `IEnumerator` state (that was the removed Coenumerator's model).
- `CoroutineScope` holds a plain `List<Task>` with no lock: `Launch` appends on the calling thread; `CloseAsync` joins via `Task.WhenAll(children)`. Design for single-threaded orchestration; cross-thread fan-out goes through `RunAllAsync` or explicit `Task` work.
- `Coroutine.DisposeAsync` awaits `CompletionTask` if still running, completes both writers, then drains both readers (`WaitToReadAsync` — the catch is purely defensive; `Complete()` on a drained channel simply returns `false`).

## Performance notes

| | Coroutine | CoroutineScope |
|---|---|---|
| Activation | eager — ctor starts the body | `Launch`: `Task.Run`; `Run*`: inline |
| Backpressure | capacity-1 lockstep per coroutine | per-child coroutines |
| Cancellation | token → channels complete | scope CTS + linked child CTS |
| Failure | `Result` at every boundary | fault cancels scope; `CloseAsync` rethrows first |

Forward-looking ideas (channel configuration, chaining, the `Step` abstraction) live in `VISION.md`, not here.