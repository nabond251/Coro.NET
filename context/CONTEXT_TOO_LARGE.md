# Coro.NET — Development Context

**Last updated:** 2026-12-30 (session 9: SonarQube/analyzer cleanup wave complete, Coenumerator removed `539bcad`, sync-fault leak fixed `9f3df8d`)
**Repo:** `C:\Users\nabon\source\repos\Coro.NET` · branch `master` · **77 commits ahead** of origin/master (incl. this doc commit) · tree clean · build **0 warnings / 0 errors** · **29/29 tests pass**

---

## Session 9 Work (2026-12-30) — analyzer/Sonar wave done, Coenumerator gone, sync-fault leak fixed ✅

Session 8's interrupted style work was completed here: the build went from 67 IDE errors to 0/0, and the suite went from 37 (mixed sync/async) to **29 (async-only), all green**.

### Major changes
- **Coenumerator removed (`539bcad`):** the sync implementation (`Coenumerator.cs`, `Coenumerator.Generic.cs`) and its tests (`CoenumeratorTests.cs`, `GenericCoenumeratorTests.cs`) are deleted. The library is **Coroutine (async) only**: `Coroutine.cs`, `Coroutine{TYield,TResume}.cs`, `CoroutineScope.cs`, `CoroutineScopeExtensions.cs`, `IYielder.cs`, `IResumable.cs`, `Program.cs`.
- **Style/IDE wave completed (`a219547`…`8dde76a`):** stock `.editorconfig`, additional analyzers, naming rules at warning, `EnforceCodeStyleInBuild=true` + `TreatWarningsAsErrors=true` — the 67 IDE errors session 8 left behind are cleared; full rebuild **0 warnings / 0 errors**.
- **Public API documented (`ecd9eb7`, `abbfcd9`, `0dc7ab5`):** XML doc comments on every public member (clears SA16xx, CS1591); test project generates XML docs too.
- **CoroutineScope refactor (`cd57eda`):** child CTS disposed via always-run `ContinueWith`; `CancelAll` → `CancelAllAsync` (awaits `CancelAsync`); `CloseAsync` cancels before joining and rethrows the first real fault unwrapped; extensions live in `CoroutineScopeExtensions` (`RunScopedAsync`, `RunWithTimeoutAsync` — timeout CTS disposed in `finally`).
- **SonarQube cleanup wave:** S8949 explicit tokens at channel I/O (`8de3774`), S2486/S108 documented defensive catches (`7d6e30c`), SA1638/SA1202 header+ordering (`385c58f`), CS0121/CS8130/CS8183 `CreateAsync` body-overload disambiguation via `Action` cast (`c83c968`), S1481 unused locals ×8 (`ec7f45e`), SA1116/SA1117 ×10 (`cdef9a7`), S2699 ×3 (`49b62f3` — meaningful assertions added to tests that had none).
- **User commits interleaved:** `a219547`, `3359763`, `a676e86`, `5be34d2`, `d3adab8`.

### Sync-fault leak fixed (`9f3df8d`) — real bug, found when the blocked suite finally ran
- **Symptom:** `CompletionTaskFaultsWhenBodyThrows` and `CreateAsyncActionBodyFaultBeforeFirstYieldReturnsRealException` failed with `InvalidOperationException: boom` escaping `Coroutine.CreateAsync` itself.
- **Root cause:** `StartAsyncAction`'s body wrapper was a **synchronous** lambda. A throwing `Action` body punched through `try/finally` (no catch) and the constructor (`CompletionTask = body(...)`), faulting the `CreateAsync` task. The other wrappers (`StartAsync`, `StartAsyncFunc`) are `async`, so sync throws were captured into their tasks automatically.
- **Why it hid:** those tests were added while the S2699 build block was in place — `dotnet test` hadn't run since. Clearing S2699 (`49b62f3`) unblocked the suite and exposed the leak immediately.
- **Fix:** the wrapper now catches and returns `Task.FromException(ex)` — the fault lands on `CompletionTask`, `finally` still closes both channels, and `StartAsyncAction`'s channel-closed path converts it to `Result.Error(ex)`. Non-throwing path unchanged (body still runs synchronously during construction; `Greets` still asserts this).
- **Gate:** build 0/0, **29/29 green**.

