# PLAN: Encode process feedback rules

**Status:** ACTIVE — not started. No rule edits made; tree clean at `9b92744`.
**Created:** 2027-01-01, from user process feedback (3 items) + indecision rule (1 item).
**Meta:** This plan itself applies the feedback — clarification asked and answered,
plan generated eagerly before executing, stopped and reported on indecision.

---

## Rules to encode

**R1 — Ask clarification first.** (general)
When an ask is missing key input (scope, direction, preferences), ask targeted
questions BEFORE designing or guessing. The user decides what is worth figuring out.

**R2 — API.md before source.** (repo-specific: Coro.NET)
For Coro.NET's own API surface, read `context/API.md` FIRST, not source. If
API.md is stale vs source, update API.md. Source only for what API.md doesn't pin
(sibling repo, undocumented internals).

**R3 — Eagerly generate plans.** (general)
For any non-trivial ask (port, refactor, feature), if no plan doc exists, generate
one (`context/PLAN_*.md` + INDEX registration) as short-term persistent context
BEFORE executing.

**R4 — Indecision → stop and report.** (general)
When you notice yourself going back and forth or being indecisive, STOP immediately
and report. Don't burn context window / cache on spin.

---

## Placement (user decision: index/skills + memory)

| Rule | Where | What |
|------|-------|------|
| R1 | user profile | new entry: ask-clarification expectation |
| R1 | planner-executor skill | note in workflow section |
| R2 | INDEX.md | API.md entry: "Read when" → "Read FIRST for any API question" |
| R2 | coroutine-library-development skill | note: API.md is the API reference |
| R2 | memory | short Coro.NET-tagged note |
| R3 | user profile | new entry: eager-plan-generation expectation |
| R3 | planner-executor skill | note: generate plan if none exists |
| R4 | memory | consolidate with existing "spins wheels" entry |

---

## Memory trim proposal — REQUIRES USER APPROVAL

Memory at 96% (2,128/2,200); user profile at 97% (1,335/1,375). New entries need
room. **User: please prioritize/adjust before I apply.**

### Proposed memory (personal notes) cuts

| # | Entry | Action | Why |
|---|-------|--------|-----|
| 7 | J. Random Hacker persona | **Remove** | duplicated in user profile |
| 9 | CoroutineScope preference | **Remove** | duplicated in user profile |
| 1,4,5 | project info ×3 | **Consolidate → 1** | redundant; one line suffices |
| 11 | context layout detail | **Trim** | INDEX.md is the catalog; memory needs less |
| 12 | issue 1 DONE | **Remove** | historical; lives in git log + archive |

### Proposed user profile updates

| Action | Why |
|--------|-----|
| Add R1, R3 entries | new behavioral expectations (~315 chars) |
| Free ~275 chars | profile has only ~40 chars headroom |

**Profile trim options (user picks):** remove ASCII-art entry (niche); or
consolidate persona + CoroutineScope entries; or shorten standing-rules entry.

### Proposed new entry text

- **Profile R1:** "Ask clarification first: when an ask lacks key input (scope,
  direction, preferences), ask targeted questions before designing or guessing —
  the user decides what's worth figuring out."
- **Profile R3:** "Eagerly generate a plan doc (context/PLAN_*.md + INDEX
  registration) for any non-trivial ask if none exists, as short-term persistent
  context."
- **Memory R2:** "Coro.NET: read context/API.md FIRST for any API-surface
  question; source only for what API.md doesn't pin. If API.md is stale, update it."
- **Memory R4** (rewrite of existing "spins wheels" entry): "Stop immediately and
  report when you notice back-and-forth, indecision, or spinning wheels without
  progress — don't burn context window/cache."

**Net effect:** frees ~500+ chars in memory, ~275 in profile (after trims). Enough
for R1–R4.

---

## Work breakdown (granular, one commit each)

1. [ ] Write this plan doc + register in INDEX.md Active-plan. Commit.
2. [ ] **USER APPROVAL GATE:** trim proposal above. Adjust per feedback.
3. [ ] Apply memory trim + new entries (memory tool; not git-tracked).
4. [ ] Update INDEX.md API.md entry (R2). Commit `docs(context): API.md read-first rule`.
5. [ ] Update coroutine-library-development skill (R2 note). (profile dir; not git)
6. [ ] Update planner-executor skill (R1, R3 notes). (profile dir; not git)
7. [ ] Run gate: `dotnet build --verbosity minimal && dotnet test --verbosity minimal`
   (no code changed; confirm 0W/0E).
8. [ ] Update CONTEXT.md standing rules if needed. Commit.
9. [ ] Delete spent plan (convention C10). Commit.

---

## Standing constraints (unchanged)

- TDD red/green/refactor; granular commits; never leave tree dirty.
- No null-forgiveness; no pragmas; no type erasure.
- xUnit1051: pass TestContext.Current.CancellationToken at call sites.
- Zero-warning gate; workflow `dotnet build && dotnet test --verbosity minimal`.
- Execute committed plans as written; evaluate deviations after.
- Analyzer conflicts → stop, let user adjudicate.
- Update context files after work; session narratives → archive/SESSION_NN.md (C7).