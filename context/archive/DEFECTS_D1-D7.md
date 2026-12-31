# Defects D1–D7 — Cleanup History

> Frozen history — extracted 2026-12-31 from `CONTEXT_TOO_LARGE.md` (deleted in the same restructure) per `RESTRUCTURE_PLAN.md` §4. Do not edit; `git log` is the source of truth (convention C6).

---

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
