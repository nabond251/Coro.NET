# Coro.NET — Context (Slim Index)

**Read this file first. It is the entry point — keep it slim.**
Full catalog + reading guidance: `context/INDEX.md`. Details live in
`context/*.md`; frozen history in `context/archive/`. Never bulk-load them.

**Last updated:** 2027-01-01 · branch `master` · **130 commits ahead** of
origin/master · tree clean
**Gate:** build **0 warnings / 0 errors**, **37/37 tests** (async only) —
re-verified 2027-01-01 after `6ce4793` (Funcky removed; union `Result<T>`).
Kernel runtime dependencies: **zero**.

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
- Eagerly generate a plan doc (`context/PLAN_<topic>.md`) for any non-trivial
  ask if none exists — it is the persistent context that survives compaction.
- Ask clarification first when an ask lacks key input; the user decides what is
  worth figuring out (R1).
- Read `context/API.md` FIRST for any API-surface question; source only for
  what it doesn't pin. If stale vs source, update it (R2).
- Stop immediately and report when noticing back-and-forth, indecision, or
  spinning wheels without progress — don't burn context window/cache (R4).
- Analyzer rules conflicting with each other or project conventions → stop and
  let the user adjudicate.
- After finishing work, update the relevant context file. This file stays slim;
  session narratives go to `context/archive/SESSION_NN.md` (convention C7).

## Locked design decisions

One-line summaries — full rationale and dates in `context/DECISIONS.md`
(source of truth, convention C5).

- **Ping-pong handshake is sacred** (D1) — build on top, never replace.
  User-locked 2026-12-29.
- **`Launch` returns the handle — caller drives** (D3, Option A 2026-12-31);
  auto-pump superseded; implemented (`01d2819`).
- **CoroutineScope: explicit tokens, no ambient `AsyncLocal`** (D6);
  `CloseAsync` = cancel + join, rethrows the first real fault unwrapped (D2).
- **Child fault cancels the scope** via the linked CTS (D4).
- **Sync body faults are contained** (D5, `9f3df8d`) — they land on
  `CompletionTask`/`Result`, never escape `CreateAsync`.
- **Async-only library** (D7, `539bcad`) — the sync Coenumerator is removed.
- **Funcky removed** (`6ce4793`) — `Result<T>`/`Ok<T>`/`Error` are in-house C#
  15 unions; exhaustive switches (CS8509) replace `.Switch(...)`.

## Open items (next up)

Full triage with options: `context/OPEN_ISSUES.md`.

1. **Issue 2 — `CoroutineScope.Launch`:** resolved 2026-12-31 — **Option A**
   (D3) implemented (`01d2819`): caller drives the handshake, scope owns
   cancellation only.
2. **Issue 1 — `StartAsync` dedup:** resolved 2027-01-01 (`3f9e320`) —
   `CoroutineYielder` extracted, factories run the body, one shared
   `StartCoreAsync` tail; coro ctor internal + assign-only.
3. **Issue 3 — `CoroutineScope` CTS mutability:** resolved 2026-12-31 (`3935ee2`) — `cts` readonly, ctor-first; factories own CTS creation.
4. **Demo port (PLAN_demo-port.md):** phase 1 complete 2027-01-01 (`d492267`–`832a543`) —
   wizard demo + 2 ping-pong tests green (suite now 37/37 after the union
   migration). Phase 2 (runnable console demo) and
   phase 3 (Decompressor↔Parser) still open.
5. **Supervisor variant** (restart policies, backoff, max-restarts) — deferred.
6. Optional RED test: `ResumeAsync` after completion-and-drain — an old report
   claims an uncaught `InvalidOperationException` is possible; no test exists.
7. **`Step` hypothesis** — flagged during issue 1, not committed; next design
   conversation if you want it (direction only: `context/VISION.md`).

Long-term vision (BCL Channel shape, `Step`/`ValueStep`, variable-type step
model, enumerable bridges): `context/VISION.md` — direction, no commitments.

## Context map (one line each — details in context/INDEX.md)

| File | Status | What |
|---|---|---|
| `context/INDEX.md` | live | catalog + reading guidance + conventions C1–C10 |
| `context/API.md` | live | Coroutine + CoroutineScope + extensions + union `Result<T>` |
| `context/ARCHITECTURE.md` | live | async-only diagrams + state machines (refreshed 2026-12-31) |
| `context/DECISIONS.md` | live | locked decisions D1–D9, full rationale |
| `context/MOTIVATION.md` | live | why the library exists — appeals, use cases |
| `context/OPEN_ISSUES.md` | live | design triage — what to work on next |
| `context/PARITY.md` | live | sibling-repo survey — borrow vs leave |
| `context/TATHAM.md` | live | positioning vs Tatham's philosophy of coroutines |
| `context/TESTS.md` | live | 37-test inventory, async-only |
| `context/WORKFLOW.md` | live | build/test commands, gate, runner quirks |
| `context/VISION.md` | live | long-term direction, no commitments |
| `context/archive/` | frozen | SESSIONS_04-09 · DEFECTS_D1-D7 · DESIGN_SESSION_2026-12-30 · MOTIVATION_CHAT_2026-12-31 · PRE_REMOVAL |