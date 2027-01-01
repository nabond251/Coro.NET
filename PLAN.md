# PLAN — Issue 3: `CoroutineScope` CTS readonly, ctor-first

**Status:** DRAFT 2026-12-31 — ready to execute, not started.
**Issue anchor:** `context/OPEN_ISSUES.md` — Issue 3 ("Live… Not ctor-first") + Issue 4 folded in ("trivial, fold into whichever commit touches CoroutineScope").
**Baseline:** `dotnet build && dotnet test --verbosity minimal` → 0 warnings / 0 errors, 29/29 green (verified 2026-12-31, HEAD `3f2c6b0`, tree clean).

## Goal

Make the scope's `CancellationTokenSource` immutable and ctor-first: `cts`
becomes `readonly`, assigned exactly once in a private ctor; the factories own
CTS creation. Kills the object-initializer swap in `Create(CancellationToken)`
(`CoroutineScope.cs` L45–48) and the orphaned field-initializer CTS it leaves
behind.

**Why:** `private CancellationTokenSource cts = new();` (L16) is the type's
only mutable field. `Create(ct)` constructs with the default source, then
overwrites it — the first CTS is orphaned, never disposed. `readonly` turns any
future swap into a compile error. Quick, isolated, behavior-preserving (the
issue's own framing); no design tradeoff is adjudicated, so no `DECISIONS.md`
entry.

## Current state (verified 2026-12-31)

- L15–17 fields: `children` (readonly), `cts` (mutable), `disposed`.
- No declared ctor — `Create()` (L33–36) hits the implicit **public**
  parameterless ctor.
- `Create(CancellationToken)` (L43–49): `new CoroutineScope { cts = … }` —
  object-initializer swap after construction.
- No other `cts` reassignments; every other site is a method call (`.Token`,
  `.Cancel()`, `.CancelAsync()`, `.Dispose()`).
- Repo-wide grep: `new CoroutineScope` appears only at the two factory sites —
  no test or TestApp code constructs a scope directly. All 16 scope tests use
  `Create(TestContext.Current.CancellationToken)`; the parameterless `Create()`
  has zero coverage.
- `context/API.md` L71–73 documents the factories as the construction surface;
  the ctor was never part of the documented API.

## New shape (`Coro.NET/CoroutineScope.cs` only)

```csharp
private readonly CancellationTokenSource cts;

private CoroutineScope(CancellationTokenSource cts)
{
    this.cts = cts;
}

public static CoroutineScope Create()
{
    return new CoroutineScope(new CancellationTokenSource());
}

public static CoroutineScope Create(CancellationToken cancellationToken)
{
    return new CoroutineScope(CancellationTokenSource.CreateLinkedTokenSource(cancellationToken));
}
```

- One private ctor, assignment-only — CTS policy (fresh vs. linked) lives in
  the factories. Matches the standing "ctors only assign args to fields"
  constraint (OPEN_ISSUES Connections, user-locked).
- Ctor goes immediately after the field block (after `private bool disposed;`).
- XML docs on both factories stay as-is — still accurate.
- **Public surface:** the implicit parameterless ctor disappears — external
  `new CoroutineScope()` no longer compiles. No in-repo callers (grep above);
  factory signatures unchanged, so `API.md` needs no edit. Source break of an
  undocumented surface → commit carries `!`.

## Fold-in: Issue 4 (stale comment)

L230: `// CloseAsync owns the _disposed guard — don't set it here or CloseAsync
bails` → `_disposed` becomes `disposed` (the actual field name). OPEN_ISSUES
says fold into whichever commit touches `CoroutineScope` — this is that commit.

## Tests

No new tests. Behavior-preserving refactor: linked/unlinked semantics identical;
the only diff is the vanished orphaned CTS, invisible from the public surface.
The gate — 29/29, all through the `Create(ct)` path — is the safety net; the
parameterless path's observable behavior is unchanged by construction. Red phase
N/A; green must hold.

## Steps (execute in order, commit early)

1. Edit `Coro.NET/CoroutineScope.cs` (one file, four small edits):
   - L16 → `private readonly CancellationTokenSource cts;`
   - insert the private ctor after the field block;
   - `Create()` body → `return new CoroutineScope(new CancellationTokenSource());`
   - `Create(CancellationToken)` body → single return, object initializer gone.
2. L230 comment: `_disposed` → `disposed`.
3. Gate: `dotnet build --verbosity minimal && dotnet test --verbosity minimal`
   → expect 0 warnings / 0 errors, 29/29.
4. Commit: `refactor(scope)!: CoroutineScope cts readonly, ctor-first (issue 3; folds issue 4)`.
5. Docs commit (same session):
   - `context/OPEN_ISSUES.md`: Issue 3 row → **Resolved 2026-12-31**
     (`<impl commit>`): readonly, ctor-first, factories own CTS creation;
     Issue 4 row → **Resolved 2026-12-31** — folded into the Issue 3 commit;
     strike both in "Proposed order"; fix the stale header line ("issue 2 …
     implementation pending" → resolved).
   - `CONTEXT.md` open items: item 1 "Next up: Issue 3" → next up is
     `StartAsync` dedup (Issue 1); item 3 (CTS mutability) → resolved marker
     with the impl commit.
   - Delete `PLAN.md`; `context/INDEX.md` "Active plan" → None (convention 10).
   - Commit: `docs(context): issue 3 resolved — CTS readonly, ctor-first (+ issue 4 comment)`.

## Verification checklist

- [ ] `grep -n 'cts' Coro.NET/CoroutineScope.cs` — field readonly; sole
      assignment in the ctor (compiler enforces: readonly + no other writes).
- [ ] `new CoroutineScope` — only the two factory sites remain.
- [ ] Gate: 0 warnings / 0 errors, 29/29.
- [ ] L230 comment reads `disposed`.
- [ ] Docs updated: OPEN_ISSUES (3 + 4 resolved), CONTEXT.md open items,
      `PLAN.md` deleted, INDEX "Active plan" → None.

## Non-goals

- No drive-semantics changes (D1 ping-pong untouched — this is field wiring
  only).
- No `DECISIONS.md` entry — no tradeoff adjudicated.
- No API.md edit — factory signatures unchanged; ctor never documented.
- Issue 1 (StartAsync dedup / strategy refactor) stays separate — different
  file, different risk class.