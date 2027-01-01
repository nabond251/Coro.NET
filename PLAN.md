# PLAN — Issue 1: StartAsync dedupe via CoroutineYielder

**Status:** DRAFT 2026-12-31 — ready to execute, not started.
**Issue anchor:** `context/OPEN_ISSUES.md` — Issue 1 ("StartAsync duplication /
nullable body variants") + its Connections section (ctor/IYielder refactor,
design-session finding: "these are the same refactor … normalize the body
shape first, then deduplicate the tail").
**Baseline:** re-verify at execution (`dotnet build && dotnet test --verbosity
minimal`). Last verified 29/29, 0 warnings at `3f2c6b0`; HEAD `f0628c2` is
docs-only since.

## Goal

Collapse the three duplicated `Start*` helpers in `Coro.NET/Coroutine.cs`
(`StartAsync` L99, `StartAsyncAction` L164, `StartAsyncFunc` L224 — each
repeating the same ~40-line tail) into one shared start path, reshaping the
type per the VISION.md Channel mirror:

- **`CoroutineYielder<TYield, TResume>`** — dedicated `IYielder` implementation
  extracted from `Coroutine`. `Coroutine` implements `IYielder` by delegating
  to its owned yielder, exactly as `Channel` relates to `ChannelWriter`
  (user-locked 2026-12-31).
- **Factory creates the channels** (user-locked) — and the yielder — invokes
  the normalized body, and constructs the coroutine.
- **Private coro ctor; body execution moves to the factory** (user-locked).
  The ctor only assigns fields; the invocation task arrives pre-built.
- Breaking changes are acceptable at this stage (user-locked).

**Why:** the three helpers are the issue's own "worst offender" framing; the
Connections section locks Issue 1 and the IYielder extraction as one change.
Side benefit: the body never sees the `Coroutine` instance (it receives the
yielder), so the design session's "coro is first arg to body but doesn't
exist yet" chicken-and-egg dissolves.

## Current state (verified 2026-12-31, HEAD `f0628c2`)

- `Coroutine.cs` (static holder): four public `CreateAsync` overloads —
  body shapes `Func<IYielder,TResume?,Task>`, `Action<IYielder,TResume?>`,
  `Func<IYielder,TResume?,Task<TYield>>`, `Func<IYielder,TResume?,TYield>` —
  dispatching to three private helpers. Shared tail (×3): bounded channel
  pair, `new Coroutine<…>(…)` with wrapper lambda, `ReadAsync(None)` with the
  CA2016 comment, `ChannelClosedException` → await `CompletionTask` →
  `Result.Error(ex)` / "Coroutine completed without yielding".
- `Coroutine{TYield,TResume}.cs`: **public** ctor `(yields, resumes,
  Func<Coroutine,TResume?,Task> body, initialResumeValue, ct)`; ctor runs the
  body (L43). Implements `IYielder` directly (`YieldAsync` L63–68) and
  `IResumable` (`ResumeAsync` → `Task<Result<TYield>>`), plus `Status`,
  `CompletionTask`, `DisposeAsync`. Holds a `cancellationToken` field used
  only by `YieldAsync`.
- `IYielder.cs` / `IResumable.cs`: stable interfaces.
- Consumers: `CoroutineScope.Launch`/`RunAsync`/`RunAllAsync` and the test
  tree all go through `Coroutine.CreateAsync(...)`. No in-repo direct
  `new Coroutine<…>` (verify by grep at execution).

## New shape (proposal; decision points flagged)

### 1. `CoroutineYielder<TYield, TResume>` — new file

```csharp
public sealed class CoroutineYielder<TYield, TResume> : IYielder<TYield, TResume>
    where TYield : notnull where TResume : notnull
{
    private readonly Channel<TYield> yields;      // write side of a yield
    private readonly Channel<TResume?> resumes;   // read side of a resume
    private readonly CancellationToken cancellationToken;

    public CoroutineYielder(Channel<TYield> yields, Channel<TResume?> resumes,
        CancellationToken cancellationToken) { /* assign-only, standing rule */ }

    public async Task<TResume?> YieldAsync(TYield value)
    {
        await yields.Writer.WriteAsync(value, cancellationToken);
        _ = await resumes.Reader.WaitToReadAsync(cancellationToken);
        return await resumes.Reader.ReadAsync(cancellationToken);
    }
}
```

**Decision point (visibility):** public (mirrors `ChannelWriter`, matches
VISION.md naming) vs. internal (implementation detail — bodies only ever see
the `IYielder` interface). Default: **public**; trivially demotable later.

### 2. `Coroutine<TYield, TResume>` reshaped

- Ctor → **private**, assign-only, fully-built parts:
  `(Channel<TYield> yields, Channel<TResume?> resumes,
  CoroutineYielder<TYield, TResume> yielder, Task completionTask)`.
  Drops `initialResumeValue` (factory passes it to the body invocation) and
  the `cancellationToken` field (yielder owns it; `ResumeAsync`/`DisposeAsync`
  already use explicit `None` per CA2016 rule).
- `IYielder.YieldAsync` → one-line delegation to `this.yielder`.
- `CompletionTask`/`Status`/`ResumeAsync`/`DisposeAsync`: unchanged bodies.

### 3. Factory: four overloads → normalized runner → one `StartCoreAsync`

Each public overload adapts its shape to a single
`Func<IYielder<TYield, TResume>, TResume?, Task>` (3–6 lines each); the
final-value variants close over the `yields` channel and write the final value
before completion (preserving `StartAsyncFunc` L241's token use). One shared
private helper holds the tail — channels, yielder, body invocation with
finally-completion of both channels, first-yield read, and the
`ChannelClosedException` contract — **exactly once**:

```csharp
private static async Task<(IResumable<TYield, TResume> Coroutine, Result<TYield> Yielded)>
    StartCoreAsync<TYield, TResume>(
        Func<IYielder<TYield, TResume>, TResume?, Task> body,
        TResume? initialResumeValue, CancellationToken cancellationToken)
    where TYield : notnull where TResume : notnull
{
    var yields = Channel.CreateBounded<TYield>(1);
    var resumes = Channel.CreateBounded<TResume?>(1);
    var yielder = new CoroutineYielder<TYield, TResume>(yields, resumes, cancellationToken);

    async Task RunAsync()
    {
        try { await body(yielder, initialResumeValue); }
        finally { _ = yields.Writer.TryComplete(); _ = resumes.Writer.TryComplete(); }
    }

    var co = new Coroutine<TYield, TResume>(yields, resumes, yielder, RunAsync());
    // … single copy of: ReadAsync(None) + CA2016 comment +
    //   ChannelClosedException → CompletionTask → Result.Error …
}
```

Eager-start is preserved: `RunAsync()` invoked at construction of the coro
starts the body synchronously up to its first suspension, as today. The
`Action` variant's manual `Task.FromException` dance (L183–189) becomes
unnecessary — the async wrapper turns a sync throw into a faulted task,
observably identical via `CompletionTask`.

### 4. `Step` type — FLAGGED, not in this plan

User hypothesis (2026-12-31, explicitly "not sure how"): introduce `Step` as
the Task analog for coros — encapsulating the tuple `Create` returns
(`(IResumable, Result<TYield>)`); generic on `TResume` (possibly `TYield`
too); generic `Step` inheriting non-generic `Step`; body lambdas might return
the non-generic `Step`. Acknowledged contradictions: the tuple varies on
`TYield` while `Step` was described as `TResume`-generic; a *body* returning
`Step` conflates body return with factory return. **Proposal:** the dedupe
above works without `Step` — execute it first, then adjudicate `Step` as a
follow-up design with the contradictions on the table. Do not block Issue 1
on it.

Related future-flexibility note (out of scope): `ResumeAsync` may later
return its `this` coro instance (or a tuple), enabling resume channels of
varying `TResume`. No change in this plan.

## Tests

Behavior-preserving refactor — the existing suite (29 green) is the safety
net; red phase N/A. Before the refactor commit:

1. Grep the test tree for coverage of **each** of the four `CreateAsync`
   body shapes and for direct `new Coroutine<…>` sites.
2. Any shape with zero coverage → pinning-test commit first (coverage-first,
   passes against current code — skill rule 21), then refactor under the net.
3. `CoroutineYielder` needs no direct tests if visibility is internal or if
   its behavior is fully exercised through bodies; add a small test file only
   if it lands public and untested.

## Steps (execute in order, commit early)

1. **Baseline + coverage grep** (no commit): `dotnet build && dotnet test
   --verbosity minimal` → record counts; grep test tree per Tests step 1.
2. **(Conditional) pinning tests** for uncovered body shapes — commit
   `test: pin <shape> coverage before StartAsync dedupe (issue 1)`.
3. **The refactor — one logical change, one commit** (two files change
   together so the tree compiles at every commit):
   - new `Coro.NET/CoroutineYielder.cs`;
   - `Coro.NET/Coroutine{TYield,TResume}.cs`: private assign-only ctor,
     delegating `YieldAsync`, token field gone;
   - `Coro.NET/Coroutine.cs`: four overloads → normalized runners → single
     `StartCoreAsync`; three `Start*` helpers deleted.
   - Gate: 0 warnings / 0 errors, suite green (count per step 1).
   - Commit: `refactor(coroutine)!: StartAsync dedupe via CoroutineYielder;
     private ctor, factory-run body (issue 1)`.
4. **Docs commit** (same session):
   - `context/OPEN_ISSUES.md`: Issue 1 row → **Resolved 2026-12-31**
     (`<impl commit>`); strike from "Proposed order"; Connections section
     marked executed.
   - `CONTEXT.md` open items: next-up pointer updated; `Step` hypothesis
     recorded as the next design conversation if the user wants it.
   - Delete `PLAN.md`; `context/INDEX.md` "Active plan" → None (convention 10).
   - Commit: `docs(context): issue 1 resolved — StartAsync dedupe via
     CoroutineYielder`.

## Verification checklist

- [ ] `grep -n 'StartAsync' Coro.NET/Coroutine.cs` — three helpers gone;
      one shared tail exists.
- [ ] `grep -rn 'new Coroutine<' Coro.NET/` — only inside `StartCoreAsync`.
- [ ] Ctor private + assign-only; `YieldAsync` is a delegation line.
- [ ] No `cancellationToken` field left on `Coroutine<,>` (yielder owns it).
- [ ] Gate: 0 warnings / 0 errors, suite green.
- [ ] Docs: OPEN_ISSUES resolved, CONTEXT.md updated, `PLAN.md` deleted,
      INDEX "Active plan" → None.

## Non-goals

- **`Step` type** — flagged hypothesis, follow-up adjudication (section 4).
- **`ResumeAsync` shape** — stays `Task<Result<TYield>>`; the `this`-return
  idea is recorded as future flexibility only.
- **No interface changes** — `IYielder`/`IResumable` untouched.
- **No scope changes** — `Launch`/`RunAsync`/`RunAllAsync` signatures stable;
  they only see `Coroutine.CreateAsync`.
- **No `DECISIONS.md` entry** unless the user wants the ctor-private /
  factory-run-body adjudication recorded as a D-item; the resolution commit
  notes it in OPEN_ISSUES.