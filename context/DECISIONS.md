# Design Decisions — locked

**Status:** LIVE (2026-12-31). Source of truth for design decisions (convention C5): root `CONTEXT.md` carries one-line summaries only; changing a decision means editing this file first, then the root summary.

## D1. Ping-pong is sacred

**Bidirectional yield/resume handshake** — LOCKED by user 2026-12-29. Structure goes on top of it; never a replacement. Every layer (factories, scope, extensions) composes on the `YieldAsync`/`ResumeAsync` handshake.

## D2. CloseAsync = cancel + join

User-approved design: `_cts.CancelAsync()` → `await Task.WhenAll(children)` → clear. Cancel-first ensures parked children wake via cancellation instead of hanging forever. Covered by `CloseAsyncCancelsRunningChildAndJoins`, `CloseAsyncSecondCallIsNoOp`.

## D3. Launch auto-pump is the default resume policy

Loop `ResumeAsync()` with `default` value while body Status is running, then `await CompletionTask` to propagate fault/cancel. Callback/Channel resume policies deferred to follow-up.

> **Open question:** the design session reopened whether the scope should drive coroutines to completion at all. Carried forward verbatim in `OPEN_ISSUES.md` issue 2 — awaiting user adjudication. This restructure does not settle it.

## D4. Failure propagation: child fault cancels the scope

Child fault cancels the scope's `_cts` (via always-run `ContinueWith` observer), so siblings observe cancellation; `CloseAsync` rethrows the first real fault (inspects each child's `IsFaulted`, unwrapped). Covered by `ChildFaultCancelsScopeSiblingsStop`, `CloseAsyncRethrowsFirstFault`.

## D5. Sync body faults are contained (session 9, `9f3df8d`)

`StartAsyncAction`'s wrapper catches synchronous throws and returns `Task.FromException` — body faults land on `CompletionTask`/`Result`, never escape `CreateAsync`. The async wrappers (`StartAsync`, `StartAsyncFunc`) get this for free. Regression: `CreateAsyncActionBodyFaultBeforeFirstYieldReturnsRealException`.

## D6. CoroutineScope with explicit tokens

User prefers `CoroutineScope` with explicit `CancellationToken` parameters over ambient `AsyncLocal`-based scoping (`ScopedCoroutine`). Cancellation flows through the scope's CTS, linked per child.

## D7. Async-only library (session 9, `539bcad`)

The sync Coenumerator implementation and its tests were removed; the library is Coroutine (async) only. One execution model, one surface.

## D8. No null-forgiveness (`!`)

User rule: handle nulls with guards or type design — e.g. `CloseAsync`'s fault rethrow inspects `IsFaulted` and unwraps without `!`.

## D9. Tests build cleanly, zero warnings, no pragmas

User rule: xUnit1051 is satisfied by passing `TestContext.Current.CancellationToken` at call sites — never suppress with `#pragma warning disable`. Both projects: `TreatWarningsAsErrors=true`, `EnforceCodeStyleInBuild=true`.
