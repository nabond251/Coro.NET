# Test Inventory

**Status:** LIVE (verified by grep against the test files, 2027-01-01). Code is the source of truth; this file is an index, not a contract.

## Suite state

- **37 tests, all async-only, all passing.**
- Gate: `dotnet build --verbosity minimal && dotnet test --verbosity minimal` → **0 warnings / 0 errors** (see `WORKFLOW.md`).
- The library is **Coroutine (async) only**: the sync Coenumerator implementation and its tests were removed with it in `539bcad` (session 9).
- xUnit v3; every test passes `TestContext.Current.CancellationToken` at call sites (xUnit1051, no pragmas — user rule).

## `CoroutineTests.cs` — 14 tests

| Line | Test | What it pins |
|------|------|--------------|
| 22 | `Greets` | Body runs synchronously during construction; first yield observable. |
| 43 | `Counts` | Ping-pong handshake carries values both directions. |
| 97 | `FirstResumePassesArgs` | `initialResumeValue` reaches the body's first await. |
| 119 | `ResumeReturnsYieldedValue` | `ResumeAsync` returns the `Result<TYield>` the body yielded. |
| 141 | `YieldReturnsResumeArgs` | `YieldAsync` returns what the resumer passed. |
| 164 | `ResumeGetsFinalReturn` | Final return value surfaces through the resume path. |
| 184 | `ResumeGetsAsyncFinalReturn` | Async body producing a final value without yielding delivers it through the create result (`6ff5b5d` issue-1 pin). |
| 205 | `CancelTokenWakesParkedCoroutine` | Cancellation wakes a parked coroutine; test waits for the `CompletionTask` transition (`2d2dd69` flake fix). |
| 249 | `CompletionTaskCompletesWhenBodyFinishes` | `CompletionTask` completes on normal body exit. |
| 273 | `CompletionTaskFaultsWhenBodyThrows` | Body fault lands on `CompletionTask`, not the factory. |
| 292 | `CreateAsyncTaskBodyFaultBeforeFirstYieldReturnsRealException` | Sync fault contained (D1/`9f3df8d`): real exception via the `Error` case, not "completed without yielding". |
| 314 | `CreateAsyncActionBodyFaultBeforeFirstYieldReturnsRealException` | Same contract for `Action` bodies (the `9f3df8d` sync-fault leak). |
| 336 | `CreateAsyncFuncBodyFaultReturnsRealException` | Same contract for `Func` bodies. |
| 362 | `ResumeAsyncAfterCompletionReturnsError` | Resume after completion returns `Error(InvalidOperationException)` — never throws. |

## `CoroutineScopeTests.cs` — 16 tests

`RunAsyncCompletesSuccessfully`, `RunAsyncCancelled`, `RunWithTimeoutAsyncDoesNotCrash`,
`LaunchChildRunsToCompletionSingleYield`, `LaunchChildRunsToCompletionMultiYield`,
`LaunchRegistersChildInChildren`,
`CancelAllCancelsChildAtNextYield`, `CloseAsyncCancelsRunningChildAndJoins`,
`CloseAsyncSecondCallIsNoOp`, `ChildFaultCancelsScopeSiblingsStop`, `CloseAsyncRethrowsFirstFault`,
`DisposeAsyncCallsCloseAsync`, `RunAsyncCanceledScopeYieldsError`, `RunScopedAsyncCanceledScopeYieldsError`,
`RunAllAsyncBodiesRunConcurrently`, `RunWithTimeoutAsyncParkedBodyTimesOutWithCancelError`.

## `ResultTests.cs` — 5 tests

| Test | What it pins |
|------|--------------|
| `OkCaseImplicitConversion` | `Ok<T>` lifts to `Result<T>` implicitly; value round-trips through an exhaustive switch. |
| `ErrorCaseImplicitConversion` | `Error` lifts implicitly; the fault message survives the switch. |
| `BareErrorPattern` | Bare `Error` type pattern matches without destructuring. |
| `TupleElementConversion` | Implicit case conversion applies at tuple-element positions. |
| `NestedResultList` | `Result<List<Result<T>>>` nests (the `RunAllAsync` shape) and matches with list patterns. |

## `Coro.NET.Demo.Tests/WizardTests.cs` — 2 tests

| Test | What it pins |
|------|--------------|
| `PostsValidReservationAsync` | Full wizard happy path with one bad-date retry: 13 effects ending in `PostReservation` (Mark Seemann, 4 diners, 2017-11-25 18:30 UTC). Driven by `FakeWizardInterpreter` scripted replies. |
| `PreventsOverbookedReservationAsync` | Bad-int retry ("four") + overbook guard: slots sum 3 < 4 diners → "Only 3 remaining seats.", no `PostReservation`. |

Both run `WizardDriver.RunAsync(interpreter, TestContext.Current.CancellationToken)` —
the driver is the union-switch resume loop (`Coro.NET.Demo/WizardDriver.cs`):
`Coroutine.CreateAsync<WizardEffect, WizardReply>` + manual `ResumeAsync`, ending
on the `Error` case (coroutine completed) per the union `Result` boundary docs (`API.md`).

## Removed with the Coenumerator (`539bcad`)

- `CoenumeratorTests.cs` (6 tests), `GenericCoenumeratorTests.cs` (2 tests) — sync implementation deleted; library is async-only.

## Coverage notes / gaps

- **Resume after completion:** covered by `ResumeAsyncAfterCompletionReturnsError` (post-completion resume returns an error `Result`). An older report claimed a plain uncaught `InvalidOperationException` from `ReadAsync` on a *completed-and-drained* channel; no dedicated test exists for that variant — carried in `OPEN_ISSUES.md`, not resolved here.
- **Cancellation semantics:** cancellation is owned by each coroutine's linked CTS and surfaces through `Result`/`CompletionTask`; channel I/O uses explicit `CancellationToken.None` (CA2016/S8949 contract — see `API.md`).
- **Defects D1–D7** (session 5 cleanup) all have regression coverage in the tables above; history in `archive/`.