### Final-gate flake fixed (`2d2dd69`)
- `CancelTokenWakesParkedCoroutine` flaked once in the final gate: the body's catch signals `observedCancellation` *before* the rethrow propagates through the wrapper to `CompletionTask`, so the test sometimes read `co.Status` one scheduling hop early (`WaitingForActivation` instead of `Canceled`). The test now waits for the `CompletionTask` transition (bounded `WhenAny` + `Assert.Same`) before asserting the status. Library behavior was correct; the assertion was premature. Six consecutive full-suite runs green after the fix.

## Session 8 Work (2026-12-30, interrupted mid-stream)

> **Status (session 9): completed.** Namespaces converted, IDE errors cleared (build 0/0), Coenumerator removed (`539bcad`). The "Next steps" list below is kept as a historical record.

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
| 3 | `Coenumerator<TYield>` (Unit resume) + `Coenumerator` (Unit,Unit) | ✗ removed | sync implementation deleted session 9 (`539bcad`); library is async-only |
| 4 | `CoroutineScope` nursery — Launch, CloseAsync (cancel + join), failure propagation | ✔ done | `d6d4d48` + `a18e956` + `57ca31d`; defects cleared session 5 (D3–D6); refactor + child-CTS disposal session 9 (`cd57eda`) |
| 5 | Supervisor variant (restart policies, backoff, max-restarts) | ☐ deferred | Follow-up to todo 4 |
| 6 | CONTEXT.md + ARCHITECTURE.md refresh | ◐ partial | CONTEXT.md current (this commit); ARCHITECTURE.md still deferred |

## Known Defects (updated)

**Fixed in session 9 (`9f3df8d`):**
- **Sync-fault leak:** `StartAsyncAction`'s synchronous body wrapper let a throwing `Action` body escape `CreateAsync` (faulting the factory task instead of `CompletionTask`). Wrapper now catches → `Task.FromException`; fault lands on `CompletionTask`/`Result.Error` contract. See session 9 section.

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

**Warnings:** none outstanding — build is **0 warnings / 0 errors** including IDE style rules (`EnforceCodeStyleInBuild` + `TreatWarningsAsErrors`), session 9.

## CoroutineScope API Surface (verified against code, session 9)

```
CoroutineScope : IAsyncDisposable                    (CoroutineScope.cs)
  CancellationToken CancellationToken => this.cts.Token
  IReadOnlyList<Task> Children
  static CoroutineScope Create()
  static CoroutineScope Create(CancellationToken cancellationToken)   // linked CTS
  Task Launch<TYield, TResume>(
      Func<IYielder<TYield, TResume>, TResume?, Task<TYield>> body,
      TResume? resumeValue = default,
      CancellationToken cancellationToken = default)
      where TYield : notnull where TResume : notnull
  Task<Result<TYield>> RunAsync<TYield, TResume>(body, TResume? resumeValue = default)
  Task<Result<List<Result<TYield>>>> RunAllAsync<TYield, TResume>(IEnumerable<...> bodies, TResume? resumeValue = default)
  Task CancelAllAsync()                              // awaits this.cts.CancelAsync()
  Task CloseAsync()                                 // cancel → join → rethrow first real fault (unwrapped)
  ValueTask DisposeAsync()                          // CloseAsync + cts.Dispose

CoroutineScopeExtensions                            (CoroutineScopeExtensions.cs)
  RunScopedAsync<TYield, TResume>(this CoroutineScope, body, TResume? resumeValue = default)
  RunWithTimeoutAsync<TYield, TResume>(this CoroutineScope, body, TimeSpan timeout, TResume? resumeValue = default)
      // cooperative timeout: body observes cancellation at yield points, not mid-await;
      // timeout CTS disposed in finally; OperationCanceledException → Result.Error
```

