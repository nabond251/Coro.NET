# Coro.NET Context (live)

## Current State — handoff 2026-12-29 (end of structured-concurrency session)

**Repo**: `master` @ `e219c06` ("feat: add CompletionTask to IResumable for child completion observation"), clean tree, **26 commits ahead of origin/master**.

**Verified baseline** (this session): `dotnet build` → 0 errors, 24 warnings (48 lines, all pre-existing CS0693/CS8714 in `Coroutine.cs` lines 15/55/61/85/89/95 — out of scope). `dotnet test` → **20 total, 20 succeeded, 0 failed** (622 ms). `--filter` is unsupported by this test runner (dumps CLI help); run the full suite and grep for names. Rebuild before trusting a `--no-build` test run (stale binaries once produced a phantom failure).

### Programme in flight: pump-driven structured concurrency (Kotlin-CScope-style structure, ping-pong preserved)

**LOCKED DESIGN DECISION (user, 2026-12-29)**: the yield/resume ping-pong is the point of the library and will NOT be replaced by autonomous `launch`-style children. Structure layers *over* pump-driven coroutines: scope = registry + pump + cancellation + join. Partial Kotlin CScope parity is an accepted tradeoff.

Task list status (6 items):
1. ✔ RED: cancellation test — parked coroutine wakes on CancellationToken (`CancelToken_WakesParkedCoroutine`, `CoroutineTests.cs:134–165`).
2. ✔ GREEN: `CancellationToken` plumbed into `Coroutine` ctor (optional trailing param, `= default`), `YieldAsync` (both `WriteAsync` and `WaitToReadAsync`), and `CreateAsync(Func<…, CancellationToken, Task>)` overload. Committed `f0ba547` (2 files, +50/−6).
3. ✔ RED+GREEN: `IResumable.CompletionTask` — `Task CompletionTask { get; }` on the interface; `Coroutine` implements as direct passthrough `public Task CompletionTask => this.task;` (body task carries completion/fault/cancel semantics). Two tests: `CompletionTask_CompletesWhenBodyFinishes`, `CompletionTask_FaultsWhenBodyThrows`. Committed `e219c06` (3 files, +43).
4. ✔ RED+GREEN: `CoroutineScope` nursery — `Launch`, `CloseAsync` (cancel + join via `CompletionTask`), failure propagation. Committed `5ad2e86` (1 file, +114/−9). See below for API surface.
5. ☐ RED+GREEN: supervisor variant (isolate child faults).
6. ☐ Update CONTEXT.md + ARCHITECTURE.md; final build/test/commit.

### Design agreed for the scope rewrite (todo 4)

- `CoroutineScope : IAsyncDisposable` with child task registry (`List<Task>`), built on `CompletionTask` for joins.
- Resume policies: **Auto** (default), **Callback** (`onYield(yielded, ct) → Task<TResume>`), **Channel**.
- `CloseAsync()` = `_cts.Cancel()` → `await Task.WhenAll(children)` → clear; `DisposeAsync() => CloseAsync()`.
- Failure propagation: child fault cancels scope `_cts` and rethrows; optional `SupervisorCoroutineScope` isolates faults.
- Token = optional trailing parameter with `= default` on ctor/factories → source-compatible with locked `CreateAsync` signature.
- `CoroutineScope.Create` (sync-ish factory) and `Coenumerator.Create` are different types; unchanged by all of this.

### Known defects still unfixed (fix as encountered, esp. in todo 4)

- `CoroutineScope.RunAsync` (~L95) / `RunAllAsync` (~L113) build linked CTSs **never passed anywhere** → `CancelAll()` cancels a token no coroutine observes.
- `RunAllAsync` is sequential despite "concurrently" doc; no child list → nothing to join.
- Scope `DisposeAsync` (~L175–182) **now calls `CloseAsync()` which awaits children** (fixed in 5ad2e86).
- `Coroutine.StartAsync`/`StartAsyncAction` `finally { TryComplete(); }` masks body exceptions as `"Coroutine completed without yielding"`.
- `StartAsyncFunc` has **no `finally`** → throwing sync body leaves writers uncompleted → `CreateAsync`'s `ReadAsync()` hangs forever.
- `Coroutine.DisposeAsync` awaits `this.task` unconditionally → hangs for an undriven parked body.
- Only `CreateAsync(Func<…,Task>)` takes a token; `StartAsyncAction`, `StartAsyncFunc` and the other three overloads do not; `ResumeAsync` takes no `CancellationToken`.
- Eager `Task<TYield>` overload may silently drop its final return value via delegate covariance (dead `bodyAsync` branch in `StartAsync` L27–34) — untested.
- `CoroutineScope.CancelAll()` does not link child CTS to scope CTS → cancelling scope CTS does not propagate to children.
- `CoroutineScope.Launch` does not link child CTS to scope CTS → explicit token required for cancellation.

