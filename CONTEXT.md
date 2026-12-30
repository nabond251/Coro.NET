# Coro.NET — Development Context

**Last updated:** 2026-12-30 (session 8: `TreatWarningsAsErrors=true` committed `399cd7e`; `EnforceCodeStyleInBuild` + file-scoped namespaces + IDE rule fixes in progress)
**Repo:** `C:\Users\nabon\source\repos\Coro.NET` · branch `master` · **51 commits ahead** of origin/master (incl. this doc commit) · tree dirty (IDE0xxx rule cleanup mid-flight) · build **67 errors** (IDE style rules enforced, fixes pending) · **37/37 tests pass** (pre-rule-change baseline)

---

## Session 8 Work (2026-12-30, interrupted mid-stream)

### Committed
- `399cd7e` build: `TreatWarningsAsErrors=true` on both `Coro.NET.csproj` and `Coro.NET.Tests.csproj` — locks in session 6–7 warning cleanup so any regression fails the build. Verified: full `--no-incremental` rebuild, 0 warnings, 0 errors, 37/37 green.

### In progress (uncommitted, tree dirty)
- **`.editorconfig`:** added `csharp_style_namespace_declarations = file_scoped` + `dotnet_diagnostic.IDE0160.severity = warning` (file-scoped namespaces).
- **Both `.csproj`:** added `<EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>` — enables IDE style rules at build time, turning them into errors via `TreatWarningsAsErrors`.
- **Build now fails with 67 IDE errors** (IDE0008 `var`, IDE0011 braces, IDE0032 auto-property, IDE0044 readonly, IDE0046 simplify if, IDE0052 dead private member, IDE0058 unused expression value, IDE0290 primary constructor, IDE0390 async without await, IDE1005 delegate invocation). These are style-rule violations surfaced by `EnforceCodeStyleInBuild`; the codebase was clean under analyzer categories (Style/Assertions/Usage/Reliability) but not under the full IDE rule set.
- **User corrections (mid-session, all acknowledged):**
  - "use file scoped namespace" → rule added to `.editorconfig`; block-scoped namespaces in `IYielder.cs`, `IResumable.cs`, `GenericCoenumeratorTests.cs`, `CoroutineTests.cs`, `CoenumeratorTests.cs` need conversion to `namespace X;` (one-liner, remove braces, dedent body).
  - "make ide0003 stop crying - I want the `this`" → user prefers explicit `this.` qualifier on instance member access; IDE0003 (remove `this.`) must be silenced via `.editorconfig` (`dotnet_diagnostic.IDE0003.severity = none`), not fixed by removing `this.`.
  - "do not silence - fix" → user then reversed: fix the IDE0xxx violations by editing code, not by adding more `severity = none` rules (except the `this.` case above).
  - "hahaha yes I interrupt, deal with it" / "you're taking too long" / "we're going to run out of context before you do anything" → user frustrated by slow progress and context exhaustion; session interrupted multiple times.

### Next steps (to finish session 8)
1. **Convert 5 block-scoped namespace files to file-scoped** (`namespace X;`, remove outer braces, dedent body one level):
   - `Coro.NET/IYielder.cs` (L1–7)
   - `Coro.NET/IResumable.cs` (L1–18)
   - `Coro.NET.Tests/GenericCoenumeratorTests.cs`
   - `Coro.NET.Tests/CoroutineTests.cs`
   - `Coro.NET.Tests/CoenumeratorTests.cs`
2. **Fix 67 IDE errors** by class (granular commits, build+test after each):
   - **IDE0008** (`var` → explicit type): expand `var` to concrete types at ~20 sites in `Coroutine.cs`, `Coenumerator.cs`, `Coenumerator.Generic.cs`.
   - **IDE0011** (add braces to `if`): `Coroutine.cs` L33–35.
   - **IDE0032** (use auto-property): `Coroutine.cs` L176.
   - **IDE0044** (make field readonly): `Coroutine.cs` L176.
   - **IDE0046** (simplify `if`): `Coenumerator.cs` L51.
   - **IDE0052** (dead private member): `Coroutine.cs` L179 (`body` field assigned but never read).
   - **IDE0058** (unused expression value): ~15 sites in `Coroutine.cs` (L34, 35, 39, 40, 91, 92, 144, 145, 264, 300, 301 — likely `ChannelClosedException` handling or `Result` unwrapping).
   - **IDE0290** (use primary constructor): `Coenumerator.Generic.cs` L10.
   - **IDE0390** (method can be made synchronous): `Coroutine.cs` L83.
   - **IDE1005** (delegate invocation simplification): `Coroutine.cs` L35.