**Launch behavior:** links child CTS to scope CTS (+ optional caller token); `Task.Run` pump: `CreateAsync` → `while (Status is WaitingForActivation or WaitingToRun or Running) await ResumeAsync()` → `await CompletionTask`. Always-run `ContinueWith`: child fault cancels scope CTS (siblings stop); child CTS always disposed.

**CloseAsync behavior:** `disposed` guard → `CancelAsync()` → `Task.WhenAll(children)` (exception swallowed) → rethrow first faulted child's inner exception **unwrapped** → clear registry. Second call is a no-op.

## Remaining Work Plan (main session, TDD)

**Status (sessions 4–7): DONE.** Scope-side Steps 1–3 (`d6d4d48`, `a18e956`, `57ca31d`), the `StartAsync*` masking fix, runner CTS plumbing, and dead-extension removal all shipped (defect cleanup table above); warning backlog and `.editorconfig` analyzer warnings cleared in sessions 6–7; IDE/style wave and Coenumerator removal in session 9. Only ARCHITECTURE.md remains (todo 6). The step list below is kept as a historical record.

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
- **CloseAsync = cancel + join** (user-approved design): `_cts.CancelAsync()` → `await Task.WhenAll(children)` → clear. Cancel-first ensures parked children wake via cancellation instead of hanging forever.
- **Launch Auto pump** (default resume policy): loop `ResumeAsync()` with default value while body Status is running, then `await CompletionTask` to propagate fault/cancel. Callback/Channel policies deferred to follow-up.
- **Failure propagation:** child fault cancels scope's `_cts` (via always-run `ContinueWith` observer), so siblings observe cancellation; `CloseAsync` rethrows first real fault (inspects each child's `IsFaulted`, unwrapped).
- **Sync body faults are contained (session 9, `9f3df8d`):** `StartAsyncAction`'s wrapper catches synchronous throws and returns `Task.FromException` — body faults land on `CompletionTask`/`Result`, never escape `CreateAsync`. The async wrappers (`StartAsync`, `StartAsyncFunc`) get this for free.
- **No null-forgiveness operator (`!`):** handle nulls with guards or type design (user rule).
- **Tests must build cleanly with no warnings, and NO PRAGMAS (user rule):** xUnit1051 is satisfied by passing `TestContext.Current.CancellationToken` at call sites — never suppress with `#pragma warning disable`.

## Test Coverage (current: 29 tests, all passing — async only)

- `CoroutineTests.cs` (13): Greets, Counts, FirstResumePassesArgs, ResumeReturnsYieldedValue, YieldReturnsResumeArgs, ResumeGetsFinalReturn, CancelTokenWakesParkedCoroutine, CompletionTaskCompletesWhenBodyFinishes, CompletionTaskFaultsWhenBodyThrows, CreateAsyncTaskBodyFaultBeforeFirstYieldReturnsRealException, CreateAsyncActionBodyFaultBeforeFirstYieldReturnsRealException, CreateAsyncFuncBodyFaultReturnsRealException, ResumeAsyncAfterCompletionReturnsError.
- `CoroutineScopeTests.cs` (16): RunAsyncCompletesSuccessfully, RunAsyncCancelled, RunWithTimeoutAsyncDoesNotCrash, LaunchChildRunsToCompletionSingleYield, LaunchChildRunsToCompletionMultiYield, LaunchRegistersChildInChildren, CancelAllCancelsChildAtNextYield, CloseAsyncCancelsRunningChildAndJoins, CloseAsyncSecondCallIsNoOp, ChildFaultCancelsScopeSiblingsStop, CloseAsyncRethrowsFirstFault, DisposeAsyncCallsCloseAsync, RunAsyncCanceledScopeYieldsError, RunScopedAsyncCanceledScopeYieldsError, RunAllAsyncBodiesRunConcurrently, RunWithTimeoutAsyncParkedBodyTimesOutWithCancelError.
- Removed with Coenumerator (session 9, `539bcad`): `CoenumeratorTests.cs` (6), `GenericCoenumeratorTests.cs` (2).

