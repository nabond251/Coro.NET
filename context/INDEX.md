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
`CoroutineScopeExtensions`, `IYielder` / `IResumable`, union `Result<T>`. Verified against code
2027-01-01.
- Read FIRST for any API-surface question (signatures, semantics, channel
  capacities); go to source only for what this doesn't pin (sibling repo,
  undocumented internals). If stale vs source, update it.

### ARCHITECTURE.md (~2k tokens)
Async-only component diagrams: channel flow, coroutine state machine, scope
lifecycle. Rewritten 2026-12-31; all Coenumerator (sync) content dropped.
- Read when: you need the overview or diagrams.

### DECISIONS.md (~1k tokens)
Locked design decisions with rationale and dates — ping-pong handshake (sacred),
`CloseAsync` = cancel + join, Launch caller-driven (D3), fault propagation via `cts`,
cheap ctors. Source of truth for decisions; the root `CONTEXT.md` carries
one-line summaries only.
- Read when: about to change locked behavior, or weighing a new decision.

### MOTIVATION.md (~1.5k tokens)
Why the library exists: the two-bad-options problem, four appeals
(right-side-out code, reified control flow, grand unification, calibration),
Tatham themes mapped to design, target use cases, what the library is not.
Distilled from `archive/MOTIVATION_CHAT_2026-12-31.md`.
- Read when: writing docs/README, or weighing whether a feature fits.

### OPEN_ISSUES.md (~1k tokens)
Live design triage — what to work on next. Issue 2 (`Launch` pump loop)
resolved 2026-12-31; next up: Issue 3 (CTS mutability).
- Read when: picking up open work.

### PARITY.md (~1.5k tokens)
Sibling-repo survey (`Coroutines`, `CoroutineInteractions`,
`KotlinStyleCoroutines`): what each does, what to borrow, what to leave.
- Read when: considering a feature a sibling repo already has.

### TATHAM.md (~1.5k tokens)
Positioning vs Simon Tatham's *Philosophy of Coroutines*: taxonomy
(generator/consumer/adapter/protocol), four paradigms, theme-by-theme
verdicts, gaps. Essay extract cached outside the repo (see file).
- Read when: writing design rationale, or deciding if a feature fits the
  coroutine philosophy.

### TESTS.md (~1k tokens)
Test inventory: 37 tests, async-only (14 `CoroutineTests` + 16
`CoroutineScopeTests` + 5 `ResultTests` + 2 `WizardTests` in Demo.Tests), zero-warning gate.
- Read when: adding/removing tests or checking coverage.

### WORKFLOW.md (~1k tokens)
Build/test commands, the gate (`dotnet build && dotnet test --verbosity
minimal`), runner quirks (MSYS paths, PTY Enter, native-tool path rules).
- Read when: running the gate or debugging the runner.

### VISION.md (~1.5k tokens)
Long-term direction, no commitments: BCL Channel producer/consumer shape,
`Step` / `ValueStep`, variable-type step model, enumerable bridges
(`IAsyncEnumerable` first).
- Read when: thinking ahead. Never treat as a commitment.

## Active plan

- `PLAN_demo-port.md` (ACTIVE — phase 1 done 2027-01-01, `d492267`–`832a543`) —
  port the CoroutineInteractions Wizard/Reservations demo (then
  Decompressor↔Parser) into Coro.NET as runnable, testable examples. Phase 1
  (wizard demo + tests) shipped; phase 2 (runnable console demo) and phase 3
  (Decompressor↔Parser) open. Self-contained: verified API, wizard logic,
  pinned test sequences, design forks F1–F3, pre-port verifications. Read it
  before touching demo code.

> Prior: Funcky-removal plan executed and deleted 2027-01-01 — `6ce4793` +
> docs (union `Result<T>`, zero runtime deps; deviations in `CONTEXT.md`).
> Prior: Issue 1 plan executed and deleted 2027-01-01 — `3f9e320`.
> Prior: process-rules plan executed and deleted 2027-01-01 — R1–R4 encoded in
> memory/profile, INDEX.md, both skills, CONTEXT.md (`8146256`, `9da6380`).

---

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

### archive/MOTIVATION_CHAT_2026-12-31.md (~2k tokens)
Verbatim Google AI chat on why coroutines hook people — the four appeals,
the grand-unification list, the "no practical goal needed" argument.
Preserved raw per C8; distilled into `MOTIVATION.md`.
- Read when: you need the original wording of the motivation.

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