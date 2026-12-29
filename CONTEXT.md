# Coro.NET Context (live)

## Current State — handoff 2026-12-29

**Repo**: `master` @ `8d7fbcb` ("refactor: fold initial resume into Create in CoroutineScope runners"), clean tree, **20 commits ahead of origin/master**.

**Verified baseline** (this session): `dotnet build` → 0 errors, 1 warning (CS8620 at `Coro.NET.Tests/CoroutineTests.cs(137,57)` — pre-existing, test-side overload/nullability mismatch; do not "fix" by changing test semantics). `dotnet test` → **17 total, 1 failed, 16 succeeded**. Failure: `CoroutineTests.YieldReturnsResumeArgs` — `Expected: "co 4 5" / Actual: ""` at `CoroutineTests.cs:124`. Previously also `Counts` (`:46`) flaked run-to-run; the race below is the common root cause.

**Root cause**: eager-start `Coroutine` (ctor invokes body synchronously, channels capacity 1) lets a `ResumeAsync` complete before the body has necessarily reached its next suspension point, so asserts immediately after `ResumeAsync` can observe stale state. TCS/MRES rewrites were rejected; drain loop rejected; `await Task.Yield()` probe rejected.

### LOCKED DESIGN DECISION (user, 2026-12-29): `Create` → `CreateAsync`

Rename all four `Coroutine<TYield,TResume>.Create` overloads (`Coro.NET/Coroutine.cs:42,65,89,112`) to `CreateAsync`, returning:

```csharp
Task<(IResumable<TYield, TResume> Coroutine, Result<TYield> Yielded)>
```

- `CreateAsync` awaits the **first yield itself** via a shared private helper:
  - create yields + resumes bounded(1) channels, wrap body to `TryComplete()` both writers on exit;
  - `await yields.Reader.ReadAsync()` → `(co, success-of-first-yield)`;
  - `catch (ChannelClosedException)` → `(co, Result<TYield>.Error(new InvalidOperationException("Coroutine completed without yielding")))` (covers never-yield bodies like `Greets`, `FirstResumePassesArgs`, `ResumeGetsFinalReturn`);
  - constructor unchanged: still starts body **synchronously inline** (`this.task = body(this, initialResumeValue)` at `Coroutine.cs:29`) — `Greets` asserts `TaskStatus.RanToCompletion` without awaiting.
