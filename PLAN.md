# PLAN — Issue 2: `Launch` Option A (caller-driven)

**Status:** DRAFT 2026-12-31 — ready to execute, not started.
**Decision anchor:** D3 (`context/DECISIONS.md`) — Option A adjudicated 2026-12-31. Option B (caller-provided resume strategy, needed by the supervisor variant) stays deferred; Option C rejected.
**Baseline:** `dotnet build && dotnet test --verbosity minimal` → 0 warnings, 29/29 green (verified 2026-12-31).

## Goal

Rewrite `CoroutineScope.Launch` per D3 Option A: delete the internal pump loop;
return `(IResumable<TYield,TResume>, Result<TYield>)` — handle + first yield,
same shape as `CreateAsync`. The caller drives the handshake via `ResumeAsync`;
the scope keeps ownership of cancellation/disposal and tracks the child's
`CompletionTask` so D2 (`CloseAsync` join) and D4 (fault observer) keep working.

**Why:** the pump loop discarded every yield and fed `default` into
protocol-shaped bodies (OPEN_ISSUES Issue 2). Driving is the driver's job; the
scope should be a cancellation/disposal boundary only.

## New signature (`Coro.NET/CoroutineScope.cs`, replaces L52–126)

```csharp
public async Task<(IResumable<TYield, TResume> Coroutine, Result<TYield> Yielded)> Launch<TYield, TResume>(
    Func<IYielder<TYield, TResume>, TResume?, Task<TYield>> body,
    TResume? resumeValue = default,
    CancellationToken cancellationToken = default)
    where TYield : notnull
    where TResume : notnull
```

- Body shape unchanged (only `Task<TYield>`; widening to all four `CreateAsync`
  shapes is a separate concern — likely rides the Issue 1 strategy refactor).
- `Launch` never throws for expected outcomes: a body that faults before the
  first yield returns `(handle, Result.Error(fault))` — the `CreateAsync`
  contract, verified in `Coroutine.cs` StartAsync (ChannelClosedException →
  await CompletionTask → Result.Error(real fault)).

## Implementation sketch

```csharp
var childCts = CancellationTokenSource.CreateLinkedTokenSource(this.cts.Token, cancellationToken);
var (coroutine, result) = await Coroutine.CreateAsync(body, resumeValue, childCts.Token);

// D4: a faulted body cancels the scope, joining siblings — runs even if the
// caller abandons the handle. CompletionTask completes only once the body has
// finished (channels completed in the body's finally), so childCts.Token is
// no longer observed when this fires — disposal is safe (same invariant as
// the old wrapper-task observer).
_ = coroutine.CompletionTask.ContinueWith(
    t =>
    {
        if (t.IsFaulted)
        {
            this.cts.Cancel();
        }

        childCts.Dispose();
    },
    CancellationToken.None,
    TaskContinuationOptions.None,
    TaskScheduler.Default);

// D2: CloseAsync joins this task; a faulted one is rethrown there.
this.children.Add(coroutine.CompletionTask);
return (coroutine, result);
```

**Changes vs. current code:**

- Delete the `Task.Run` wrapper and the pump loop (`while Status … ResumeAsync()`
  → `await coroutine.CompletionTask`).
- `children` tracks `coroutine.CompletionTask` instead of the wrapper task.
  `CloseAsync`/`DisposeAsync` are unchanged — they operate on
  `IReadOnlyList<Task>` and behave identically on a faulted/cancelled
  `CompletionTask` (faulted → `WhenAll` throws → inner rethrown; cancelled →
  `WhenAll` completes/cancels → caught → children cleared).
- Fault observer moves from the wrapper task to `CompletionTask` — same D4
  semantics, fires one step earlier (when the body faults, not when the pump
  rethrows it).
- `childCts` disposal moves to the same observer; invariant unchanged.
- XML docs rewritten: starts the body, returns handle + first yield, caller
  drives; scope owns cancellation/disposal.
- Fold in the Issue 4 fix: stale `_disposed` comment (L248) → `disposed`
  (OPEN_ISSUES says fold into whichever commit touches `CoroutineScope`).

**Intentional behavior changes:**

- The body's synchronous prefix (up to the first yield) now runs on the
  caller's context — the `Task.Run` offload is gone. Same semantics as
  `RunAsync` (which already awaits `CreateAsync` directly).
- A caller who abandons the handle leaves the body parked at `YieldAsync`
  until the scope is closed/cancelled: `CloseAsync` → `childCts` fires → body
  wakes with OCE → `CompletionTask` cancels. No leak beyond the parked
  coroutine; scope disposal reclaims it.
- The CA2016 `Task.Run` + `CancellationToken.None` note disappears with the
  wrapper (the three `Start*` ReadAsync sites keep their explicit Nones).

## Test migration (`Coro.NET.Tests/CoroutineScopeTests.cs` — 9 call sites, 8 tests)

Drive-loop idiom (caller-driven — legitimate under Option A; this is what the
old pump loop did, now owned by the caller):

