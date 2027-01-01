# PLAN — Migrate off Funcky (zero-dependency kernel)

- **Status:** ACTIVE — phase 0 gate PASSED 2027-01-01 (C# 15 union smoke build: 0W/0E, SDK 11.0.101). Deviation recorded 2027-01-01: phases 1+2 merged (see below).
- **Created:** 2027-01-01.
- **Ask:** drop Funcky entirely; kernel `Result<TYield>` becomes a custom **C# 15 union type**; resolve `Unit`; end state = a truly zero-dependency library.
- **User constraints:** no Rx.NET, no language-ext; custom Result in the kernel; Unit recommendation owed (kernel vs demo vs elsewhere).

## Verified inventory (grep, 2027-01-01 — source-checked, do not re-derive)

| Where | What | Detail |
|---|---|---|
| `Coro.NET.csproj` | `Funcky 4.1.0` + `Funcky.Analyzers 3.1.0` | only runtime dep in kernel |
| `Coro.NET.Demo.csproj` | same two packages | `WizardDriver.cs` consumes via `case Ok<WizardEffect>(var effect)` / `case Error` |
| Kernel `.cs` ×5 (`Coroutine.cs`, `Coroutine{TYield,TResume}.cs`, `CoroutineScope.cs`, `CoroutineScopeExtensions.cs`, `IResumable.cs`) | `using Funcky.Monads;` + `Result<TYield>` in public API | construction sites: `Result<TYield>.Error(ex)` ×~4; implicit `TYield → Result<TYield>` ×2 (`StartCoreAsync`, `ResumeAsync` reader) |
| `Coro.NET.Tests` ×2 (`CoroutineTests.cs`, `CoroutineScopeTests.cs`) | `using Funcky;` + `using Funcky.Monads;` (transitive — no direct package ref) | `Unit.Value` ×82 (filler for `TYield`/`TResume`); `result.Switch(errFn, okFn)` ×~14; ~4 sites use `ex.Message` on the error lambda |
| `Coro.NET.Demo.Tests` | clean | no Funcky at all |
| `TestApp/` | clean | no Funcky |
| **Unit** | **tests only** | kernel: 0 refs, demo: 0 refs |

Docs that mention Funcky (phase 2): `context/API.md` §"Result (Funcky.Monads)", `context/ARCHITECTURE.md` §"Error handling — Funcky Result<T>", `context/WORKFLOW.md` (package list + Result idiom), `context/TESTS.md` (Error-case note). Archive files stay frozen.

## Design decisions

### 1. `Result<T>` — C# 15 union in the kernel

```csharp
namespace Coro.NET;

/// <summary>Success case of <see cref="Result{T}"/> — carries a yielded value.</summary>
public record class Ok<T>(T Value);

/// <summary>Error case of <see cref="Result{T}"/> — carries the fault.</summary>
public record class Error(Exception Exception);

/// <summary>Outcome of a coroutine handshake or resume: a yielded value, or a fault.</summary>
public union Result<T>(Ok<T>, Error);
```

- **No combinator surface** (no `Switch`/`Match`/`Ensure`/`Map`). Consumption is exhaustive pattern matching — that is the union feature doing its job, and it keeps the public API minimal. Construction is `new Ok<T>(v)` / `new Error(ex)` with compiler-generated implicit conversions from each case (verified in smoke test, incl. tuple-element conversion and nested `Result<List<Result<T>>>`).
- `Ok`/`Error` names chosen deliberately: they match Funcky's case names, so the demo's `case Ok<WizardEffect>(var effect)` / `case Error` patterns keep working **unchanged** (names resolve via namespace nesting `Coro.NET.Demo ⊂ Coro.NET` once the `using Funcky.Monads;` line is dropped).
- Error side pinned to `Exception` (mirrors Funcky's `Result<T>` = `Result<T, Exception>`). Generalizing to `Result<T, TError>` is a later decision, not now.
- No static factories, no bare-`T` implicit operator (ambiguity risk with `Ok<T>`/`Error` as T; explicit construction is clearer).

### 2. `Unit` — test-local struct (recommendation: neither kernel nor demo)

Evidence: `Unit` appears **only** in tests (82 refs, all `Unit.Value` as non-null filler for `notnull` `TYield`/`TResume`). The kernel API never required it; the demo never used it. No BCL unit type exists; Rx.NET/language-ext are ruled out.

- **Recommended:** new `Coro.NET.Tests/TestUnit.cs` — `internal readonly struct Unit { public static readonly Unit Value = default; }`. All 82 call sites stay textually identical; only the `using Funcky;` lines go away. Unit is test filler, not library semantics — it belongs in the test project.
- **Not kernel:** shipping a public `Unit` would be dead API surface (the kernel already accepts any `notnull` placeholder). If first-class fire-and-forget coroutines ever ship, that's a separate API decision (non-generic `Launch`/`Run` overloads), not a Unit type.
- **Not demo:** demo has zero Unit usage.
- Fallback if user objects: swap test filler to an existing simple type (`int`, yielding/returning `0`) — equally mechanical, no new type.
- **2027-01-01:** clarify question timed out; proceeding with the recommended option per committed-plan-executes-as-written rule. One-file swap if adjudicated otherwise.

### 3. No compat shims

Tests move from `.Switch(errFn, okFn)` to exhaustive switch expressions; error-lambda sites change `ex.Message` → `e.Exception.Message`. Dogfooding the union in tests proves ergonomics/exhaustiveness — the exact pain point that made Funcky miserable. A test-local `Switch` extension is the escape hatch only if rewrite churn proves excessive (don't preemptively add it).

## Phases (each ends green + committed — standard workflow `dotnet build && dotnet test --verbosity minimal`, 0W/0E gate)

### Phase 1 — Atomic migration: type + kernel + tests + demo, ONE commit

**Deviation recorded 2027-01-01:** the originally-planned additive phase is impossible. `Coro.NET.Result<T>` collides with Funcky's `Result<T>` by namespace precedence — types in the enclosing namespace `Coro.NET` beat compilation-unit `using Funcky.Monads;` in every kernel and test file, so introducing the type instantly breaks `.Switch`/`.Error`/implicit-conversion call sites everywhere. Type introduction and call-site migration are therefore one atomic change (one logical change: "Funcky Result out, union Result in, everywhere").

1. **RED:** `Coro.NET.Tests/ResultTests.cs` — implicit case conversions, exhaustive switch over both cases, nested `Result<List<Result<T>>>`, tuple-element conversion, `case Error:` bare pattern. No `using Funcky.Monads;` in this file. Written before the type exists; confirm compile failure.
2. **GREEN, one pass:**
   - `Coro.NET/Result.cs` (sketch above + StyleCop file header + XML docs); `Coro.NET.Tests/TestUnit.cs` (internal struct).
   - **Kernel:** drop `using Funcky.Monads;` ×5; `Result<TYield>.Error(ex)` → `new Error(ex)` (~4 sites: `Coroutine.cs` ×2, `Coroutine{TYield,TResume}.cs` ×1, `CoroutineScopeExtensions.cs` ×1); implicit `TYield → Result` sites → `new Ok<TYield>(...)` ×2. `Coro.NET.csproj`: remove both Funcky packages.
   - **Tests:** drop `using Funcky;`/`using Funcky.Monads;` ×2; rewrite ~14 `.Switch` sites to exhaustive switch expressions; `ex.Message` → `e.Exception.Message` (~4 sites). `Unit.Value` call sites unchanged (TestUnit).
   - **Demo:** drop `using Funcky.Monads;` from `WizardDriver.cs` (patterns unchanged); remove both Funcky packages from `Coro.NET.Demo.csproj`.
3. Gate: full solution build + test green, 0W/0E (watch: union syntax under StyleCop/Sonar with `TreatWarningsAsErrors`; `LangVersion` — net11.0/SDK 11.0.101 defaults to C# 15, smoke-verified; if rejected, `<LangVersion>preview</LangVersion>` is a flagged deviation — stop and ask otherwise).
4. Commit: `refactor: replace Funcky Result with C# 15 union Result<T>; drop Funcky dependency`.

### Phase 2 — Docs + context

- `context/API.md` §Result → document union `Result<T>`/`Ok<T>`/`Error` surface + pattern-matching idiom.
- `context/ARCHITECTURE.md` §Error handling → rewrite for union Result.
- `context/WORKFLOW.md` → package list (Funcky gone; remaining: StyleCop, Sonar, xunit — all dev-only), Result idiom line.
- `context/TESTS.md` → Error-case note update.
- `CONTEXT.md` session entry per standing rule.
- Commit: `docs(context): Funcky removal — API/ARCHITECTURE/WORKFLOW/TESTS + CONTEXT`.

## End state

Kernel runtime dependencies: **zero**. Remaining `PackageReference`s are dev-only (StyleCop.Analyzers, SonarAnalyzer.CSharp — `PrivateAssets=all`) and test-only (xunit.v3.mtp-v2). "Truly 0 dependency" in the runtime sense is achieved; if the user wants the analyzers gone too, that's a separate ask (they're build tooling, not consumers' deps).

## Risks / watch items

1. **Exhaustiveness under tests:** switch expressions must cover `Ok<T>` + `Error`; class cases are non-null so no null arm needed (no CS8655 expected — smoke-verified pattern). If the compiler disagrees at a site, reassess, don't paper over.
2. **Analyzers vs union syntax:** StyleCop/Sonar under `TreatWarningsAsErrors` on `Result.cs` — first build of phase 1 is the check. Analyzer-vs-convention conflict → stop and ask (standing rule).
3. **`ex.Message` sites:** Funcky's error lambda took `Exception`; ours takes `Error` record — mechanical `.Exception.Message` change, but grep for any other member access on error lambdas during phase 1.
4. **`RunAllAsync` nesting:** `Result<List<Result<TYield>>>` compiled in smoke test; re-verify at phase 1 gate.