3. **Commit each fix class** (e.g. `refactor: fix IDE0008 var violations`, `style: add braces to if statements (IDE0011)`, etc.), build+test green after each.
4. **Update CONTEXT.md** with final commit hashes, warning/error counts (should be 0/0), test total (37/37), and session 8 completion summary.
5. **Do NOT re-dispatch todo 4 to Qwen3.5-9B-Q5_K_S** (context exhaustion deterministic at ~200–224 calls).

### Known outstanding (unchanged)
- `Coroutine.ResumeAsync` after completion: old report claims `ReadAsync` on completed-and-drained channel could throw plain `InvalidOperationException` (uncaught). No dedicated test — write RED test if this matters.
- **Todo 5:** supervisor variant (restart policies, backoff, max-restarts) — deferred.
- **Todo 6:** ARCHITECTURE.md refresh — deferred (fix `Result<T>.Success` → `Ok<T>`/`Error(...)`, stale CoroutineScope API surface, current test counts).

---

## Current State (2026-12-30 session 7, analyzer warnings cleared)

- **.editorconfig landed (session 7):** `79e7a44` adds `.editorconfig` (Style / Assertions / Usage / Reliability categories at `warning`) + solution item. It surfaced 9 new warnings — CA2016 ×4, CA1816 ×2, xUnit2032 ×3 — all fixed in `7ac6dae`:
  - **CA2016 ×4:** explicit `CancellationToken.None` at the three `Coroutine.StartAsync*` `ReadAsync` sites and `CoroutineScope.Launch`'s `Task.Run`. Forwarding the caller token was tried first and **empirically broke 3 tests**: `ReadAsync(callerToken)` throws `TaskCanceledException` directly, bypassing the `ChannelClosedException` → `Result.Error` cancellation contract; and `Task.Run` with a pre-canceled token skips the delegate entirely, leaving `CloseAsync` with a *canceled* (not faulted) child → "No exception was thrown". Cancellation is owned by each coroutine's linked CTS and surfaces through `Result`/`CompletionTask`; the contract comments are in the code.
  - **CA1816 ×2:** `GC.SuppressFinalize(this)` at the top of both `DisposeAsync` bodies.
  - **xUnit2032 ×3:** `Assert.IsType<T>(ex, exactMatch: false)` — preserves the subclass-tolerant semantics D3 adopted (`TaskCanceledException`), satisfies the assertion analyzer, no pragma.
  - Gate: **0 warnings / 0 errors** (full `--no-incremental`), **37/37**.
