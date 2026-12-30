# Coro.NET — Development Context

**Last updated:** 2026-12-29 (session 5: defect cleanup — plan committed, execution starting)
**Repo:** `C:\Users\nabon\source\repos\Coro.NET` · branch `master` · **33 commits ahead** of origin/master · tree clean · build green (0 errors, 24 pre-existing `Coroutine.cs` warnings) · **29/29 tests pass**

---

## Current State (2026-12-29 session 4, todo 4 GREEN)

- **Repo:** `C:\Users\nabon\source\repos\Coro.NET` · branch `master` · **29/29 tests pass** · zero warnings from test projects (only the 24 pre-existing `Coroutine.cs` library warnings remain)
- **Todo 4 complete:** `CoroutineScope` nursery — `Launch` (linked child CTS + status pump loop + fault observer), `CloseAsync` (cancel-then-join, rethrows first real fault), `CancelAll`, `DisposeAsync` → `CloseAsync`. 12 scope tests green.
- **Commits:** `d6d4d48` (scope fix) · `a18e956` (scope tests) · `57ca31d` (CoroutineTests pragma removal + xUnit1051 call-site fixes) · this doc commit.
- **No pragmas anywhere:** xUnit1051 satisfied by passing `TestContext.Current.CancellationToken` at call sites (user rule).
- **Still open (see Known Defects):** `Coroutine.cs` StartAsync masks body faults before first yield; `RunAsync`/`RunAllAsync`/`RunScopedAsync`/`RunWithTimeoutAsync` CTSs not plumbed; dead extension `Launch`; `RunAllAsync` sequential.
- **Next:** defect cleanup (plan below, user-approved 2026-12-29); todo 5 (supervisor) and todo 6 (docs) after.

## Defect Cleanup Plan (session 5, user-approved)

**Scope:** the "Still outstanding" defects below + `StartAsyncFunc` missing-`finally` hang. TDD: RED tests first, one fix per commit, build+test green after each. No pragmas, no `!`, optional trailing `CancellationToken cancellationToken = default`.

**Defects → fixes:**

