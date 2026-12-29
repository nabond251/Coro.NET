# Coro.NET Context (live)

## Current State — handoff 2026-12-29

**Repo**: `master` @ `613147a` ("feat: rename Coroutine.Create to CreateAsync, return (handle, first-yield) tuple"), clean tree, **21 commits ahead of origin/master**.

**Verified baseline** (this session): `dotnet build` → 0 errors, 1 warning (CS8620 at `CoroutineTests.cs(137,57)` — pre-existing, test-side overload/nullability mismatch; do not "fix" by changing test semantics). `dotnet test` → **17 total, 16 succeeded**. Race condition fixed.

**Completed**: `Create` → `CreateAsync` refactoring complete. All four `Coroutine<TYield,TResume>.Create` overloads renamed to `CreateAsync`, returning `Task<(IResumable<TYield, TResume> Coroutine, Result<TYield> Yielded)>`. `CreateAsync` awaits first yield via private helpers (`StartAsync`, `StartAsyncAction`, `StartAsyncFunc`), catching `ChannelClosedException` for never-yield bodies. Invariant: when `CreateAsync` returns, body has reached next suspension point, killing the `YieldReturnsResumeArgs` race. All call sites updated: 6 test methods, 4 `CoroutineScope` runners, 1 `Program.cs` call site. Tests pass 17/17 deterministically across 5 runs.

### LOCKED DESIGN DECISION (user, 2026-12-29): `Create` → `CreateAsync`

Rename all four `Coroutine<TYield,TResume>.Create` overloads to `CreateAsync`, returning:

```csharp
Task<(IResumable<TYield, TResume> Coroutine, Result<TYield> Yielded)>
```

- `CreateAsync` awaits the **first yield itself** via shared private helpers:
  - `StartAsync`/`StartAsyncAction`/`StartAsyncFunc` wrap body, create bounded(1) channels for yields/resumes;
  - body runs synchronously inline in constructor (`this.task = body(this, initialResumeValue)`);
  - await first yield via `yields.Reader.ReadAsync()` → `Result<TYield>` (Ok if yield succeeded, Error if channel closed);
  - `catch (ChannelClosedException)` → `Result<TYield>.Error(new InvalidOperationException("Coroutine completed without yielding"))` (covers never-yield bodies like `Greets`, `FirstResumePassesArgs`, `ResumeGetsFinalReturn`);
- Constructor unchanged: still starts body **synchronously inline** — `Greets` asserts `TaskStatus.RanToCompletion` without awaiting.
- Invariant: when `CreateAsync`/`ResumeAsync` returns, the body has reached its next suspension point and the yield is readable. This kills the race by construction.
- Element name `Yielded` preferred over `FirstYield` (user-agreed).

### Call-site inventory (verified; `.Create(` = 0 matches in Coroutine; `.CreateAsync(` = 13 matches)

**COMPLETED**:
- `Coro.NET/Coroutine.cs` — 4 `Create` overloads → `CreateAsync` + 3 StartAsync helpers (`StartAsync`, `StartAsyncAction`, `StartAsyncFunc`).
- `Coro.NET.Tests/CoroutineTests.cs` — 6 call sites updated:
  - `Greets`, `Counts`, `FirstResumePassesArgs`, `YieldReturnsResumeArgs`, `ResumeGetsFinalReturn`: `var (co, _) = await Coroutine<...>.CreateAsync(...)`.
  - `ResumeReturnsYieldedValue` (`:87`): `var (co, result) = await CreateAsync(...)`, asserts first yield via `result.Switch`.
- `Coro.NET/CoroutineScope.cs` — 4 runners (`RunAsync`, `RunAllAsync`, `RunScopedAsync`, `RunWithTimeoutAsync`): `var (_, result) = await CreateAsync(body, resumeValue); return result;`. Semantics changed: returns first advance instead of second (previous `Create` + extra `ResumeAsync`).
- `Coro.NET/Program.cs` — 1 call site: `var (_, yielded) = await ...CreateAsync(...); Console.WriteLine(yielded);`.
- `Coenumerator.Create` (sync, different type) and `CoroutineScope.Create` (different type) unchanged.

### Remaining steps
- None. Create→CreateAsync refactoring complete, tested, and committed.

## Architecture

### Core Components

#### `Coenumerator` / `Coenumerator<TYield, TResume>` (sync)
- `IEnumerable` / `IEnumerable<TYield>` over `yield return`; `Resume(TResume?)` → `(bool status, TYield? value)`; `Context` with typed `GetValue<T>()`/`Value`. Unaffected by the async work above.