- Invariant: when `CreateAsync`/`ResumeAsync` returns, the body has reached its next suspension point and the yield is readable. This kills the `:124` race by construction (body parks on `resumes.Reader` before `CreateAsync` returns; the test's later `ResumeAsync` is a direct handoff).
- Element name `Yielded` preferred over `FirstYield` (user-agreed sketch).

### Funcky 4.1.0 facts (verified from package XML docs)

- `Result<T>` is a union of `Ok<T>` / `Error`. Failure: `Result<T>.Error(ex)` (exists, used at `Coroutine.cs:157`, `CoroutineScope.cs:163`).
- **There is NO static `Result<T>.Ok(...)` or `.Success(...)` factory.** Success is produced via implicit conversion from `Ok<T>` (`op_Implicit(Ok<T>) → Result<T>`).
- `new Ok<T>(value)` ctor shape is **UNVERIFIED** — confirm with a build probe when implementing.
- `ARCHITECTURE.md:208` documents a non-existent `Result<T>.Success` — stale doc, fix opportunistically.

### Call-site inventory (verified by search; `.Create(` = 21 matches)

**TO UPDATE:**
- `Coro.NET/Coroutine.cs` — 4 `Create` overloads → `CreateAsync` + `StartAsync` helper (design above).
- `Coro.NET.Tests/CoroutineTests.cs` — 6 call sites (`:12,28,75,90,111,137`). **Assertions are spec — change call shape only:**
  - `Greets`, `Counts`, `FirstResumePassesArgs`, `YieldReturnsResumeArgs`, `ResumeGetsFinalReturn`: `var (co, _) = await Coroutine<...>.CreateAsync(...)`.
  - `ResumeReturnsYieldedValue` (`:87`): the `(30,10)` assertion **moves from `co.ResumeAsync()` to the `CreateAsync` tuple result** (`var (_, result)` + `result.Switch`), because the first yield is consumed by `CreateAsync`; a further `ResumeAsync` would then fail (body completed, channels closed).
- `Coro.NET/CoroutineScope.cs` — 4 runners (`RunAsync:42`, `RunAllAsync:60`, `RunScopedAsync:~112`, `RunWithTimeoutAsync:142`): `var (coroutine, result) = await Coroutine<TYield,TResume>.CreateAsync(body, resumeValue); return result;`. NOTE: old runners did `Create` + one extra `ResumeAsync` (returned the *second* advance); scope tests only assert success/no-crash so returning the first yield passes — flag semantics change if it matters.
- `Coro.NET/Program.cs` — 1 call site (`:3`): `var (_, yielded) = await ...CreateAsync(...); Console.WriteLine(yielded);`.

**DO NOT TOUCH:** `Coenumerator.Create` (sync, different type — 6 sites in `CoenumeratorTests.cs`), `CoroutineScope.Create` (different type — 3 sites in `CoroutineScopeTests.cs`).

### Remaining steps

1. Patch `Coro.NET/Coroutine.cs`: rename overloads → `CreateAsync`, add `StartAsync` helper, keep ctor/eager start.
2. Update call sites (tests: shape only; scope runners; Program.cs).
3. `dotnet build --verbosity minimal` → 0 errors (CS8620 persists test-side; acceptable).
4. `dotnet test --verbosity minimal` — expect 17/17; run ~5× for determinism.
5. Granular commit, e.g. `feat: rename Coroutine.Create to CreateAsync, return (handle, first-yield) tuple`.
6. Update this file; fix `ARCHITECTURE.md` `Result<T>.Success` doc if touched.

## Architecture

### Core Components

#### `Coenumerator` / `Coenumerator<TYield, TResume>` (sync)
- `IEnumerable` / `IEnumerable<TYield>` over `yield return`; `Resume(TResume?)` → `(bool status, TYield? value)`; `Context` with typed `GetValue<T>()`/`Value`. Unaffected by the async work above.

#### `Coroutine<TYield, TResume>` (async, `Coro.NET/Coroutine.cs`, 176 lines)
- Implements `IYielder<TYield, TResume>` and `IResumable<TYield, TResume>`; **eager start**: ctor (`:20-30`) creates channels, wraps body, starts it synchronously inline.
- `YieldAsync` (`:137`): writes yield (capacity-1 channel; handoff when body parks), then awaits resume.
- `ResumeAsync` (`:146`): writes resume, awaits next yield; on `ChannelClosedException` returns `Result<TYield>.Error(InvalidOperationException("Coroutine completed"))` (`:157`).
- `DisposeAsync` (`:163`): completes both writers, awaits body, disposes channels.

### Interfaces
```csharp
// IYielder.cs
Task<TResume?> YieldAsync(TYield value);   // (check IYielder.cs for exact generic shape)
// IResumable.cs
TaskStatus? Status { get; }
Task<Result<TYield>> ResumeAsync(TResume? value = default);
```

### `CoroutineScope` (`Coro.NET/CoroutineScope.cs`, 166 lines)
- `CoroutineScope.Create()` / `Create(CancellationToken)` factory; runners `RunAsync`, `RunAllAsync`, `RunScopedAsync`, `RunWithTimeoutAsync` drive `Coroutine<,>` (timeout path returns `Result.Error(OperationCanceledException)` at `:163`).
- User preference: explicit cancellation tokens via `CoroutineScope`, not ambient `AsyncLocal`.

## Build Configuration

- **Framework**: `net11.0` (preview); nullable enable; implicit usings.
- **Dependencies**: `Funcky` 4.1.0, `Funcky.Analyzers` 3.1.0.
- **Tests**: xUnit v3 + Microsoft Testing Platform; use `TestContext.Current.CancellationToken`; tests must build warning-clean (xUnit1051 needs `#pragma` where applicable).
- Commands: `dotnet build --verbosity minimal`, `dotnet test --verbosity minimal`, single class: `dotnet test --filter "FullyQualifiedName~ClassName"`.

## Test Coverage (verified 2026-12-29): 17 tests — 16 passing, 1 failing (`YieldReturnsResumeArgs`)

- `CoroutineTests` (6): `Greets`, `Counts` (10 iterations, `"co 1"`…`"co 10"`), `FirstResumePassesArgs`, `ResumeReturnsYieldedValue`, `YieldReturnsResumeArgs` (**failing `:124`**), `ResumeGetsFinalReturn` (expects error branch; body returns `Task.FromResult(Unit.Value)` without yielding).
- `CoroutineScopeTests` (3): assert scope runners succeed without crash; consume via `result.Switch(err, ok)`.
- `CoenumeratorTests` / generic coenumerator tests: sync coverage, unaffected.

## Known Issues / Notes

1. `CS8620` at `CoroutineTests.cs(137,57)`: `Func<IYielder<(int,int),Unit>, Unit, Task<Unit>>` vs overload expecting `Task>` — nullability/overload mismatch; pre-existing, test-side.
2. Channel capacity hardcoded to 1 (`Coroutine.cs`): fine for handoff semantics; multi-yield bodies rely on strict resume/yield alternation.
3. `ARCHITECTURE.md:208` documents `Result<T>.Success` which does not exist in Funcky 4.1.0 (use `Ok<T>` implicit conversion).
4. `CoroutineScope.RunAsync` semantics change under `CreateAsync` (returns first advance instead of second) — see Remaining steps note.

## Git History (newest first)

- `8d7fbcb` refactor: fold initial resume into Create in CoroutineScope runners
- `2e9e6e6` Try expecting each output
- `3ad7e13` no: adjust tests for eager start behavior
- `e387b0e` / `8bd7aee` adjust tests for eager start behavior
- `14ce4c0` docs: fix state machine diagrams (last LAZY-start ground truth; `git show 14ce4c0:Coro.NET/Coroutine.cs` recovers lazy source)
- `6ee951f` "Begin fixing" (commit that changed start semantics, +68/−55)

Branch: `master` → `origin/master` (ahead 20, behind 0). Working tree clean at handoff.

## Conventions

- Granular commits: one logical change per commit; never leave the tree dirty; `dotnet build && dotnet test --verbosity minimal` after each change.
- TDD red/green/refactor; tests are the spec.
- No null-forgiveness (`!`); no type erasure; strong typing.
- Keep `CONTEXT.md` updated as you go, not just at session end.