```csharp
while (coroutine.Status is TaskStatus.WaitingForActivation or TaskStatus.WaitingToRun or TaskStatus.Running)
{
    _ = await coroutine.ResumeAsync(Unit.Value);
}
```

Termination: each `ResumeAsync` unblocks one `YieldAsync`; body completion (or
cancellation) flips `Status` out of Running. `ResumeAsync` never throws
(channel closed → `Result.Error`).

| # | Test (line) | Site | Migration |
|---|---|---|---|
| 1 | `LaunchChildRunsToCompletionSingleYield` (L98) | L102 | Destructure `(coroutine, result)`; assert `result` is Ok(Unit) — covers the new return contract; drive-loop; assert `coroutine.Status == RanToCompletion`. |
| 2 | `LaunchChildRunsToCompletionMultiYield` (L121) | L126 | Destructure; drive-loop; assert `yieldCount == 2` + `RanToCompletion`. |
| 3 | `LaunchRegistersChildInChildren` (L148) | L154 | Destructure; make `async Task`; `Assert.Single(scope.Children)` + `Assert.Same(coroutine.CompletionTask, onlyChild)` — `CompletionTask` is a stored auto-property, reference-stable (verified). |
| 4 | `CancelAllCancelsChildAtNextYield` (L174) | L181 | Destructure; run the drive-loop on a background task; `CancelAllAsync`; await the drive task; assert `coroutine.Status == Canceled` (body observes cancellation at its next `YieldAsync`; OCE → Canceled state). |
| 5 | `CloseAsyncCancelsRunningChildAndJoins` (L210) | L214 | Destructure; no driver needed — the body is parked at the first `YieldAsync` resumes-read by the time `Launch` returns; `CloseAsync`; assert `coroutine.Status == Canceled` + `Assert.Empty(scope.Children)`. Keep the existing 50 ms wait (harmless). |
| 6 | `ChildFaultCancelsScopeSiblingsStop` (L260) | L265, L273 | Both sites become `_ = scope.Launch(...)` (discard tuple). Faulted child: `Launch` returns `(handle, Error)` — does not throw; observer cancels the scope. Sibling: parks (or wakes immediately if the scope is already cancelled) — either ordering sets `siblingWasCancelled`. Keep existing delays; assert the flag. |
| 7 | `CloseAsyncRethrowsFirstFault` (L310) | L314 | `_ = scope.Launch(...)`; `CloseAsync` still rethrows the IVE — the faulted `CompletionTask` is in `children`; `WhenAll` throws AggregateException → inner rethrown (existing `CloseAsync` path, unchanged). |
| 8 | `DisposeAsyncCallsCloseAsync` (L331) | L335 | Destructure; resume once + `await coroutine.CompletionTask` (body completes); `DisposeAsync`; assert `Assert.Empty(scope.Children)`. |

Test count stays 29 (migration, not addition). Funcky note (WORKFLOW.md): no
`.Success` property — inspect with `.Switch(...)`/pattern matching. The
drive-loop is Status-driven and avoids Result inspection entirely; test 1's
Ok-assertion uses `.Switch(...)`.

## Unchanged

- `CloseAsync`, `DisposeAsync`, `RunAsync`, `RunAllAsync`, `RunScopedAsync`,
  `RunWithTimeoutAsync` — no signature or body changes.
- `Coroutine<TYield,TResume>`, `CreateAsync` overloads — untouched.
- `children` stays `IReadOnlyList<Task>`; only the tracked item changes.

## Verification

- `dotnet build --verbosity minimal && dotnet test --verbosity minimal` →
  0 warnings, 29/29. Baseline verified green 2026-12-31.
- TDD order: migrate tests first (compile failure = red), then implementation
  (green). Commit as one logical change so the green-gate holds on every
  commit — "commit only on green" beats "commit RED first" for a signature
  refactor that cannot build mid-flight.

## Commits (granular, per standing rules)

1. `feat(scope)!: Launch returns (IResumable, Result) — caller drives (D3 Option A)`
   — tests + implementation + Issue 4 comment fix. Body notes BREAKING CHANGE:
   `Launch` no longer pumps; callers must drive.
2. (docs, post-execution) `docs(context): issue 2 resolved` — `context/API.md`
   Launch section (new signature, no pump), `context/INDEX.md` ("Launch
   auto-pump" line + Issue 2 row → resolved), `context/OPEN_ISSUES.md` Issue 2
   → resolved, `context/DECISIONS.md` D3 "implementation pending" →
   implemented, root `CONTEXT.md` open-items line, delete this file.

## Verify-at-implementation (small unknowns)

- Exact Funcky `Result` inspection API for test 1's Ok-assertion (`.Switch`
  per WORKFLOW.md; confirm signature).
- Test 6 timing: verify the sibling flag is set in both observer orderings
  (analysis says yes; if flaky, keep/extend the 500 ms `WhenAny` delay).
- Confirm no analyzer complaints about discarding `Launch`'s task in tests
  6/7 (`_ =` should be fine).

## Out of scope

- Issue 3 (CTS mutability), Issue 1 (`StartAsync` consolidation) — next in
  queue, separate plans.
- `Launch` overloads for the other three body shapes.