### LOCKED DESIGN DECISION (user, 2026-12-29): `Create` → `CreateAsync`

All four `Coroutine<TYield,TResume>.Create` overloads renamed to `CreateAsync`, returning `Task<(IResumable<TYield, TResume> Coroutine, Result<TYield> Yielded)>`. Element name `Yielded` over `FirstYield`. Do not reopen. Eager-start invariant: when `CreateAsync` returns, the body has reached its next suspension point.

## Architecture

### Core Components

#### `Coenumerator` / `Coenumerator<TYield, TResume>` (sync)
- `IEnumerable` / `IEnumerable<TYield>` over `yield return`; `Resume(TResume?)` → `(bool status, TYield? value)`; `Context` with typed `GetValue<T>()`/`Value`. Unaffected by async work.

#### `Coroutine<TYield, TResume>` (async, `Coro.NET/Coroutine.cs`, ~250 lines)
- Implements `IYielder<TYield, TResume>`, `IResumable<TYield, TResume>`, `IAsyncDisposable`; **eager start**: ctor creates channels, wraps body, starts it synchronously inline (`this.task = body(this, initialResumeValue)`). Sole implementer of `IResumable` (verified: 15 matches, only `Coroutine.cs:11` declares implementation).
- `Status` (`TaskStatus`, non-nullable) and `CompletionTask` (passthrough of `this.task`).
- `YieldAsync` (~L202): writes yield (capacity-1 channel), then awaits resume; both ops observe the ctor token.
- `ResumeAsync` (~L212): writes resume, awaits next yield; on `ChannelClosedException` returns `Result<TYield>.Error(InvalidOperationException("Coroutine completed"))`. Takes no CancellationToken.
- `DisposeAsync` (~L229): completes both writers, awaits body, disposes channels.
- `CreateAsync` (~L49–130): 4 overloads via private `StartAsync`/`StartAsyncAction`/`StartAsyncFunc`; `catch (ChannelClosedException)` → `Result<TYield>.Error(InvalidOperationException("Coroutine completed without yielding"))`.

### Interfaces
```csharp
// IYielder.cs
Task<TResume?> YieldAsync(TYield value);
// IResumable.cs
TaskStatus Status { get; }
Task CompletionTask { get; }   // NEW (e219c06): observes body completion/fault/cancel
Task<Result<TYield>> ResumeAsync(TResume? value = default);
```

### `CoroutineScope` (`Coro.NET/CoroutineScope.cs`, ~200 lines) — nursery API implemented (todo 4)
- `CoroutineScope : IAsyncDisposable` with child task registry (`List<Task>`), built on `CompletionTask` for joins.
- `Create()` / `Create(CancellationToken)` factory; explicit cancellation tokens (no `AsyncLocal`).
- `Launch<TYield, TResume>(Func<IYielder, TResume?, Task<TYield>>, TResume?, CancellationToken)` registers a child coroutine with the scope. The body executes immediately upon `CreateAsync` return (it has yielded once). `Launch` calls `ResumeAsync` to unblock the parked coroutine.
- `CloseAsync()` = awaits `Task.WhenAll(_children)` (via `CompletionTask`) → clears registry. Exceptions from faulted children propagate as-is (not wrapped in `AggregateException`).
- `DisposeAsync()` = `await CloseAsync()` → `_cts.Dispose()`.
- `RunAsync<TYield, TResume>(Func<IYielder, TResume?, Task<TYield>>, TResume?)` runs a coroutine within the scope's cancellation context (linked CTS). Returns the first yield.
- `RunAllAsync<TYield, TResume>(IEnumerable<Func<IYielder, TResume?, Task<TYield>>>, TResume?)` runs multiple coroutines concurrently (currently sequential — defect). Returns list of first yields.
- `CancelAll()` cancels the scope's `_cts` (currently does not link child CTS — defect).

