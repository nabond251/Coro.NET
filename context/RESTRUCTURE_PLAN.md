# context/ Restructure Plan

**Date:** 2026-12-30 · **Status:** PROPOSED — awaiting user go-ahead
**Scope:** docs-only. No code changes, no test changes, no design issues resolved.

---

## 1. Why restructure

The folder grew ad-hoc across sessions 1–9. Measured problems:

| #  | Problem | Evidence |
|----|---------|----------|
| P1 | Mixed-content monolith | `CONTEXT_TOO_LARGE.md` ~8k tokens (at the budget ceiling): session narratives + live API surface + test inventory + runner quirks + locked decisions + stale todo + spent work plan + git dump, all in one file |
| P2 | Live truth trapped in an "archive" file | The API surface ("verified session 9"), test inventory, and runner quirks are *current truth*, buried in a file tagged archive |
| P3 | Design session mixes three eras | `WORKING_DESIGN_SESSION.md`: raw user musing (L1–25, partly stale) + live triage table (L27–61, the actionable part) + long-term vision (L65–73, buried at the bottom) |
| P4 | Stale orientation doc | `ARCHITECTURE.md` describes the removed Coenumerator, `Result<T>.Success`, and the old generic scope API (todo 6). An agent reading it for orientation gets wrong information |
| P5 | Ad-hoc naming | `CONTEXT_TOO_LARGE` / `CONTEXT_OG` describe provenance, not content |
| P6 | Duplication that rots | Hand-maintained git log (L238–298) duplicates `git log`; the todo list (L111–120) is superseded by root `CONTEXT.md` open items |
| P7 | Skills point at old paths | `context-file-maintenance` names `WORKING_DESIGN_SESSION.md` as the append target |

## 2. Goals

- **G1** One responsibility per file.
- **G2** Path encodes status: `context/*.md` = live truth, `context/archive/*.md` = frozen history.
- **G3** Every file ≤ ~8k tokens, live files ideally ≤ ~3k. No bulk-loading.
- **G4** No duplication: git history stays in git; todos live only in root `CONTEXT.md`.
- **G5** History preserved, never deleted — moved to `archive/`.
- **G6** `INDEX.md` stays the single catalog; root `CONTEXT.md` stays the slim entry point.

**Non-goals:** changing root `CONTEXT.md`'s role; resolving open design issues
(issue 2, the scope pump loop, still needs the user's adjudication — this
restructure carries it forward verbatim, it does not settle it).

## 3. Target layout

```
CONTEXT.md                            root slim index (role unchanged)
context/
├── INDEX.md                          catalog + reading guidance + conventions (rewritten)
├── RESTRUCTURE_PLAN.md               this file — deleted after execution (precedent ad818a9)
│
│   ── live: current truth ──
├── API.md                            Coroutine + CoroutineScope + extensions surface
├── ARCHITECTURE.md                   refreshed: async-only diagrams + state machine
├── DECISIONS.md                      locked decisions, full rationale, dates
├── OPEN_ISSUES.md                    live design triage — what to work on next
├── TESTS.md                          test inventory (29 tests, async-only)
├── WORKFLOW.md                       build/test commands, gate, runner quirks
├── VISION.md                         long-term direction — no commitments
│
└── archive/                          ── frozen: history, read on demand ──
    ├── SESSIONS_04-09.md             session narratives (extracted from monolith)
    ├── DEFECTS_D1-D7.md              defect cleanup table + rationale
    ├── DESIGN_SESSION_2026-12-30.md  raw design-session notes, verbatim
    └── PRE_REMOVAL.md                old CONTEXT_OG.md (git mv)
```

12 files total (8 live + 4 archive), down from 5 files but each a fraction
of the size. Nothing exceeds ~5k tokens after the split.

## 4. Migration map

Source line numbers refer to the files as they stand at plan time.