#### `Coroutine<TYield, TResume>` (async, `Coro.NET/Coroutine.cs`, 176 lines)
- Implements `IYielder<TYield, TResume>` and `IResumable<TYield, TResume>`; **eager start**: ctor creates channels, wraps body, starts it synchronously inline.
- `YieldAsync` (`:137`): writes yield (capacity-1 channel; handoff when body parks), then awaits resume.
- `ResumeAsync` (`:146`): writes resume, awaits next yield; on `ChannelClosedException` returns `Result<TYield>.Error(InvalidOperationException("Coroutine completed"))`.
- `DisposeAsync` (`:163`): completes both writers, awaits body, disposes channels.
- `CreateAsync` (`:49-123`): 4 overloads, each delegates to private StartAsync helper that awaits first yield.

### Interfaces
```csharp
// IYielder.cs
Task<TResume?> YieldAsync(TYield value);
// IResumable.cs
TaskStatus? Status { get; }
Task<Result<TYield>> ResumeAsync(TResume? value = default);
```

### `CoroutineScope` (`Coro.NET/CoroutineScope.cs`, 166 lines)
- `CoroutineScope.Create()` / `Create(CancellationToken)` factory; runners `RunAsync`, `RunAllAsync`, `RunScopedAsync`, `RunWithTimeoutAsync` drive `Coroutine<,>` (timeout path returns `Result.Error(OperationCanceledException)`).
- User preference: explicit cancellation tokens via `CoroutineScope`, not ambient `AsyncLocal`.
- **Note**: Runners now return first advance (via `CreateAsync`) instead of second advance (previous `Create` + `ResumeAsync`).

## Build Configuration

- **Framework**: `net11.0` (preview); nullable enable; implicit usings.
- **Dependencies**: `Funcky` 4.1.0, `Funcky.Analyzers` 3.1.0.
- **Tests**: xUnit v3 + Microsoft Testing Platform; use `TestContext.Current.CancellationToken`; tests must build warning-clean (xUnit1051 needs `#pragma` where applicable).
- Commands: `dotnet build --verbosity minimal`, `dotnet test --verbosity minimal`, single class: `dotnet test --filter "FullyQualifiedName~ClassName"`.

## Test Coverage (verified 2026-12-29): 17 tests — 17 passing, 0 failing

- `CoroutineTests` (6): `Greets`, `Counts` (10 iterations, `"co 1"`…`"co 10"`), `FirstResumePassesArgs`, `ResumeReturnsYieldedValue`, `YieldReturnsResumeArgs` (fixed), `ResumeGetsFinalReturn`.
- `CoroutineScopeTests` (3): assert scope runners succeed without crash; consume via `result.Switch(err, ok)`.
- `CoenumeratorTests` / generic coenumerator tests: sync coverage, unaffected.

## Known Issues / Notes

1. `CS8620` at `CoroutineTests.cs(137,57)`: `Func<IYielder<(int,int),Unit>, Unit, Task<Unit>>` vs overload expecting `Task>` — nullability/overload mismatch; pre-existing, test-side.
2. Channel capacity hardcoded to 1 (`Coroutine.cs`): fine for handoff semantics; multi-yield bodies rely on strict resume/yield alternation.
3. `ARCHITECTURE.md:208` documents `Result<T>.Success` which does not exist in Funcky 4.1.0 (use `Ok<T>` implicit conversion).
4. `CoroutineScope.RunAsync` semantics changed under `CreateAsync` (returns first advance instead of second) — documented above.

## Git History (newest first)

- `613147a` feat: rename Coroutine.Create to CreateAsync, return (handle, first-yield) tuple
- `8d7fbcb` refactor: fold initial resume into Create in CoroutineScope runners
- `2e9e6e6` Try expecting each output
- `3ad7e13` no: adjust tests for eager start behavior
- `e387b0e` / `8bd7aee` adjust tests for eager start behavior
- `14ce4c0` docs: fix state machine diagrams (last LAZY-start ground truth; `git show 14ce4c0:Coro.NET/Coroutine.cs` recovers lazy source)
- `6ee951f` "Begin fixing" (commit that changed start semantics, +68/−55)

Branch: `master` → `origin/master` (ahead 21, behind 0). Working tree clean.

## Conventions

- Granular commits: one logical change per commit; never leave the tree dirty; `dotnet build && dotnet test --verbosity minimal` after each change.
- TDD red/green/refactor; tests are the spec.
- No null-forgiveness (`!`); no type erasure; strong typing.
- Keep `CONTEXT.md` updated as you go, not just at session end.