## Build Configuration

- **Framework**: `net11.0` (preview); nullable enable; implicit usings.
- **Dependencies**: `Funcky` 4.1.0, `Funcky.Analyzers` 3.1.0.
- **Tests**: xUnit v3 + Microsoft Testing Platform. `CoroutineTests.cs` uses file-scoped `#pragma warning disable xUnit1051` (tests deliberately own their tokens; don't rewrite to `TestContext.Current.CancellationToken`). Tests must build warning-clean apart from the CS0693/CS8714 baseline.
- Commands: `dotnet build --verbosity minimal`, `dotnet test --verbosity minimal`. No `--filter` support; use `--no-incremental` when auditing warnings.

## Test Coverage (verified 2026-12-29): 20 tests — 20 passing, 0 failing

- `CoroutineTests` (11): `Greets` (`"hi"`), `Counts` (`"co 1"`…`"co 10"`), `FirstResumePassesArgs`, `ResumeReturnsYieldedValue` (`(20,10)`→`(30,10)`), `YieldReturnsResumeArgs` (`(4,5)`→`"co 4 5"`), `ResumeGetsFinalReturn` (`(6,7)`), `CancelToken_WakesParkedCoroutine` (`TaskStatus.Canceled` within 2000 ms), `CompletionTask_CompletesWhenBodyFinishes`, `CompletionTask_FaultsWhenBodyThrows` (`InvalidOperationException("boom")` surfaces via `Assert.ThrowsAsync`), + 2 others.
- `CoroutineScopeTests` (3): scope runners succeed without crash; consume via `result.Switch(err, ok)`.
- `CoenumeratorTests` / generic coenumerator tests: sync coverage, unaffected.

## Known Issues / Notes

1. `CS8620` at `CoroutineTests.cs(137,57)`: pre-existing, test-side; do NOT "fix" by changing test semantics.
2. Channel capacity hardcoded to 1 (`Coroutine.cs`): fine for handoff semantics; multi-yield bodies rely on strict resume/yield alternation. Bounded(1) backpressure/hang risk if pump stalls.
3. `ARCHITECTURE.md:208` documents `Result<T>.Success` which does not exist in Funcky 4.1.0 (use `Ok<T>` implicit conversion). Also documents a non-existent `Result<T>.Success` — stale, fix in todo 6.
4. `CoroutineScope.RunAsync` semantics changed under `CreateAsync` (returns first advance instead of second).
5. UNVERIFIED hypotheses (check before/while doing todo 4): whether faulted body surfaces through `CompletionTask` as the original exception (passthrough suggests yes, `StartAsync`'s `finally { TryComplete(); }` may transform — untested); `CompletionTask` on a never-yield/`StartAsyncFunc` body (known missing `finally` defect); `resumes.Reader.WaitToReadAsync(ct)` cancellation vs child mid-`WriteAsync`.

## Git History (newest first)

- `5ad2e86` fix: CoroutineScope.Launch always calls ResumeAsync to unblock parked coroutines (1 file, +114/−9)
- `e219c06` feat: add CompletionTask to IResumable for child completion observation (3 files, +43)
- `f0ba547` feat: plumb CancellationToken into Coroutine suspension points (2 files, +50/−6)
- `d7ce5d1` Reinstate original tests, for eager coro
- `85ce5f7` docs: update CONTEXT.md with Create→CreateAsync completion
- `613147a` feat: rename Coroutine.Create to CreateAsync, return (handle, first-yield) tuple
- `8d7fbcb` refactor: fold initial resume into Create in CoroutineScope runners
- `14ce4c0` docs: fix state machine diagrams (last LAZY-start ground truth; `git show 14ce4c0:Coro.NET/Coroutine.cs` recovers lazy source)

Branch: `master` → `origin/master` (ahead 26, behind 0). Working tree clean.

## Conventions

- Granular commits: one logical change per commit; never leave the tree dirty; `dotnet build && dotnet test --verbosity minimal` after each change.
- TDD red/green/refactor; tests are the spec; verify RED and GREEN mandatorily; no extra features in GREEN.
- No null-forgiveness (`!`); no type erasure; strong typing.
- Keep `CONTEXT.md` updated as you go, not just at session end.
- Ping-pong (bidirectional yield/resume handshake) is sacred — structure on top, never a replacement.