| Source | Destination | Action |
|--------|-------------|--------|
| `CONTEXT_TOO_LARGE.md` § CoroutineScope API Surface (L144–172) | `API.md` | Extract; **add** the Coroutine factory/start surface (`CreateAsync` overloads, `StartAsync*`), which the monolith never captured. Verify every signature against `Coro.NET/*.cs` |
| `CONTEXT_TOO_LARGE.md` § Test Coverage (L223–227) | `TESTS.md` | Extract; verify 13 + 16 = 29 test names against the test files |
| `CONTEXT_TOO_LARGE.md` § Runner Quirks (L229–236) + standing workflow rules | `WORKFLOW.md` | Extract: build/test commands, gate definition, xUnit v3 runner quirks, CS4014 trap, Funcky `Ok<T>` note |
| `CONTEXT_TOO_LARGE.md` § Design Decisions locked (L213–221) | `DECISIONS.md` | Extract full rationale + lock dates. Root `CONTEXT.md` keeps one-line summaries + a pointer (convention C5) |
| `CONTEXT_TOO_LARGE.md` § session narratives (L8–142) + § Remaining Work Plan (L174–211) | `archive/SESSIONS_04-09.md` | Move narratives; strip every section extracted above; collapse the spent step-by-step work plan to a one-line status ("executed in sessions 4–9; see DEFECTS_D1-D7.md") |
| `CONTEXT_TOO_LARGE.md` § Defect Cleanup (L89–103) + § Known Defects (L122–142) | `archive/DEFECTS_D1-D7.md` | Extract — historical but high-value (why each defect happened and how it was fixed) |
| `CONTEXT_TOO_LARGE.md` § Git History (L238–298) | — | **Delete.** `git log --oneline` is the source of truth; a hand-maintained dump rots (convention C6). Inline commit refs inside narratives stay |
| `CONTEXT_TOO_LARGE.md` § Todo List (L111–120) | — | **Delete.** Superseded by root `CONTEXT.md` open items (convention G4) |
| `CONTEXT_TOO_LARGE.md` (remainder) | — | **Delete** after extraction is verified (step 11) |
| `WORKING_DESIGN_SESSION.md` § triage (L27–61) | `OPEN_ISSUES.md` | Extract as the live doc: live-vs-stale table, connections, proposed order, options A/B/C for issue 2. Mark issue 5 (CONTEXT trimming) resolved *by this restructure*; issue 2 stays open pending user adjudication |
| `WORKING_DESIGN_SESSION.md` § vision (L65–73) | `VISION.md` | Extract: BCL Channel producer/consumer shape (possible interface rename), `Step` type (handle+result, `ValueStep` counterpart), variable-type step model. Fold in any `ARCHITECTURE.md` "Future Extensions" items not already superseded (most are) |
| `WORKING_DESIGN_SESSION.md` § raw notes (L1–25) | `archive/DESIGN_SESSION_2026-12-30.md` | Preserve **verbatim** — the user's voice is history, not to be paraphrased away |
| `WORKING_DESIGN_SESSION.md` (remainder) | — | **Delete** after the split (step 11) |
| `ARCHITECTURE.md` | `ARCHITECTURE.md` | **Rewrite for async-only** (closes todo 6): drop both Coenumerator sections, fix `Result<T>.Success` → `Ok<T>`/`Error(...)`, replace generic `CoroutineScope<TYield,TResume>` with the real non-generic scope + extensions API, keep the Coroutine state-machine and channel-flow diagrams (they're roughly right), refresh the scope lifecycle diagram. Keep ASCII alignment clean |
| `CONTEXT_OG.md` | `archive/PRE_REMOVAL.md` | `git mv` (preserves history). Content unchanged; its stale issue statuses are already documented as obsolete |
| `INDEX.md` | `INDEX.md` | Rewrite catalog for the new layout + carry over budget rule + add conventions C1–C7 |
| `CONTEXT.md` (root) | `CONTEXT.md` | Update the context-map table to the new layout; open items now point at `OPEN_ISSUES.md`; todo 6 marked done (if step 7 lands) |

## 5. Conventions (so this doesn't go ad-hoc again)

- **C1** Live files sit flat in `context/`; frozen history in `context/archive/`. Status is visible from the path, no tag-reading required.
- **C2** Name files by content, not provenance. No dates in live filenames; dates in archive filenames where meaningful.
- **C3** Every file ≤ ~8k tokens; split before growing. Compression threshold 55,705 (~85%); live files should aim ≤ ~3k.
- **C4** Every file gets an `INDEX.md` entry. No unindexed context.
- **C5** `DECISIONS.md` is the source of truth for design decisions; root `CONTEXT.md` carries one-line summaries. Changing a decision: `DECISIONS.md` first, then the root summary.
- **C6** Never hand-maintain git history in context files. Inline commit refs in narratives are fine; standalone logs are not.
- **C7** Future session narratives go to `context/archive/SESSION_NN.md` (the active session's file is the one exception, written during the session). Root `CONTEXT.md` keeps the current-state snapshot only.

## 6. Execution steps

One commit per step, in order. Docs-only, so no build gate between steps;
final gate at the end for peace of mind.

| Step | Commit | What happens |
|------|--------|--------------|
| 1 | `docs(context): add API.md — live surface verified against code` | Read `Coro.NET/*.cs` first (Coroutine.cs, Coroutine{TYield,TResume}.cs, CoroutineScope.cs, CoroutineScopeExtensions.cs, IYielder.cs, IResumable.cs). Write API.md from code, not from the stale docs |
| 2 | `docs(context): add TESTS.md — 29-test inventory` | Extract from monolith; verify names/counts against `Coro.NET.Tests/*.cs` |
| 3 | `docs(context): add WORKFLOW.md — commands, gate, runner quirks` | Extract from monolith § Runner Quirks + root standing rules |
| 4 | `docs(context): add DECISIONS.md — locked decisions with rationale` | Extract from monolith § Design Decisions; keep one source of truth per convention C5 |
| 5 | `docs(context): add OPEN_ISSUES.md — live design triage` | Extract triage L27–61; mark issue 5 resolved by this restructure; issue 2 stays open (user adjudication) |
| 6 | `docs(context): add VISION.md — long-term direction` | Extract vision L65–73 + surviving future-extensions items |
| 7 | `docs(context): refresh ARCHITECTURE.md for async-only library` | Closes todo 6. The only step requiring source reading beyond signatures |
| 8 | `docs(context): move history to context/archive/` | `git mv CONTEXT_OG.md archive/PRE_REMOVAL.md`; create `SESSIONS_04-09.md`, `DEFECTS_D1-D7.md`, `DESIGN_SESSION_2026-12-30.md` from monolith + design-session raw notes |
| 9 | `docs(context): rewrite INDEX.md for the new layout` | Full catalog, reading guidance, budget rule, conventions C1–C7 |
| 10 | `docs(context): update root CONTEXT.md for new layout` | Context-map table, open-items pointers, todo 6 status |
| 11 | `docs(context): delete spent monolith and design session` | Delete `CONTEXT_TOO_LARGE.md` + `WORKING_DESIGN_SESSION.md` — only after a grep confirms every section was extracted (V2) |
| 12 | *(outside the repo)* patch skills + memory | `context-file-maintenance`: replace `WORKING_DESIGN_SESSION.md` append-target with `OPEN_ISSUES.md`/`VISION.md`, session-file rule with C7. Memory: update the "Coro.NET context layout" entry |
| 13 | `docs(context): remove restructure plan — executed` | After verification passes. Precedent: `ad818a9` deleted the spent PLAN.md |

## 7. Verification

- **V1** `wc -c context/*.md context/archive/*.md` — every file ≤ ~32KB (8k tokens); live files target ≤ ~16KB.
- **V2** `grep -rn "CONTEXT_TOO_LARGE\|WORKING_DESIGN_SESSION\|CONTEXT_OG" --include="*.md" .` — zero hits outside `archive/` and this plan.
- **V3** Every file under `context/` (incl. `archive/`) has an `INDEX.md` entry.
- **V4** Root `CONTEXT.md` open items point at `context/OPEN_ISSUES.md`, not the old file.
- **V5** `skill_view` on both context skills shows no stale path references.
- **V6** Tree clean; final `dotnet build --verbosity minimal && dotnet test --verbosity minimal` still 0 warnings / 29 green (docs-only, but the gate is cheap).
- **V7** Root `CONTEXT.md` and `INDEX.md` remain slim (≤ ~2k tokens each).

## 8. Notes

- Step 7 is the only step with real content risk (it must reflect current code). If the user wants to defer it, skip step 7, keep `ARCHITECTURE.md` with a STALE tag, and todo 6 stays open — everything else proceeds unchanged.
- The raw design-session notes are preserved verbatim in `archive/` — the user's musing is part of the record, including the parts later marked stale.
- After execution, the folder reads as: **one entry point** (root `CONTEXT.md`), **one catalog** (`INDEX.md`), **six live truth files**, **frozen history one directory down**. An agent can pick the right file from the path alone, without bulk-loading.