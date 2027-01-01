# PLAN — Issue 1: StartAsync dedupe via CoroutineYielder

**Status:** IN PROGRESS — 2026-12-31. Steps 1–2 done (baseline green,
pinning test written); **pre-existing bug found** (section below); fix-first
decision locked (Option A). Refactor pending on a green tree.
**Issue anchor:** `context/OPEN_ISSUES.md` — Issue 1 ("StartAsync duplication /
nullable body variants") + its Connections section (ctor/IYielder refactor,
design-session finding: "these are the same refactor … normalize the body
shape first, then deduplicate the tail").
**Baseline:** re-verify at execution (`dotnet build && dotnet test --verbosity
minimal`). Last verified 29/29, 0 warnings at `3f2c6b0`; HEAD `f0628c2` is
docs-only since. Re-verified 29/29 at execution start (2026-12-31).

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
  `new Coroutine<…>` (verified by grep 2026-12-31: only the three helpers
  inside `Coroutine.cs`).

## Pre-existing bug — found during execution, 2026-12-31

The pinning test for the async-final-value shape is **red against current
code**, and the test is right: that overload never delivers its final value.

- `Coroutine.cs:75` — the `Func<IYielder,TResume?,Task<TYield>>` overload
  calls `StartAsync(body, body, null, ...)`, passing the same delegate into
  both the `body` and `bodyAsync` slots (legal via `Func` return covariance:
  `Task<TYield>` → `Task`).
- `Coroutine.cs:117` — dispatch checks `body != null` **first**, so the
  `bodyAsync` branch (L121–124) is dead code for this path; `await body(...)`
  at L119 **discards the final value**.
- Nothing writes the final value to the `yields` channel → channels close →
  factory returns `Result.Error("Coroutine completed without yielding")`,
  contradicting the overload's doc ("The body yields a final value upon
  completion").
- The sync-final-value variant (`StartAsyncFunc`, L240–241) writes correctly
  — `ResumeGetsFinalReturn` passes.

**Decision (user-locked, Option A, 2026-12-31):** fix the bug **first** as
its own commit — pinning test goes green — then refactor on a green tree.
Rejected Option B (fold the fix into the refactor commit): the dedupe would
fix it implicitly, but the fix rides in invisibly and breaks
green-at-every-commit. The plan's "pinning passes against current code"
assumption (skill rule 21) does not hold for this shape — recorded as a
discovery, not a test defect.

**Fix (two lines, mirrors `StartAsyncFunc`):**

- `Coroutine.cs:75` → `StartAsync(null, body, null, initialResumeValue,
  cancellationToken)` so the `bodyAsync` branch runs.
- `Coroutine.cs:123` → `_ = await bodyAsync(coroutine, args);` becomes
  write-through:
  `var final = await bodyAsync(coroutine, args);`
  `await yields.Writer.WriteAsync(final, cancellationToken);`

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

Note: after the bug fix, the async-final-value shape is already write-through
in `StartAsync`; the refactor folds that behavior into the normalized runner
(`final-value wrapper writes to `yields` before completion`) — same semantics,
one tail.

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

Behavior-preserving refactor — the existing suite is the safety net; red
phase N/A **for the refactor itself**. Coverage grep (executed 2026-12-31):

1. Three of four `CreateAsync` body shapes covered by `CoroutineTests.cs`;
   the async-final-value shape (`Func<IYielder,TResume?,Task<TYield>>`) had
   **zero coverage**. No direct `new Coroutine<…>` sites outside
   `Coroutine.cs`.
2. Pinning test `ResumeGetsAsyncFinalReturn` written for the naked shape —
   **red against current code by discovery**: it exposed the pre-existing bug
   (section above). Uncommitted in the tree; lands with the fix commit.
3. `CoroutineYielder` needs no direct tests if visibility is internal or if
   its behavior is fully exercised through bodies; add a small test file only
   if it lands public and untested.

## Steps (execute in order, commit early)

1. **Baseline + coverage grep** (no commit) — ✅ done 2026-12-31: 29/29
   green, 0 warnings; grep results in Tests section.
2. **Pinning test** for the naked async-final-value shape — ✅ written
   (`ResumeGetsAsyncFinalReturn`, uncommitted); **red by discovery**
   (pre-existing bug), not red by mistake.
3. **Bug fix — own commit** (Option A): the two-line fix above + the
   pinning test together. Gate: 30/30 green, 0 warnings. Commit
   `fix(coroutine)!: async-final-value body delivers its final value
   (issue 1 pin)`.
4. **The refactor — one logical change, one commit** (two files change
   together so the tree compiles at every commit):
   - new `Coro.NET/CoroutineYielder.cs`;
   - `Coro.NET/Coroutine{TYield,TResume}.cs`: private assign-only ctor,
     delegating `YieldAsync`, token field gone;
   - `Coro.NET/Coroutine.cs`: four overloads → normalized runners → single
     `StartCoreAsync`; three `Start*` helpers deleted.
   - Gate: 0 warnings / 0 errors, suite green (30/30).
   - Commit: `refactor(coroutine)!: StartAsync dedupe via CoroutineYielder;
     private ctor, factory-run body (issue 1)`.
5. **Docs commit** (same session):
   - `context/OPEN_ISSUES.md`: Issue 1 row → **Resolved 2026-12-31**
     (`<impl commit>`); strike from "Proposed order"; Connections section
     marked executed.
   - `CONTEXT.md` open items: next-up pointer updated; `Step` hypothesis
     recorded as the next design conversation if the user wants it.
   - Delete `PLAN.md`; `context/INDEX.md` "Active plan" → None (convention 10).
   - Commit: `docs(context): issue 1 resolved — StartAsync dedupe via
     CoroutineYielder`.

## Verification checklist

- [ ] Pinning test `ResumeGetsAsyncFinalReturn` **green at the fix commit**,
      before the refactor starts (Option A gate).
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