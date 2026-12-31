# context/ Index

Catalog of Coro.NET context files. The root `CONTEXT.md` is the slim entry point —
current state, standing rules, locked decisions, open items. This file is the map
of everything else.

**Budget rule:** compression threshold is 55,705 tokens (~85% of the window).
Every file here stays ≤ ~8k tokens; live files aim for ≤ ~3k. Never bulk-load
the whole folder — read only what the task needs.

---

## Live — current truth

### API.md (~1.5k tokens)
Public surface: `Coroutine<TYield, TResume>`, `CoroutineScope`,
`CoroutineScopeExtensions`, `IYielder` / `IResumable`. Verified against code
2026-12-31.
- Read when: you need signatures, semantics, channel capacities.

### ARCHITECTURE.md (~2k tokens)
Async-only component diagrams: channel flow, coroutine state machine, scope
lifecycle. Rewritten 2026-12-31; all Coenumerator (sync) content dropped.
- Read when: you need the overview or diagrams.

### DECISIONS.md (~1k tokens)
Locked design decisions with rationale and dates — ping-pong handshake (sacred),
`CloseAsync` = cancel + join, Launch auto-pump, fault propagation via `cts`,
cheap ctors. Source of truth for decisions; the root `CONTEXT.md` carries
one-line summaries only.
- Read when: about to change locked behavior, or weighing a new decision.

### OPEN_ISSUES.md (~1k tokens)
Live design triage — what to work on next. Issue 2 (`CoroutineScope.Launch`
pump loop) needs user adjudication.
- Read when: picking up open work.

### TESTS.md (~1k tokens)
Test inventory: 29 tests, async-only (13 `CoroutineTests` + 16
`CoroutineScopeTests`), zero-warning gate.
- Read when: adding/removing tests or checking coverage.

### WORKFLOW.md (~1k tokens)
Build/test commands, the gate (`dotnet build && dotnet test --verbosity
minimal`), runner quirks (MSYS paths, PTY Enter, native-tool path rules).
- Read when: running the gate or debugging the runner.

### VISION.md (~1k tokens)
Long-term direction, no commitments: BCL Channel producer/consumer shape,
`Step` / `ValueStep`, variable-type step model.
- Read when: thinking ahead. Never treat as a commitment.

### RESTRUCTURE_PLAN.md (~3k tokens) — TRANSIENT
The restructure this folder just underwent: migration map, conventions, 13
execution steps, verification checklist. Executed 2026-12-31; deleted right
after (precedent `ad818a9`).
- Read when: only if execution questions come up before deletion.

## Archive — frozen, read on demand

### archive/SESSIONS_04-09.md (~3k tokens)
Session narratives 4–9 (extracted from the deleted monolith): Coenumerator
removal, style/Sonar waves, sync-fault leak, the delegation failure and its
lesson. Future session narratives land here as `SESSION_NN.md` (C7).
- Read when: deep history or "why did we do X" archaeology. Not a default read.

### archive/DEFECTS_D1-D7.md (~1k tokens)
Defect cleanup table D1–D7 with fix commits and rationale. Historical but
high-value — the fixes are all shipped.
- Read when: defect rationale, or a similar bug resurfaces.

### archive/DESIGN_SESSION_2026-12-30.md (~1k tokens)
Raw design-session notes, verbatim — the user's voice preserved, not
paraphrased. The live triage moved to `OPEN_ISSUES.md`.
- Read when: you need the original framing of an open issue.

### archive/PRE_REMOVAL.md (~1.5k tokens)
Original codebase analysis from before the Coenumerator removal (git-mv'd here
during the restructure) — 18-test era, two implementations. Issue statuses there
are obsolete.
- Read when: curiosity and history only.

---

## Conventions

1. **C1 — Layout.** Live files flat in `context/`; frozen history in
   `context/archive/`.
2. **C2 — Naming.** Name by content, not provenance. No dates in live
   filenames (dates live inside the file).
3. **C3 — Budgets.** Every file ≤ ~8k tokens; live files ≤ ~3k. Split before
   growing, never after.
4. **C4 — Index.** Every file gets an entry here. No unindexed context.
5. **C5 — Decisions.** `DECISIONS.md` is the source of truth; root
   `CONTEXT.md` carries one-line summaries. Change `DECISIONS.md` first.
6. **C6 — Git history.** Never hand-maintain it. `git log` is the source of
   truth; inline commit refs only where they carry meaning.
7. **C7 — Session narratives.** Future history → `context/archive/SESSION_NN.md`,
   registered above.
8. **Design discussion** → `OPEN_ISSUES.md` (live triage). Raw verbatim notes
   get archived, never appended to a live file.
9. **Staleness is marked** (LIVE / TRANSIENT / archive). Never let a file rot
   silently.
10. **Plans are transient.** Register while alive, delete after execution —
    spent plans are clutter, not history.