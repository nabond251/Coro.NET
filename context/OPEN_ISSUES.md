# Open Issues — live design triage

**Status:** LIVE (2026-12-31). Extracted from the 2026-12-30 design-session triage; raw musing preserved verbatim in `archive/DESIGN_SESSION_2026-12-30.md`. This is the live work queue — what to work on next. Design issues are **not resolved here**; issue 1 (StartAsync dedup) implemented 2027-01-01 (`3f9e320`); issue 2 was adjudicated 2026-12-31 (Option A, D3) — implemented (`01d2819`); issue 3 (CTS ctor-first) implemented 2026-12-31 (`3935ee2`).

## Triage (live vs. stale)

| # | Issue | Status |
|---|-------|--------|
| 1 | StartAsync duplication / nullable body variants | **Resolved 2027-01-01** (`3f9e320`): three `Start*` helpers collapsed into one `StartCoreAsync`; `CoroutineYielder` extracted — factories run the body, coro ctor internal + assign-only. |
| 2 | CoroutineScope pump loop driving coros to completion | **Resolved 2026-12-31 — Option A (D3) implemented** (`01d2819`): `Launch` returns `(IResumable, Result)`; caller drives; no pump. |
| 3 | CTS mutability in CoroutineScope | **Resolved 2026-12-31** (`3935ee2`): `cts` readonly, assigned once in a private ctor; factories own CTS creation; object-initializer swap gone. |
| 4 | Leading underscores | **Resolved 2026-12-31.** Zero `_\w+` fields in `Coro.NET/*.cs` — the code already follows this. Stale comment (was L248) fixed — folded into the issue 3 commit (`3935ee2`). |
| 5 | CONTEXT.md trimming | **Resolved by this restructure** (2026-12-31): live files flat, history in `archive/`, per-file budgets enforced. |
| 6 | 3080ti / context window | **Ongoing meta-concern.** Related to #5; addressed by the ~8k-token budget, live files ≤ ~3k, and the no-bulk-load rule. |

## Connections

**Executed 2027-01-01** (`3f9e320`): the refactor below shipped as planned — normalized runner, extracted `CoroutineYielder`, factories run the body, one shared start tail.

**Issue 1 ↔ ctor/IYielder refactor (finding #3):** these are the same refactor. The extracted-IYielder / factory-runs-body change normalizes all four body shapes into `Func<IYielder<TYield,TResume>, TResume?, Task>`, then one shared start path handles channel creation, coroutine construction, first-yield read, and error handling. The strategy pattern is exactly this: normalize the body shape first, then deduplicate the tail. The three `Start*` methods collapse into one.

User constraints that shaped it: ctors should only assign args to fields (cheap and simple); the Create factories run the body; extract a separate `IYielder` implementation out of the coro impl, create it in the factory, invoke the body with it, and pass the invocation Task (and possibly the yielder) into the coro ctor.

## Issue 2 — RESOLVED: Option A implemented (2026-12-31)

Original framing (pre-implementation): `Launch` pumped with `default` resumes until the body finishes — but that's the driver's job, not the scope's. Removing the pump loop required a different completion model:

- **Option A:** `Launch` starts the coro and returns the handle; the caller drives it; the scope just tracks cancellation/disposal.
- **Option B:** `Launch` starts the coro and returns a Task that completes when the body finishes, but the body is driven by a caller-provided resume strategy (not `default`).
- **Option C:** `Launch` stays as-is but the pump loop is documented as a "fire-and-forget with default resumes" convenience, not the intended pattern.

User chose **Option A** 2026-12-31 ("Deciding A for now") — recorded in `DECISIONS.md` D3. Option B stays deferred (the supervisor variant will need it); Option C rejected. Implemented 2026-12-31 (`01d2819`).

## Proposed order

1. ~~**Issue 2 (Option A implementation)**~~ — done 2026-12-31 (`01d2819`).
2. ~~**Issue 3 (CTS mutability)**~~ — done 2026-12-31 (`3935ee2`).
3. ~~**Issue 1 + ctor/IYielder refactor (StartAsync dedup via strategy pattern)**~~ — done 2027-01-01 (`3f9e320`).
4. ~~**Issue 4 (stale comment)**~~ — done 2026-12-31, folded into `3935ee2`.
5. **Issue 5** — done by this restructure.

## Carried-forward open items

- **ResumeAsync on a completed-and-drained channel (unverified):** an older report claimed a plain uncaught `InvalidOperationException` from `ReadAsync` on a completed-and-drained channel. Post-completion resume is covered by `ResumeAsyncAfterCompletionReturnsError` (returns `Result.Error(InvalidOperationException)`); the drain variant has no dedicated test. Write a RED test if it matters. See `TESTS.md` coverage notes.
- **Supervisor variant (deferred, todo 5):** restart policies, backoff, max-restarts on top of CoroutineScope. Future work, not scheduled.
- **User's stash:** during the design session the user stashed some edits ("don't do anything with it yet, just be aware") — probably stale by now; awareness item only.
