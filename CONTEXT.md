# Coro.NET — Context (Slim Index)

**Read this file first. It is the entry point — keep it slim.**
Full catalog + reading guidance: `context/INDEX.md`. History and details live in
`context/*.md`; do not bulk-load them.

**Last updated:** 2026-12-30 · branch `master` · **81 commits ahead** of
origin/master · tree clean
**Gate:** build **0 warnings / 0 errors**, **29/29 tests** (async only) — verified
session 9 (`2d2dd69`); all commits since are docs-only.

---

## Standing rules (apply every session)

- TDD red/green/refactor. Granular commits — one logical change each. Never leave
  the tree dirty.
- No null-forgiveness (`!`). No pragmas. No type erasure.
- xUnit1051: pass `TestContext.Current.CancellationToken` at call sites.
- Tests must build with zero warnings. Workflow:
  `dotnet build --verbosity minimal && dotnet test --verbosity minimal`.
- When a committed plan exists, execute it as written; deviations are evaluated
  only after the plan completes.
- Analyzer rules conflicting with each other or project conventions → stop and
  let the user adjudicate.
- After finishing work, update the relevant context file. This file stays slim;
  session narratives go to `context/`.

## Locked design decisions

- **Ping-pong (bidirectional yield/resume handshake) is sacred** — build on top,
  never replace. (User-locked, 2026-12-29.)
- **CoroutineScope:** explicit cancellation tokens, no ambient `AsyncLocal`.
  `CloseAsync` = cancel + join, rethrows the first real fault unwrapped.
- **Sync body faults are contained:** `StartAsyncAction`'s wrapper catches sync
  throws → `Task.FromException`; faults land on `CompletionTask`/`Result`, never
  escape `CreateAsync`.
- **Library is async-only:** the sync `Coenumerator` was removed (`539bcad`).
  Current files: `Coroutine.cs`, `Coroutine{TYield,TResume}.cs`,
  `CoroutineScope.cs`, `CoroutineScopeExtensions.cs`, `IYielder.cs`,
  `IResumable.cs`, `Program.cs`.

## Open items (next up)

1. **Live design issues** — see the triage table in
   `context/WORKING_DESIGN_SESSION.md` (lines 27–61):
   a. `CoroutineScope` CTS mutability → readonly, ctor-first (quick, isolated).
   b. `StartAsync` dedup — three `Start*` helpers repeat the same tail; plan is
      to extract an IYielder from the coro impl so factories run the body, then
      one shared start path (strategy pattern).
   c. `CoroutineScope.Launch` pump loop drives coros with `default` resumes —
      **needs the user's design call** (options A/B/C are in the file).
   Long-term vision (BCL Channel shape, `Step` type, variable-type step model):
   same file.
2. **Todo 5:** supervisor variant (restart policies, backoff, max-restarts) —
   deferred.
3. **Todo 6:** refresh `context/ARCHITECTURE.md` — it is stale (describes the
   removed Coenumerator, `Result<T>.Success` → `Ok<T>`/`Error(...)`, old scope
   API). See INDEX.md for the rot list.
4. Optional RED test: `ResumeAsync` after completion-and-drain — an old report
   claims an uncaught `InvalidOperationException` is possible. No test exists.

## Context map (one line each — details in context/INDEX.md)

| File | Status | What |
|---|---|---|
| `context/INDEX.md` | live | catalog + reading guidance + maintenance rules |
| `context/WORKING_DESIGN_SESSION.md` | live | design discussion + triage of open issues |
| `context/CONTEXT_TOO_LARGE.md` | archive | sessions 1–9 history, API surface, git log (~8k) |
| `context/ARCHITECTURE.md` | stale | diagrams; sync content historical (todo 6) |
| `context/CONTEXT_OG.md` | historical | original pre-removal analysis (~1.8k) |