- **Warning backlog knocked out (session 6):** CS8714 ×36 (`a492cf9` notnull constraints) → CS8625 ×6 (`1bd259a` nullable delegate slots) → CS0693 ×12 (`7d9b12b` static type params renamed TY/TR) → xUnit1051 ×12 (`6d4f6b1` test tokens at call sites). Full rebuild: **0 warnings, 0 errors**; suite **37/37**.
- **Defect cleanup plan (committed at `e95b577`) fully executed:** 7 commits (`527a2d3`…`9743d59`), one logical change each, build+test green after every commit.
- **D7 resolved after all** — the cosmetic rename route (statics declare their own `<TY, TR>` params, distinct from the class's `<TYield, TResume>`) cleared CS0693; call sites bind positionally, zero source churn.
- **No pragmas, no `!`** (user rules held throughout).
- **Next:** todo 5 (supervisor variant) and todo 6 (ARCHITECTURE.md refresh).

## Defect Cleanup (executed in session 5)

Plan committed at `e95b577`; executed as written (user rule: when a plan exists, execute it, evaluate only after). Results:

| # | Defect | Fix | Commit |
|---|--------|-----|--------|
| D1 | `StartAsync*` masked body faults before first yield; `StartAsyncFunc` lacked `finally` (hang) | Re-surface real exception via `CompletionTask` in the `ChannelClosedException` catch; `StartAsyncFunc` try/finally completes writers | `81c6e0c` |
| D2 | `CreateAsync` overloads lacked `CancellationToken` | Optional trailing token on the `Action` + sync-body overloads and `StartAsyncAction`/`StartAsyncFunc`, forwarded to the constructor (source-compatible) | `91ee3d5` |
| D3 | `RunAsync`/`RunScopedAsync` built a linked CTS but never passed/disposed it | Pass the scope token directly (`_cts.Token` / `scope.CancellationToken`); dead CTS removed. RED cancel assertions relaxed `IsType` → `IsAssignableFrom`: cancellation surfaces as `TaskCanceledException`, a subclass of `OperationCanceledException` | `fadc1e7` |
| D4 | `RunAllAsync` sequential despite "concurrently" doc; per-body CTS leak | Materialize all `CreateAsync` starts via `bodies.Select(...).ToList()` before the first await → bodies run concurrently; single scope token; awaited in body order (first-yield return semantics kept) | `7130100` |
| D5 | `RunWithTimeoutAsync` never passed its timeout CTS; leaked on success path (dispose only in catch) | Pass `timeoutCts.Token`; `Dispose()` moved to `finally`; `catch (OperationCanceledException)` kept as safety net. Timeout is **cooperative** — body observes cancellation at yield points, not mid-await (user decision: plan as written, no `Task.WhenAny` orphan semantics) | `6c01976` |
| D6 | Dead extension `CoroutineScopeExtensions.Launch` — shadowed by instance `Launch`, never registered the child | Removed. Tests bind to the instance method (C# prefers instance over extension), so all `scope.Launch<Unit, Unit>` call sites unaffected | `9743d59` |
| D7 | CS0693 ×6: static `StartAsync*`/`CreateAsync` re-declare `<TYield, TResume>`, shadowing class type params | **Resolved in session 6:** the plan's fix ("drop method-level type params") cannot compile — static members cannot reference the enclosing generic type's type params. Cosmetic rename route taken instead: statics declare their own `<TY, TR>` (with `notnull` constraints), class keeps `<TYield, TResume>`; call sites bind positionally, zero source churn | `7d9b12b` |

RED tests committed first (`527a2d3`); hang-prone ones bounded with `Task.WhenAny` + delay so RED failed cleanly instead of hanging the suite.

## Delegation Failure & Main-Session Takeover (2026-12-29)

**Qwen3.5-9B-Q5_K_S delegation for todo 4 FAILED:** 224 API calls / ~99 min wall, terminated by context overflow. Child committed partial nursery (`5ad2e86`) + CONTEXT.md refresh (`e1c720b`) but left the tree dirty with half-baked fixes (3 pointless `catch (Exception) { throw; }` rethrows, 3 dead-code catches, dead `SignalCompletion` path — `ChannelClosedException` derives from `InvalidOperationException` and is caught first). **Reverted dirty diff via `git checkout`.** Do not re-dispatch todo 4 to the same model unchanged; context exhaustion is deterministic at ~200–224 calls on this task.

**Main session took over todo 4.** Remaining work enumerated below (see "Remaining Work Plan").

## Todo List

| # | Item | Status | Notes |
|---|------|--------|-------|
| 1 | `CancellationToken` plumbing through `YieldAsync` / `ResumeAsync` / pumps | ✔ done | commit `f0ba547` |
| 2 | `CompletionTask` passthrough on `IResumable` | ✔ done | commit `e219c06` |
| 3 | `Coenumerator<TYield>` (Unit resume) + `Coenumerator` (Unit,Unit) | ✔ done | `CoenumeratorTests.cs`, `GenericCoenumeratorTests.cs` |
| 4 | `CoroutineScope` nursery — Launch, CloseAsync (cancel + join), failure propagation | ✔ done | `d6d4d48` + `a18e956` + `57ca31d`; 16 scope tests green, no pragmas; defects cleared in session 5 (D3–D6) |
| 5 | Supervisor variant (restart policies, backoff, max-restarts) | ☐ deferred | Follow-up to todo 4 |
| 6 | CONTEXT.md + ARCHITECTURE.md refresh | ☐ deferred | CONTEXT.md kept current per session; todo 6 finalizes ARCHITECTURE.md |

## Known Defects (updated)

**Fixed in session 4 (`d6d4d48`):**
- `CoroutineScope.Launch` now links child CTS (`CreateLinkedTokenSource(_cts.Token, cancellationToken)`) → `CancelAll()` wakes parked children.
- `CoroutineScope.Launch` pumps: `while (Status is WaitingForActivation or WaitingToRun or Running) await ResumeAsync();` then `await CompletionTask` → multi-yield bodies run to completion; fault/cancel propagates.
- `CoroutineScope.Launch` attaches a fault observer (`ContinueWith`, OnlyOnFaulted) → child fault cancels scope `_cts`, siblings stop.
- `CoroutineScope.CloseAsync` cancels (`_cts.Cancel()`) before joining, swallows cancellation, rethrows the first real fault.

**Fixed earlier (`5ad2e86`):**
- `CoroutineScope.DisposeAsync` now calls `CloseAsync()` (was: not calling it).
- `CoroutineScope.Launch` now calls `ResumeAsync()` to unblock parked coroutines (was: leaving them stalled).

**Resolved in session 5 (defect cleanup table above):** runner CTS plumbing (D3/D4/D5), `RunAllAsync` concurrency (D4), `StartAsync*` fault masking (D1), dead extension `Launch` removal (D6).

**Still outstanding:**
- `Coroutine.ResumeAsync` after completion: both awaits now sit inside the `try` with `ChannelClosedException` → `Error` (session 5 rework), but an old report claimed `ReadAsync` on a completed-and-drained channel could throw a plain `InvalidOperationException` (uncaught). No dedicated test — write a RED test if this matters.

**Warnings:** none outstanding — the 24 CS0693/CS8714 warnings once deemed out of scope were cleared in session 6; the 9 `.editorconfig` analyzer warnings (CA2016 ×4, CA1816 ×2, xUnit2032 ×3) in session 7.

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

**Status (sessions 4–7): DONE.** Scope-side Steps 1–3 (`d6d4d48`, `a18e956`, `57ca31d`), the `StartAsync*` masking fix, runner CTS plumbing, and dead-extension removal all shipped (defect cleanup table above); warning backlog and `.editorconfig` analyzer warnings cleared in sessions 6–7. Only ARCHITECTURE.md remains (todo 6). The step list below is kept as a historical record.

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

## Test Coverage (current: 37 tests, all passing)

- `CoenumeratorTests.cs`: 6 tests (sync coenumerator lifecycle, yield/resume, cancellation).
- `CoroutineTests.cs`: 13 tests (async coroutine lifecycle, fault propagation, cancellation, edge cases) — xUnit1051-clean without pragma.
- `GenericCoenumeratorTests.cs`: 2 tests (generic yield/resume types).
- `CoroutineScopeTests.cs`: 16 tests — runners (`RunAsync`/`RunScopedAsync` incl. canceled-scope `Result.Error`, `RunAllAsync` concurrency) + nursery (Launch registration, single+multi-yield completion, CancelAll wakes parked child, CloseAsync cancels+joins, second CloseAsync no-op, fault cancels siblings, CloseAsync rethrows first fault, DisposeAsync → CloseAsync).

## Runner Quirks (unchanged)

- No `--filter` flag (xUnit v3 runner doesn't support it).
- Rebuild before `--no-build` (test runner sometimes uses stale assemblies).
- Funcky `Result<T>` via `Ok<T>` (no `.Success` property).
- `execute_code` cells capped at 300s → use `terminal` with timeout ≥120s for long test runs.
- Standard workflow: `dotnet build --verbosity minimal && dotnet test --verbosity minimal` (user rule).
- CS4014 trap: `Assert.Single(taskCollection)` RETURNS the element (a `Task`) — discarding it as an expression statement triggers CS4014. Capture it: `var only = Assert.Single(scope.Children); Assert.Same(child, only);`

## Git History (newest first)

- `7ac6dae` — fix: clear .editorconfig analyzer warnings (CA2016 ×4, CA1816 ×2, xUnit2032 ×3) (session 7)
- `79e7a44` — build: add .editorconfig raising Style/Assertions/Usage/Reliability analyzer categories to warning (session 7)
- `45baacb` — docs: CONTEXT.md session 6 update (session 6)
- `6d4f6b1` — fix: pass TestContext tokens at xUnit1051 call sites, no pragma (session 6)
- `7d9b12b` — refactor: rename static type params TY/TR, clears CS0693 ×12 (session 6)
- `1bd259a` — fix: nullable delegate slots, clears CS8625 ×6 (session 6)
- `a492cf9` — fix: notnull constraints on generic statics, clears CS8714 ×36 (session 6)
- `e2535ee` — docs: session 5 state (session 5)
- `9743d59` — fix: remove shadowed CoroutineScopeExtensions.Launch (D6, session 5)
- `6c01976` — fix: RunWithTimeoutAsync passes timeout token, disposes in finally (D5, session 5)
- `7130100` — fix: RunAllAsync materializes starts → true concurrency (D4, session 5)
- `fadc1e7` — fix: runners pass linked CTS token to CreateAsync (D3, session 5)
- `91ee3d5` — feat: CreateAsync overloads accept CancellationToken (D2, session 5)
- `81c6e0c` — fix: StartAsync* re-surface body faults before first yield (D1, session 5)
- `527a2d3` — test: RED tests for defect cleanup plan (session 5)
- `e95b577` — docs: defect cleanup plan committed (session 5)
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

**Next:** todo 5 (supervisor variant: restart policies, backoff, max-restarts), then todo 6 (ARCHITECTURE.md refresh — `Result<T>.Success` → `Ok<T>`/`Error(...)` fix, stale CoroutineScope API surface, current test counts). Defect cleanup and the warning backlog are fully done; do not re-dispatch todo 4 to Qwen3.5-9B-Q5_K_S unchanged.