## Runner Quirks (unchanged)

- No `--filter` flag (xUnit v3 runner doesn't support it).
- Rebuild before `--no-build` (test runner sometimes uses stale assemblies).
- Funcky `Result<T>` via `Ok<T>` (no `.Success` property).
- `execute_code` cells capped at 300s → use `terminal` with timeout ≥120s for long test runs.
- Standard workflow: `dotnet build --verbosity minimal && dotnet test --verbosity minimal` (user rule).
- CS4014 trap: `Assert.Single(taskCollection)` RETURNS the element (a `Task`) — discarding it as an expression statement triggers CS4014. Capture it: `var only = Assert.Single(scope.Children); Assert.Same(child, only);`

## Git History (newest first)

**Session 9:**
- *(this commit)* — docs: CONTEXT.md session 9 update
- `2d2dd69` — test: CancelTokenWakesParkedCoroutine waits for CompletionTask transition — fixes scheduling-hop race (flake)
- `9f3df8d` — fix: StartAsyncAction sync-fault leak — Action body faults now land on CompletionTask, not escape the constructor
- `49b62f3` — fix: clear S2699 in CoroutineScopeTests (×3) — add meaningful assertions to tests that had none
- `cdef9a7` — fix: clear SA1116/SA1117 in CoroutineScopeTests (×10) — one arg per line in multi-line Launch/RunWithTimeoutAsync calls
- `ec7f45e` — fix: clear S1481 unused locals in tests (×8) — discard unused destructure/call results
- `d3adab8` — Fix a few easy issues (user)
- `0dc7ab5` — build: enable XML doc generation in test project
- `abbfcd9` — docs: XML doc comments for all CoroutineTests and CoroutineScopeTests members
- `c83c968` — fix: disambiguate CreateAsync body overload via Action cast (clears CS0121/CS8130/CS8183)
- `5be34d2` — Enjoy some type inferrance (user)
- `ecd9eb7` — docs: complete XML documentation for public API surface (clears SA16xx, CS1591)
- `cd57eda` — refactor: CoroutineScope — dispose child CTS, await cancellations, split extensions
- `385c58f` — fix: header filename and member ordering (SA1638, SA1202)
- `7d6e30c` — fix: document defensive empty catches in DisposeAsync (S2486, S108)
- `8de3774` — fix: explicit CancellationToken at channel I/O sites (S8949)
- `0b6cdfa` — fix: migrate CreateAsync call sites to Coroutine factory holder
- `a676e86` — Separate static and generic members (user)
- `3359763` — Knock out a bunch of simple stuff (user)
- `539bcad` — refactor: remove Coenumerator sync implementation and tests
- `8dde76a` — config: raise naming rules to warning; blanket analyzer severity warning
- `d8b3bf8` — Do stylish builds (user)
- `fabf9dc` — Add addl analyzers
- `258caaf` — Update editorconfig
- `a219547` — Use stock editorconfig (user)

**Earlier sessions:**
- `3438164` — docs: session 8 context dump - TreatWarningsAsErrors committed, IDE rule cleanup in progress (session 8)
- `399cd7e` — build: treat warnings as errors in both projects (session 8)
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
- `8d7fbcb` — feat: Coenumerator sync implementation (removed session 9, `539bcad`)
- `14ce4c0` — feat: Core abstractions (IYielder, IResumable, IStartable)

---

**Next:** todo 5 (supervisor variant: restart policies, backoff, max-restarts); ARCHITECTURE.md refresh (todo 6 remainder — `Result<T>.Success` → `Ok<T>`/`Error(...)`, current CoroutineScope API surface, async-only scope); optional RED test for `ResumeAsync` after completion-and-drain (Known Defects). Do not re-dispatch todo 4 to Qwen3.5-9B-Q5_K_S unchanged.