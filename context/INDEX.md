# context/ Index

Catalog of Coro.NET context files. The root `CONTEXT.md` is the slim entry point —
current state, standing rules, locked decisions, open items. This file is the map
of everything else.

**Budget rule:** compression threshold is 55,705 tokens (~85% of the window).
Keep every file here ≤ ~8k tokens; split before growing. Never bulk-load the whole
folder — read only what the task needs.

---

## Files

### WORKING_DESIGN_SESSION.md (~2k tokens) — LIVE
Working design-session notes (2026-12-30) plus a live-vs-stale triage table
(lines 27–61). The active discussion thread.

- **Live issues:** (1) `StartAsync` duplication / nullable-body variants — dedup via
  extracted-IYielder / strategy pattern; (2) `CoroutineScope.Launch` pump loop — a
  design decision, options A/B/C documented, **needs user adjudication**;
  (3) `CoroutineScope` CTS mutability — make readonly, ctor-first.
- **Long-term vision:** BCL Channel producer/consumer shape (possible
  IYielder/IResumable rename, Coroutine implements both sides); a `Step` type
  (handle+result tuple, pairs with Task; wants a `ValueStep` counterpart);
  variable-type step model (inverted async/await — each resume may carry a
  different channel content type).
- Read when: touching `Coroutine.cs` / `CoroutineScope.cs` design, or picking up
  any open item from the root CONTEXT.md.

### CONTEXT_TOO_LARGE.md (~8k tokens) — archive, sessions 1–9
The old monolithic CONTEXT.md (moved here 2026-12-30). Session-by-session history
through session 9:

- Session 9 final state: analyzer/Sonar wave complete, Coenumerator removed
  (`539bcad`), sync-fault leak fixed (`9f3df8d`), gate flake fixed (`2d2dd69`).
- CoroutineScope API surface (verified session 9), test inventory (29 tests),
  defect cleanup table (D1–D7), full git history, runner quirks.
- **Stale parts:** the "Current State" sections for sessions 4–8, the todo table,
  and every "Next steps" list from interrupted sessions. Treat as history, not truth.
- Read when: deep history, defect rationale, API surface details, git archaeology.
  Not a default read.

### ARCHITECTURE.md (~4k tokens) — STALE (todo 6)
Component diagrams and implementation details. Known rot: describes the removed
Coenumerator (sync), `Result<T>.Success` (now `Ok<T>` / `Error(...)`), generic
`CoroutineScope<TYield,TResume>` (now non-generic), and the old scope API
(`CancelAll` → `CancelAllAsync`; missing `Launch`/`CloseAsync` semantics).
The Coroutine state-machine diagram and channel flow are still roughly right.
- Read when: you need diagrams/overview — treat sync content as historical.
  Refreshing it is todo 6.

### CONTEXT_OG.md (~1.8k tokens) — historical
Original codebase analysis, restored from before it was overwritten in `f2be0b`.
Pre-Coenumerator-removal world: 18-test era, two implementations, the early
"Potential Issues" list. Issue statuses there are obsolete (most resolved or
moot — e.g. the `MoveNext()` null-guard fix landed as `8038baa`, XML docs and
analyzers all landed in sessions 6–9).
- Read when: curiosity and history only.

### RESTRUCTURE_PLAN.md (~3k tokens) — PROPOSED, transient
Proposed restructure of this folder: granular live files (`API.md`, `TESTS.md`,
`WORKFLOW.md`, `DECISIONS.md`, `OPEN_ISSUES.md`, `VISION.md`, refreshed
`ARCHITECTURE.md`) + frozen history in `archive/`. Includes migration map,
conventions, 13 execution steps, verification checklist. Awaiting user
go-ahead; deleted after execution (precedent `ad818a9`).
- Read when: executing the restructure, or deciding whether to.

---

## Maintenance rules

1. **Root `CONTEXT.md` stays slim** — state snapshot, rules, locked decisions,
   open items. No session narratives, no git history dumps.
2. **New session history** → a new dated file here (e.g. `SESSION_10.md`), added
   to the catalog above. Once a rolling file passes ~8k tokens, split it.
3. **Design discussion** → append to `WORKING_DESIGN_SESSION.md`; keep its
   triage table current (live vs stale).
4. **Every new file gets an entry here.** No unindexed context.
5. **Mark staleness explicitly** (STALE / historical / LIVE tags above); never
   let a file rot silently.