- **D1 — `StartAsync`/`StartAsyncAction`/`StartAsyncFunc` mask body faults before first yield.** Body throws → `finally` completes writers → `ReadAsync` throws `ChannelClosedException` → caught → generic `Error(InvalidOperationException("Coroutine completed without yielding"))` hides the real exception. **Fix:** in each `ChannelClosedException` catch, `try { await co.CompletionTask; } catch (Exception ex) { return Error(ex); }` (awaiting a faulted task rethrows the original unwrapped — no `AggregateException` unwrap needed, no `!`), else keep the generic error. **Also `StartAsyncFunc` has NO `finally`** → sync body throw leaves writers open → `ReadAsync` hangs forever. Restructure: `try { var final = body(...); await yields.Writer.WriteAsync(final); } finally { yields.Writer.TryComplete(); resumes.Writer.TryComplete(); }`.
- **D2 — `CreateAsync` overloads lack `CancellationToken`.** Only the `Func<...,Task>` overload has one; `Action`, `Func<...,Task<TYield>>`, `Func<...,TYield>` overloads don't → runners can't plumb cancellation. **Fix:** add optional `CancellationToken cancellationToken = default` to those three overloads + `StartAsyncAction` + `StartAsyncFunc`, pass through to the `Coroutine` constructor. Source-compatible (optional trailing).
- **D3 — `RunAsync`/`RunScopedAsync` build a linked CTS but never pass or dispose it.** `CreateLinkedTokenSource(_cts.Token)` ≡ `_cts.Token`; the extra CTS only leaks. **Fix:** pass the scope token directly (`_cts.Token` / `scope.CancellationToken`) to `CreateAsync`; drop the unused CTS.
- **D4 — `RunAllAsync` sequential despite "concurrently" doc + per-body CTS leak.** **Fix:** materialize all `CreateAsync` tasks (`bodies.Select(...).ToList()`), pass `_cts.Token` to each, `await Task.WhenAll(...)`. Keeps first-yield return semantics (documented); children still not registered (pre-existing).
- **D5 — `RunWithTimeoutAsync`: timeout CTS never passed; leaks on success path (dispose only in catch).** **Fix:** pass `timeoutCts.Token` to `CreateAsync`; move `timeoutCts.Dispose()` into `finally`. With D1+D2 the timeout surfaces as a returned `Error(OperationCanceledException)` (body observes cancellation at its yield point) instead of a thrown OCE; keep the `catch (OperationCanceledException)` as safety net.
- **D6 — dead extension `CoroutineScopeExtensions.Launch`** (shadowed by instance `Launch`; never registers child). **Fix:** grep usages → remove.
- **D7 (optional stretch) — CS0693 ×6:** static `StartAsync*` re-declare `<TYield, TResume>`, shadowing the class type params. **Fix:** drop method-level type params (static methods of a generic class may use the class's). Separate refactor commit; skip if anything looks risky. CS8714/CS8625 stay out of scope.

**RED tests (commit first; hang-prone ones bounded with `Task.WhenAny` + delay so RED fails cleanly instead of hanging the suite):**

- `CoroutineTests.cs`: `CreateAsync_TaskBodyFault_BeforeFirstYield_ReturnsRealException`; `CreateAsync_ActionBodyFault_BeforeFirstYield_ReturnsRealException`; `CreateAsync_FuncBodyFault_ReturnsRealException` (bounded — currently hangs); `ResumeAsync_AfterCompletion_ReturnsError` (settles the reverted-dead-code question: expect already handled → green immediately).
- `CoroutineScopeTests.cs`: `RunAsync_CanceledScope_YieldsError` (`CancelAll` before `RunAsync` → expect `Error(OCE)`); `RunScopedAsync_CanceledScope_YieldsError`; `RunAllAsync_Bodies_RunConcurrently` (two 150 ms-delay bodies, assert < 250 ms — sequential would be ≥ 300 ms); `RunWithTimeoutAsync_ParkedBody_TimesOutWithCancelError` (bounded — currently hangs).

**Commit sequence (granular, one logical change each):**

1. `test: RED tests for defect cleanup` (tests only; expected failures recorded)
2. `fix: Coroutine.StartAsync* surface real body exceptions; StartAsyncFunc completes writers in finally` (D1)
3. `feat: CancellationToken overloads for Action and sync-body CreateAsync` (D2)
4. `fix: RunAsync/RunScopedAsync pass scope token to CreateAsync` (D3)
5. `fix: RunAllAsync starts bodies concurrently with one scope token` (D4)
6. `fix: RunWithTimeoutAsync passes timeout token and disposes in finally` (D5)
7. `refactor: remove dead CoroutineScopeExtensions.Launch` (D6)
8. optional `refactor: drop shadowed type parameters in Coroutine.Start* helpers` (D7)
9. `docs: CONTEXT.md session 5`

**Verification after each fix commit:** `dotnet build --verbosity minimal && dotnet test --verbosity minimal` → green; track warning count (target: CS0693 ×6 gone after D7; no new warnings; test projects stay warning-free).

## Delegation Failure & Main-Session Takeover (2026-12-29)

**Qwen3.5-9B-Q5_K_S delegation for todo 4 FAILED:** 224 API calls / ~99 min wall, terminated by context overflow. Child committed partial nursery (`5ad2e86`) + CONTEXT.md refresh (`e1c720b`) but left the tree dirty with half-baked fixes (3 pointless `catch (Exception) { throw; }` rethrows, 3 dead-code catches, dead `SignalCompletion` path — `ChannelClosedException` derives from `InvalidOperationException` and is caught first). **Reverted dirty diff via `git checkout`.** Do not re-dispatch todo 4 to the same model unchanged; context exhaustion is deterministic at ~200–224 calls on this task.

**Main session took over todo 4.** Remaining work enumerated below (see "Remaining Work Plan").

## Todo List

| # | Item | Status | Notes |
|---|------|--------|-------|
| 1 | `CancellationToken` plumbing through `YieldAsync` / `ResumeAsync` / pumps | ✔ done | commit `f0ba547` |
| 2 | `CompletionTask` passthrough on `IResumable` | ✔ done | commit `e219c06` |
| 3 | `Coenumerator<TYield>` (Unit resume) + `Coenumerator` (Unit,Unit) | ✔ done | `CoenumeratorTests.cs`, `GenericCoenumeratorTests.cs` |
| 4 | `CoroutineScope` nursery — Launch, CloseAsync (cancel + join), failure propagation | ✔ done | `d6d4d48` + `a18e956` + `57ca31d`; 12 scope tests green, no pragmas. Remaining scope defects live in Known Defects. |
| 5 | Supervisor variant (restart policies, backoff, max-restarts) | ☐ deferred | Follow-up to todo 4 |
| 6 | CONTEXT.md + ARCHITECTURE.md refresh | ☐ deferred | This session's update is provisional; todo 6 will finalize after nursery work lands |

## Known Defects (updated)

**Fixed in session 4 (`d6d4d48`):**
- `CoroutineScope.Launch` now links child CTS (`CreateLinkedTokenSource(_cts.Token, cancellationToken)`) → `CancelAll()` wakes parked children.
- `CoroutineScope.Launch` pumps: `while (Status is WaitingForActivation or WaitingToRun or Running) await ResumeAsync();` then `await CompletionTask` → multi-yield bodies run to completion; fault/cancel propagates.
- `CoroutineScope.Launch` attaches a fault observer (`ContinueWith`, OnlyOnFaulted) → child fault cancels scope `_cts`, siblings stop.
- `CoroutineScope.CloseAsync` cancels (`_cts.Cancel()`) before joining, swallows cancellation, rethrows the first real fault.

**Fixed earlier (`5ad2e86`):**
- `CoroutineScope.DisposeAsync` now calls `CloseAsync()` (was: not calling it).
- `CoroutineScope.Launch` now calls `ResumeAsync()` to unblock parked coroutines (was: leaving them stalled).

**Still outstanding:**
- `CoroutineScope.RunAsync` (L90-103) builds linked CTS at L96 but **never passes it** to `CreateAsync` → cancellation token unused. Same defect in `RunAllAsync` (L120), `RunScopedAsync` (L229), `RunWithTimeoutAsync` (timeout CTS not passed; also leaks on success path — dispose only in catch).
- `CoroutineScope.RunAllAsync` is **sequential** despite "concurrently" doc; no child list → nothing to join.
- `Coroutine.StartAsync` / `StartAsyncAction` / `StartAsyncFunc`: when body faults **before first yield**, `finally { TryComplete(); }` completes writers → `ReadAsync` throws `ChannelClosedException` → caught → returns generic `Error(InvalidOperationException("Coroutine completed without yielding"))` → **masks body's real exception**. Fix: in `ChannelClosedException` catch, check `co.task.IsFaulted` → unwrap and return actual exception.
- `Coroutine.ResumeAsync` after completion: `resumes.Writer.WriteAsync` throws `ChannelClosedException` (caught → Error); `yields.Reader.ReadAsync` on completed-and-drained channel throws `InvalidOperationException` (not caught → propagates). Child's uncommitted diff added `SignalCompletion` + `catch (InvalidOperationException)` but **reverted as dead code** — `ChannelClosedException` derives from `InvalidOperationException` and is caught first, so the new branch never fires.
- Dead extension method `CoroutineScopeExtensions.Launch` (L195-217): **shadowed by instance Launch** (extension methods only apply when no instance method exists) and **doesn't register child** in `_children`. Remove in refactor commit.

**Out of scope:** 24 pre-existing CS0693/CS8714 warnings in `Coroutine.cs`.

## CoroutineScope API Surface (as committed in `5ad2e86`)

```
CoroutineScope : IAsyncDisposable
  L13  public class CoroutineScope
  L22  CancellationToken CancellationToken => _cts.Token
  L27  IReadOnlyList<Task> Children => _children
  L32  static CoroutineScope Create()
  L40  Create(CancellationToken)
  L57  Task Launch<TYield, TResume>(Func<IYielder, TResume?, Task> body, TYield initialValue) where TYield : notnull where TResume : notnull
  L90  Task<Result<TYield>> RunAsync<TYield, TResume>(Func<IYielder, TResume?, Task> body, TResume? resumeValue)
  L108 Task<Result<TYield>[]> RunAllAsync<TYield, TResume>(...)
  L139 void CancelAll()
  L154 Task CloseAsync()
  L170 ValueTask DisposeAsync()
  
CoroutineScopeExtensions (static class, L183+)
  L195 Launch<TYield, TResume>(this CoroutineScope, ...)  // DEAD CODE — shadowed by instance Launch
  L222 RunScopedAsync<TYield, TResume>(...)
  L247 RunWithTimeoutAsync<TYield, TResume>(...)
```

**Launch current behavior (L57-85):** Creates linked CTS from caller token (but doesn't link to `_cts`), calls `CreateAsync(body, initialValue, childCts.Token)`, reads first yield, calls `ResumeAsync()` once, returns `childTask` (registered in `_children`). **Single-resume limitation:** multi-yield bodies stall at second `YieldAsync` until `CloseAsync` cancels them.

**CloseAsync current behavior (L154-165):** `if (_disposed) return; _disposed = true; if (_children.Count > 0) await Task.WhenAll(_children); _children.Clear();` — **no cancel step** → parked children hang.

**DisposeAsync (L170-177):** Calls `CloseAsync()` (fixed in `5ad2e86`).

## Remaining Work Plan (main session, TDD)

**Status (session 4):** Scope-side Steps 1–3 executed (commits `d6d4d48`, `a18e956`, `57ca31d`) — 12 nursery tests green, no pragmas. NOT done: Coroutine.cs StartAsync masking fix, runner CTS plumbing, dead-extension removal, ARCHITECTURE.md.

**Step 1: RED tests** (CoroutineScopeTests.cs + CoroutineTests.cs)
- `Launch_ChildRunsToCompletion_SingleYield` — body yields once, returns → child task completes.
- `Launch_ChildRunsToCompletion_MultiYield` — body yields twice, returns → pump drives both resumes → child completes.
- `Launch_RegistersChildInChildren` — `scope.Children.Count == 1` after Launch.
- `CancelAll_CancelsParkedChild` — Launch body that parks at second yield, call `CancelAll()`, child task cancels (CTS linking).
- `CloseAsync_CancelsRunningChild_AndJoins` — Launch multi-yield body, `CloseAsync()` → child cancels (parked at yield), CloseAsync completes.
- `CloseAsync_SecondCallIsNoOp` — second `CloseAsync()` returns immediately.
- `ChildFault_CancelsScope_SiblingsStop` — Launch two children, one faults, other observes cancellation via linked CTS.
- `CloseAsync_RethrowsFirstFault` — faulted child → `CloseAsync()` throws child's exception.
- `DisposeAsync_CallsCloseAsync` — `DisposeAsync()` triggers `CloseAsync()` (child completes or cancels).
- `StartAsync_BodyFaultBeforeFirstYield_ReturnsRealException` — body throws before yielding → `CreateAsync` returns `(co, Error(actualException))` and `co.CompletionTask` faults with actual exception (not generic "completed without yielding").

**Step 2: GREEN implementation** (Coroutine.cs + CoroutineScope.cs)
- **Coroutine.cs:** `StartAsync` / `StartAsyncAction` / `StartAsyncFunc` — in `ChannelClosedException` catch, check `co.task.IsFaulted` → unwrap `AggregateException.InnerException` (no null-forgiveness operator) → return actual exception.
- **CoroutineScope.cs:**
  - **Instance Launch (L57-85):** Link child CTS = `CreateLinkedTokenSource(_cts.Token, cancellationToken)`, pass `childCts.Token` to `CreateAsync`. Add **pump loop**: after first resume, loop `while (co.Status is Running or WaitingForActivation or WaitingToRun) { await co.ResumeAsync(); }`, then `await co.CompletionTask` to propagate fault/cancel. Attach fault observer: `childTask.ContinueWith(t => { if (t.IsFaulted) _cts.Cancel(); }, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default)`.
  - **CloseAsync (L154-165):** `_cts.Cancel()` first, then `Task.WhenAll(children)` in try-catch (swallow `TaskCanceledException`), inspect each child's `IsFaulted` → rethrow first real fault.
  - **Remove dead extension Launch (L195-217)** in refactor commit.
  - **RunAsync / RunAllAsync / RunScopedAsync / RunWithTimeoutAsync:** Pass linked CTS token to `CreateAsync` token overload, dispose CTS in `finally` (RunWithTimeoutAsync leaks on success path currently).

**Step 3: Granular commits** (one logical change per commit, build+test after each)
1. `test: add RED tests for nursery completion and fault propagation` (tests only, some fail).
2. `fix: unwrap body exception when coroutine faults before first yield` (Coroutine.cs fix + test passes).
3. `feat: Launch links child CTS to scope and pumps coroutine to completion` (CoroutineScope.cs Launch fix + tests pass).
4. `fix: CloseAsync cancels children before joining and propagates first fault` (CloseAsync fix + tests pass).
5. `refactor: remove shadowed extension Launch` (dead code removal, no tests).
6. `fix: plumb linked CTS token in scope runners and dispose it` (RunAsync/RunAllAsync/RunScopedAsync/RunWithTimeoutAsync fix).

**Step 4: CONTEXT.md + ARCHITECTURE.md refresh** (todo 6, deferred to next session or after all commits land)
- Mark todo 4 ✔ complete.
- Update "Known Defects" (remove fixed items, keep remaining).
- Update API surface (new Launch/CloseAsync behavior).
- Add git history: commits from this session.
- ARCHITECTURE.md: fix `Result<T>.Success` → `Ok<T>` / `Result<T>.Error(...)`.

## Design Decisions (locked)

- **Ping-pong (bidirectional yield/resume handshake) is sacred** — structure on top, never a replacement. LOCKED by user (2026-12-29).
- **CloseAsync = cancel + join** (user-approved design, CONTEXT.md L25): `_cts.Cancel()` → `await Task.WhenAll(children)` → clear. Cancel-first ensures parked children wake via cancellation instead of hanging forever.
- **Launch Auto pump** (default resume policy): loop `ResumeAsync()` with default value while body Status is running, then `await CompletionTask` to propagate fault/cancel. Callback/Channel policies deferred to follow-up.
- **Failure propagation:** child fault cancels scope's `_cts` (via `ContinueWith` observer), so siblings observe cancellation; `CloseAsync` rethrows first real fault (inspects each child's `IsFaulted`).
- **No null-forgiveness operator (`!`):** handle nulls with guards or type design (user rule).
- **Tests must build cleanly with no warnings, and NO PRAGMAS (user rule):** xUnit1051 is satisfied by passing `TestContext.Current.CancellationToken` at call sites — never suppress with `#pragma warning disable`.

## Test Coverage (current: 29 tests, all passing)

- `CoenumeratorTests.cs`: 6 tests (sync coenumerator lifecycle, yield/resume, cancellation).
- `CoroutineTests.cs`: 9 tests (async coroutine lifecycle, fault propagation, cancellation, edge cases) — xUnit1051-clean without pragma.
- `GenericCoenumeratorTests.cs`: 2 tests (generic yield/resume types).
- `CoroutineScopeTests.cs`: 12 tests — 3 runner tests + 9 nursery tests (Launch registration, single+multi-yield completion, CancelAll wakes parked child at next yield, CloseAsync cancels+joins, second CloseAsync no-op, fault cancels siblings, CloseAsync rethrows first fault, DisposeAsync → CloseAsync).

## Runner Quirks (unchanged)

- No `--filter` flag (xUnit v3 runner doesn't support it).
- Rebuild before `--no-build` (test runner sometimes uses stale assemblies).
- Funcky `Result<T>` via `Ok<T>` (no `.Success` property).
- `execute_code` cells capped at 300s → use `terminal` with timeout ≥120s for long test runs.
- Standard workflow: `dotnet build --verbosity minimal && dotnet test --verbosity minimal` (user rule).
- CS4014 trap: `Assert.Single(taskCollection)` RETURNS the element (a `Task`) — discarding it as an expression statement triggers CS4014. Capture it: `var only = Assert.Single(scope.Children); Assert.Same(child, only);`

## Git History (newest first)

- `57ca31d` — test: drop xUnit1051 pragma; pass TestContext tokens at CreateAsync sites (session 4)
- `a18e956` — test: rework CoroutineScope cancellation tests; thread xUnit v3 test tokens (session 4)
- `d6d4d48` — fix: CoroutineScope pumps children by status and links child CTS to scope (session 4)
- `e1c720b` — docs: update CONTEXT.md with todo 4 partial completion (child's commit, provisional)
- `5ad2e86` — fix: CoroutineScope.Launch always calls ResumeAsync to unblock parked coroutines (child's commit, partial nursery API)
- `46f6226` — docs: CONTEXT.md update (session 2)
- `e219c06` — feat: CompletionTask passthrough on IResumable (todo 2)
- `f0ba547` — feat: CancellationToken plumbing through YieldAsync/ResumeAsync/pumps (todo 1)
- `d7ce5d1` — docs: CONTEXT.md update (session 1)
- `85ce5f7` — feat: CoroutineScope initial scaffold
- `613147a` — feat: Coroutine async implementation
- `8d7fbcb` — feat: Coenumerator sync implementation
- `14ce4c0` — feat: Core abstractions (IYielder, IResumable, IStartable)

**Session 4 commits:** `d6d4d48` · `a18e956` · `57ca31d` · this doc commit. Tree clean.

---

**Next:** todo 5 (supervisor variant: restart policies, backoff, max-restarts) or remaining-defect cleanup (StartAsync fault masking, runner CTS plumbing, dead-extension `Launch` removal). Todo 6 (ARCHITECTURE.md refresh) still deferred. Do not re-dispatch todo 4 to Qwen3.5-9B-Q5_K_S unchanged.